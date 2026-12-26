using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class ReturnFinaleFlowHostTests
    {
        internal static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        // Positive finale tests explicitly supply observed Act-3 scene state;
        // production defaults remain unproven and fail closed.
        private static ReturnFinaleFlowContext ObservedFinaleScenes()
        {
            return new ReturnFinaleFlowContext
            {
                AtJingwanAssembly = () => true,
                ThreeRecordsMatched = () => true,
                CarriesM02BattleReport = () => true,
                AtHuilanPass = () => true,
                ShenLiAccompanying = () => true,
                OulinParticipating = () => true,
                AtBellTowerCamp = () => true,
                M03PriorConfession = () => true,
                M03SecrecyPromised = () => false,
                LinSuPresent = () => true,
                FleetBriefingReady = () => true,
                SafetyPrepComplete = () => true,
                CanDepartNow = () => true,
                AtStraitAction = () => true,
                ValidSupervisionCredentials = () => true,
                ValidPortGuarantee = () => true,
                ThreeOpenDoorBellsRung = () => true,
                FogRelayCompleted = () => true,
                FogMasteryBonusAvailable = () => false,
                ReadCivilianCounts = () => new M14CivilianCounts(12, 2, 1),
                CeremonyReady = () => true,
                ConsentedVerifiedNamesCount = () => 12,
                XiaoqiCustomName = () => null,
                AtLinchaoAfternoon = () => true,
                ShenLiWillingToMeet = () => true,
                ResolveClosingTone = () => M16RespectAgencyTone.RespectedOthersChoices
            };
        }

        internal static void SeedThroughM09(Dictionary<string, int> values, bool recordReturnVoyage = true)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(new M07ExtractionRecord(
                M07ExecutedRoute.OfficialHandover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.HarborSupplyDebt,
                boardedFirstBatchCount: 10,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: false), read, write), Is.True);
            if (recordReturnVoyage)
                Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
        }

        [Test]
        public void M09FactsCannotBypassTheM07ReturnVoyageGate()
        {
            var root = new GameObject("FinaleRequiresM07ReturnVoyageRoot");
            var values = new Dictionary<string, int>();
            SeedThroughM09(values, recordReturnVoyage: false);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            try
            {
                Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? m09), Is.True);
                Assert.That(m09.HasValue, Is.True, "The downstream M09 facts exist.");
                Assert.That(M07ExtractionFacts.TryReadReturnVoyage(
                    read, out M07ReturnVoyageOutcome voyage), Is.True);
                Assert.That(voyage, Is.EqualTo(M07ReturnVoyageOutcome.NotPlayed));

                using (var flow = new ReturnFinaleFlowHost(
                    root.transform, ObservedFinaleScenes(), read, write))
                {
                    Assert.That(flow.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.None));
                    Assert.That(flow.TryOpenNextStage(), Is.False);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.None));
                    Assert.That(flow.HasActiveHost, Is.False);
                    Assert.That(root.transform.childCount, Is.Zero);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HuilanWithShenAndOulinRequiresLandingAndExpiresWithTheVoyage() =>
            CheckHuilanLanding(M08ShenDivision.ContinueTogether, true, true);

        [Test]
        public void HuilanDoesNotInventOulinWhenHeIsNotArranged() =>
            CheckHuilanLanding(M08ShenDivision.ContinueTogether, false, false);

        [Test]
        public void HuilanPhysicalArrivalKeepsTheSplitRouteWithoutEitherCompanion() =>
            CheckHuilanLanding(M08ShenDivision.SplitPaths, true, false);

        private static void CheckHuilanLanding(
            M08ShenDivision division, bool oulinArranged, bool expectedOulin)
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            Assert.That(M11HuilanArrival.TryBegin(read, out _), Is.False,
                "A berth table is not a completed assembly.");
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                false, false, true), read, write), Is.True);
            write(M08FirstWorldNoticeFacts.ShenDivisionKey, (int)division);
            var before = new Dictionary<string, int>(facts);
            Assert.That(M11HuilanArrival.TryBegin(read, out var crossing), Is.True);
            using (crossing)
            {
                Assert.That(crossing.AtHuilanPass, Is.False);
                Assert.That(crossing.ShenLiAccompanying, Is.False);
                Assert.That(crossing.OulinParticipating, Is.False);
                Assert.That(crossing.TryLand(oulinArranged), Is.True);
                Assert.That(crossing.AtHuilanPass, Is.True);
                Assert.That(crossing.ShenLiAccompanying, Is.EqualTo(division == M08ShenDivision.ContinueTogether));
                Assert.That(crossing.OulinParticipating, Is.EqualTo(expectedOulin));
                Assert.That(crossing.TryLand(!oulinArranged), Is.False, "A late callback cannot rewrite this visit.");
                Assert.That(facts, Is.EquivalentTo(before), "Crossing and landfall never commit or repair a save.");
                write(M05LandingFacts.ArrivalSequenceKey, read(M05LandingFacts.ArrivalSequenceKey) + 1);
                Assert.That(crossing.AtHuilanPass, Is.False);
                Assert.That(crossing.OulinParticipating, Is.False);
            }
        }

        [Test]
        public void ContinueAfterTheAssemblyOffersACompanionsFerryBeforeTheM11Bells() =>
            CheckContinueToHuilanFerry(M08ShenDivision.ContinueTogether, true);

        [Test]
        public void ContinueAfterTheAssemblyOffersAnArtisansFerryOnTheSplitRoute() =>
            CheckContinueToHuilanFerry(M08ShenDivision.SplitPaths, false);

        private static void CheckContinueToHuilanFerry(
            M08ShenDivision division, bool companionsOnTheShore)
        {
            var root = new GameObject("M11 Huilan landing");
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                false, false, true), read, write), Is.True);
            write(M08FirstWorldNoticeFacts.ShenDivisionKey, (int)division);
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                var ferry = resumed.ActiveHuilanFerryCard;
                Assert.That(ferry, Is.Not.Null, "The player can travel instead of being sent straight to the ledger.");
                Assert.That(ferry.Heading.text, Does.Contain("回澜关"));
                Assert.That(ferry.Body.text.Replace("\n", ""), Does.Contain(companionsOnTheShore ? "欧林" : "修船匠"));
                ferry.LayoutForViewportAspect(320f / 800f);
                Assert.That(ferry.Choice(0).IsInteractable(), Is.True);
                Assert.That(resumed.ActiveCampaignEntry.TryOpenNextMainStoryStage(), Is.False,
                    "A saved assembly is not yet a visit to Huilan Pass.");
                Assert.That(resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM11Host, Is.Null);
                ferry.Choice(0).onClick.Invoke();
                Assert.That(resumed.ActiveHuilanFerryCard, Is.Null);
                var rescue = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM11Host;
                Assert.That(rescue?.ActiveView, Is.Not.Null);
                Assert.That(rescue.Session.Phase, Is.EqualTo(M11Phase.ThreeBellsAndEntry));
                Assert.That(rescue.Session.ShenLiAccompanying, Is.EqualTo(companionsOnTheShore));
                Assert.That(rescue.Session.OulinParticipating, Is.EqualTo(companionsOnTheShore));
                Assert.That(facts, Is.EquivalentTo(before), "Arrival plays no bells and records no M11 outcome.");
                ferry.Choice(0).onClick.Invoke();
                Assert.That(resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM11Host, Is.SameAs(rescue));
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        internal static void RecordM10AndM11(Func<string, int> read, Action<string, int> write, bool shenCame,
            M10HanLedgerUse hanLedgerUse = M10HanLedgerUse.KeepConfidential)
        {
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                hanLedgerUse, M10SupplyContractStatus.SignedFullCoverage,
                false, false, true), read, write), Is.True);
            write(M08FirstWorldNoticeFacts.ShenDivisionKey,
                (int)(shenCame ? M08ShenDivision.ContinueTogether : M08ShenDivision.SplitPaths));
            Assert.That(M11ReverseRescueFacts.TryRecord(shenCame
                ? new M11ReverseRescueRecord(true, M11PassEntryMethod.LandGateNegotiation, true,
                    M11ThirdSquadConscriptionStance.NotInPass, M11RescueProvider.ShenLiShallowBoat, 3, true,
                    M11ShenDivisionPact.MutualConsultAndDivision)
                : new M11ReverseRescueRecord(true, M11PassEntryMethod.LandGateNegotiation, true,
                    M11ThirdSquadConscriptionStance.NotInPass, M11RescueProvider.FallbackPaidArtisans, 0, false,
                    M11ShenDivisionPact.NoneShenAbsent), read, write), Is.True);
        }

        internal static void WriteM03Camp(Action<string, int> write,
            M03LuConfession confession, M03SecrecyAnswer secrecy)
        {
            write(M03LuJunFacts.VoyageKey, 0);
            write(M03LuJunFacts.ConfessionKey, (int)confession + 1);
            write(M03LuJunFacts.SecrecyKey, (int)secrecy + 1);
            write(M03LuJunFacts.VoyageKey, (int)M03VoyageChoice.QiQueMerchant + 1);
        }

        [Test]
        public void BellTowerSlipWithShenAndAnM03PromiseReadsOnlySavedPresence() =>
            CheckBellTowerArrival(true, M03LuConfession.EarlyQuestion, M03SecrecyAnswer.PromiseSecrecy);

        [Test]
        public void BellTowerSlipWithoutShenNeverInventsHerOrAnM03Confession() =>
            CheckBellTowerArrival(false, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);

        private static void CheckBellTowerArrival(bool shenCame,
            M03LuConfession confession, M03SecrecyAnswer secrecy)
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, confession, secrecy);
            Assert.That(M12BellTowerArrival.TryBegin(read, out _), Is.False,
                "A berth table is not a night at Huilan Pass.");
            RecordM10AndM11(read, write, shenCame);
            var before = new Dictionary<string, int>(facts);
            Assert.That(M12BellTowerArrival.TryBegin(read, out var visit), Is.True);
            using (visit)
            {
                Assert.That(visit.ShenLiGuardingBoat, Is.EqualTo(shenCame),
                    "Only a saved M11 rescue puts Shen Li on the boat outside the pass.");
                Assert.That(visit.AtBellTowerCamp, Is.False, "Writing the slip is not meeting Lu Jun.");
                Assert.That(visit.ShenLiAccompanying, Is.False);
                Assert.That(visit.JiangShenPresence, Is.EqualTo(M12JiangShenPresence.None));
                Assert.That(visit.YiLeiPresentWithAuthority, Is.False);

                Assert.That(visit.TryEnterBellTower(), Is.True);
                Assert.That(visit.AtBellTowerCamp, Is.True);
                Assert.That(visit.ShenLiAccompanying, Is.EqualTo(shenCame));
                Assert.That(visit.M03PriorConfession, Is.EqualTo(confession != M03LuConfession.NotAsked));
                Assert.That(visit.M03SecrecyPromised, Is.EqualTo(secrecy == M03SecrecyAnswer.PromiseSecrecy));
                Assert.That(visit.LinSuPresent, Is.False, "Lin Su speaks only after RC-01.");
                Assert.That(visit.JiangShenPresence, Is.EqualTo(M12JiangShenPresence.InPerson));
                Assert.That(visit.YiLeiPresentWithAuthority, Is.True);
                Assert.That(visit.TryEnterBellTower(), Is.False, "A late callback cannot reopen this visit.");
                Assert.That(facts, Is.EquivalentTo(before), "Sending the slip never writes or repairs a save.");

                write(M05LandingFacts.ArrivalSequenceKey, read(M05LandingFacts.ArrivalSequenceKey) + 1);
                Assert.That(visit.AtBellTowerCamp, Is.False);
                Assert.That(visit.JiangShenPresence, Is.EqualTo(M12JiangShenPresence.None));
            }
        }

        [Test]
        public void ContinueAfterHuilanOffersTheSlipThenLuJunWithShenOnTheBoat() =>
            CheckContinueToBellTower(true);

        [Test]
        public void ContinueAfterHuilanOffersTheSlipThenLuJunWithoutShen() =>
            CheckContinueToBellTower(false);

        private static void CheckContinueToBellTower(bool shenCame)
        {
            var root = new GameObject("M12 bell tower slip");
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, shenCame);
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                Assert.That(resumed.ActiveHuilanFerryCard, Is.Null, "M11 is already saved.");
                var slip = resumed.ActiveBellTowerCard;
                Assert.That(slip, Is.Not.Null, "After the M11 cove the story goes on to Lu Jun, not to the ledger.");
                Assert.That(slip.Heading.text, Does.Contain("钟楼"));
                Assert.That(slip.Body.text.Replace("\n", ""), Does.Contain("约谈条"));
                Assert.That(slip.Body.text.Replace("\n", "").Contains("沈砾"), Is.EqualTo(shenCame));
                Assert.That(resumed.ActiveCampaignEntry.TryOpenNextMainStoryStage(), Is.False,
                    "A saved M11 is not yet a meeting at the bell tower.");
                Assert.That(resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM12Host, Is.Null);

                string suffix = shenCame ? "with-shen" : "alone";
                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    slip.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(slip.Canvas,
                        $"m12-bell-tower-slip-{suffix}-portrait-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}",
                        320, 800);
                }
                Assert.That(slip.Choice(0).IsInteractable(), Is.True);
                slip.Choice(0).onClick.Invoke();
                Assert.That(resumed.ActiveBellTowerCard, Is.Null);
                var m12 = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM12Host;
                var view = m12?.ActiveView;
                Assert.That(view, Is.Not.Null, "The slip opens the bell-tower confrontation.");
                Assert.That(m12.Session.Phase, Is.EqualTo(M12Phase.BellTowerConfrontation));
                Assert.That(m12.Session.ShenLiParticipating, Is.EqualTo(shenCame));
                Assert.That(m12.Session.M03PriorConfession, Is.False);
                Assert.That(m12.Session.JiangShenPresence, Is.EqualTo(M12JiangShenPresence.InPerson));
                Assert.That(m12.Session.YiLeiPresentWithAuthority, Is.True);
                Assert.That(view.YouSaidThatLastTimeButton.gameObject.activeSelf, Is.False,
                    "Without an M03 question there is no 'you said that last time'.");
                Assert.That(view.Pager.FullText.Contains("沈砾在外面"), Is.EqualTo(shenCame));
                Assert.That(facts, Is.EquivalentTo(before), "Meeting Lu Jun records nothing until the choice.");
                view.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    $"m12-bell-tower-confrontation-{suffix}-portrait-zh", 320, 800);

                view.Pager.FinishAll();
                view.YouTookTheirRoadButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.HearJiangShenButton.onClick.Invoke();
                StringAssert.Contains("姜婶是坐着船来的", view.Pager.FullText);
                view.Pager.FinishAll();
                view.HearHanAndYiLeiButton.onClick.Invoke();
                StringAssert.Contains("伊蕾把一叠空白的册页推到桌子中间", view.Pager.FullText);
                if (shenCame)
                {
                    view.Pager.FinishAll();
                    view.HearShenLiButton.onClick.Invoke();
                }
                view.Pager.FinishAll();
                view.WillingKnowersButton.onClick.Invoke();
                Assert.That(M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True, "The willing-knowers register is saved at the bell tower.");
                Assert.That(saved.Value.ShenLiParticipating, Is.EqualTo(shenCame));
                Assert.That(saved.Value.JiangShenPresence, Is.EqualTo(M12JiangShenPresence.InPerson));
                Assert.That(saved.Value.Disclosure, Is.EqualTo(M12TruthDisclosure.WillingKnowersLedger));
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        internal static void RecordM12(Func<string, int> read, Action<string, int> write, bool shenCame)
        {
            Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                false, false, M12LuConfrontationReply.YouTookTheirRoad, shenCame,
                shenCame ? M12StatementFlags.AllWithShenLi : M12StatementFlags.RequiredBase,
                false, false, M12TruthDisclosure.WillingKnowersLedger,
                M12JiangShenPresence.InPerson, true), read, write), Is.True);
        }

        [Test]
        public void BoatyardBriefingNeedsTheBellTowerTalkAndTheWalkThroughTheSixPreparations()
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            Assert.That(M13DockEveArrival.TryBegin(read, out _), Is.False,
                "Without the bell-tower talk there is no briefing at the boatyard.");
            RecordM12(read, write, true);
            var before = new Dictionary<string, int>(facts);
            Assert.That(M13DockEveArrival.TryBegin(read, out var visit), Is.True);
            using (visit)
            {
                Assert.That(visit.FleetBriefingReady, Is.False, "Offering the boatyard is not sitting down there.");
                Assert.That(visit.CanDepartNow, Is.False);
                Assert.That(visit.TryGatherAtBoatyard(), Is.True);
                Assert.That(visit.FleetBriefingReady, Is.True);
                Assert.That(visit.CanDepartNow, Is.True);
                Assert.That(visit.SafetyPrepComplete, Is.False,
                    "Sitting down at the boatyard is not yet checking the six preparations.");
                Assert.That(visit.TryGatherAtBoatyard(), Is.False, "A late callback cannot reopen this visit.");
                Assert.That(visit.TryWalkThroughSixPreparations(), Is.True);
                Assert.That(visit.SafetyPrepComplete, Is.True,
                    "Each of the six resolves by its minimum workable plan once the player checks them.");
                Assert.That(visit.TryWalkThroughSixPreparations(), Is.False, "The check runs once per briefing.");
                Assert.That(facts, Is.EquivalentTo(before), "Calling the crew never writes or repairs a save.");

                write(M05LandingFacts.ArrivalSequenceKey, read(M05LandingFacts.ArrivalSequenceKey) + 1);
                Assert.That(visit.FleetBriefingReady, Is.False);
                Assert.That(visit.CanDepartNow, Is.False);
                Assert.That(visit.SafetyPrepComplete, Is.False, "Another voyage needs its own check.");
                write(M05LandingFacts.ArrivalSequenceKey, read(M05LandingFacts.ArrivalSequenceKey) - 1);
            }

            Assert.That(M13DockEveArrival.TryBegin(read, out var early), Is.True);
            using (early)
                Assert.That(early.TryWalkThroughSixPreparations(), Is.False,
                    "The six are checked at the chart table, not before the crew is called.");
        }

        [Test]
        public void ContinueAfterTheBellTowerChecksTheSixThenTakesTheBellTowerByNight() =>
            CheckNightDepartureFromTheBoatyard(M13ApproachRoute.RouteBBellTowerAssault);

        [Test]
        public void ContinueAfterTheBellTowerChecksTheSixThenRunsTheOldCanal() =>
            CheckNightDepartureFromTheBoatyard(M13ApproachRoute.RouteCOldCanalNightRun);

        private static void CheckNightDepartureFromTheBoatyard(M13ApproachRoute route)
        {
            var root = new GameObject("M13 night departure");
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            RecordM12(read, write, true);
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                var card = resumed.ActiveDockEveCard;
                Assert.That(card, Is.Not.Null);
                TurnToDockEveCall(card); // after the bell tower: continue, page by page
                card.Choice(0).onClick.Invoke(); // call everyone to the boatyard
                var m13 = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM13Host;
                var view = m13?.ActiveView;
                Assert.That(view, Is.Not.Null);
                view.Pager.FinishAll();
                Assert.That(view.RouteBButton.IsInteractable(), Is.False);
                Assert.That(view.RouteCButton.IsInteractable(), Is.False);
                Assert.That(view.CompletePrepButton.IsInteractable(), Is.True,
                    "Checking the six preparations is the player's own step at the chart table.");
                view.CompletePrepButton.onClick.Invoke();
                Assert.That(m13.Session.SafetyPreparationComplete, Is.True);
                Assert.That(view.Pager.FullText, Does.Contain("六项准备都核完了"));
                Assert.That(view.AcceptRiskConsentButton.gameObject.activeSelf, Is.False,
                    "With every post backed up nobody is asked to accept losing A Yuan.");
                Assert.That(facts, Is.EquivalentTo(before), "The check itself saves nothing.");
                view.Pager.FinishAll();
                Assert.That(view.CompletePrepButton.IsInteractable(), Is.False);
                Assert.That(view.RouteCButton.IsInteractable(), Is.True,
                    "With the six checked the canal run is open.");
                Assert.That(view.RouteBButton.IsInteractable(), Is.False,
                    "The bell tower still needs the convoy told what three strokes mean.");
                if (route == M13ApproachRoute.RouteBBellTowerAssault)
                {
                    view.AgreeThreeBellsButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    Assert.That(view.RouteBButton.IsInteractable(), Is.True);
                    view.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                        "m13-boatyard-table-prepared-portrait-zh", 320, 800);
                    view.RouteBButton.onClick.Invoke();
                }
                else
                {
                    view.RouteCButton.onClick.Invoke();
                }
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True, "Choosing a night route saves the departure.");
                Assert.That(saved.Value.Route, Is.EqualTo(route));
                Assert.That(saved.Value.SafetyPreparationComplete, Is.True);
                Assert.That(saved.Value.ExplicitHighRiskConsent, Is.False);
                Assert.That(saved.Value.ThreeBellReverseSignalAgreed,
                    Is.EqualTo(route == M13ApproachRoute.RouteBBellTowerAssault));
                Assert.That(saved.Value.CanAyuanSufferHighRiskOutcome, Is.False,
                    "With the six preparations behind every post A Yuan comes back safe.");
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ContinueAfterTheBellTowerCallsTheCrewThenDepartsByDayWithShen() =>
            CheckContinueToBoatyard(true);

        [Test]
        public void ContinueAfterTheBellTowerCallsTheCrewThenDepartsByDayWithoutShen() =>
            CheckContinueToBoatyard(false);

        private static void CheckContinueToBoatyard(bool shenCame)
        {
            var root = new GameObject("M13 boatyard briefing");
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, shenCame);
            RecordM12(read, write, shenCame);
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                Assert.That(resumed.ActiveBellTowerCard, Is.Null, "M12 is already saved.");
                var card = resumed.ActiveDockEveCard;
                Assert.That(card, Is.Not.Null, "After the bell tower the story goes on to the boatyard, not to the ledger.");
                Assert.That(card.Heading.text, Does.Contain("出发前夜"));
                // The willing-knowers ledger: what the table did after the choice.
                // Read across the pages the card turns through when the lines
                // do not fit together.
                string after = TurnToDockEveCall(card);
                Assert.That(after, Does.Contain("在页眉写上日期"));
                Assert.That(after, Does.Contain("围裙的那只手，慢慢松开了"));
                Assert.That(after.Contains("又回去守船了"), Is.EqualTo(shenCame));
                Assert.That(after, Does.Contain("天亮以前"));
                Assert.That(after, Does.Not.Contain("船坞"));
                Assert.That(resumed.ActiveDockEveCard, Is.SameAs(card));
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("船坞"));
                Assert.That(resumed.ActiveCampaignEntry.TryOpenNextMainStoryStage(), Is.False,
                    "A saved bell-tower talk is not yet a briefing at the boatyard.");
                Assert.That(resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM13Host, Is.Null);

                string suffix = shenCame ? "with-shen" : "alone";
                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    card.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        $"m13-boatyard-card-{suffix}-portrait-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}",
                        320, 800);
                }
                Assert.That(card.Choice(0).IsInteractable(), Is.True);
                card.Choice(0).onClick.Invoke();
                Assert.That(resumed.ActiveDockEveCard, Is.Null);
                var m13 = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM13Host;
                var view = m13?.ActiveView;
                Assert.That(view, Is.Not.Null, "Calling the crew opens the M13 departure table.");
                Assert.That(view.Companions.ShenLiPresent, Is.EqualTo(shenCame),
                    "Only a saved bell-tower record with Shen Li puts her at the crate.");
                Assert.That(view.Pager.FullText.Contains("工具袋"), Is.EqualTo(shenCame));
                Assert.That(m13.Session.SafetyPreparationComplete, Is.False);
                Assert.That(facts, Is.EquivalentTo(before), "Sitting down records nothing until the route is chosen.");
                view.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    $"m13-boatyard-table-{suffix}-portrait-zh", 320, 800);

                view.Pager.FinishAll();
                Assert.That(view.RouteBButton.IsInteractable(), Is.False,
                    "Without the six preparations or an explicit risk consent the bell-tower night stays locked.");
                Assert.That(view.RouteCButton.IsInteractable(), Is.False);
                Assert.That(view.RouteAButton.IsInteractable(), Is.True, "The daytime square is always open.");
                view.RouteAButton.onClick.Invoke();
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True, "Choosing the square saves the departure.");
                Assert.That(saved.Value.Route, Is.EqualTo(M13ApproachRoute.RouteASupervisedCivilian));
                Assert.That(saved.Value.SafetyPreparationComplete, Is.False);
                Assert.That(saved.Value.ExplicitHighRiskConsent, Is.False);
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // At 320 px the landing card's Chinese body used to wrap with "。"
        // at the start of a line.
        internal static void AssertNoClosingPunctuationStartsALine(UnityEngine.UI.Text text)
        {
            const string closing = "，。！？、；：）」』”’…";
            var generator = new TextGenerator();
            generator.Populate(text.text, text.GetGenerationSettings(text.rectTransform.rect.size));
            Assert.That(generator.lineCount, Is.GreaterThan(1), "The body should wrap at this width.");
            for (int i = 1; i < generator.lineCount; i++)
            {
                int start = generator.lines[i].startCharIdx;
                if (start <= 0 || start >= text.text.Length || text.text[start - 1] == '\n')
                    continue;
                Assert.That(closing.IndexOf(text.text[start]), Is.LessThan(0),
                    $"Line {i} starts with '{text.text[start]}': {text.text}");
            }
        }

        // SCENE_SCRIPT_M13 三: when A Yuan or Xiaoqi has a line as the boats
        // leave the yard, the weigh-anchor card shows it first; Go On turns
        // the same card to the approach.
        // Presses through the after-the-bell-tower pages to the boatyard call
        // and returns what those pages said.
        internal static string TurnToDockEveCall(RpgStoryChoiceCardView card)
        {
            string read = string.Empty;
            for (int page = 0; page < 6 && card.BodyKey != "m13.dock_eve.body"; page++)
            {
                read += card.Body.text.Replace("\n", "");
                Assert.That(card.Choice(0).IsInteractable(), Is.True);
                card.Choice(0).onClick.Invoke();
                Assert.That(card.IsDisposed, Is.False, "The same card turns to the boatyard call.");
            }
            Assert.That(card.BodyKey, Is.EqualTo("m13.dock_eve.body"));
            return read;
        }

        // Goes ashore at Linchao and leaves the list of names for now.
        internal static void ComeAshoreWithoutAsking(M06MineCampSceneHost story)
        {
            story.ActiveHomecomingCard.Choice(0).onClick.Invoke();
            if (story.ActiveHomecomingCard?.BodyKey == M15SteleConsent.QuestionKey)
                story.ActiveHomecomingCard.Choice(1).onClick.Invoke();
        }

        internal static void SailOutOfTheYard(RpgStoryChoiceCardView card)
        {
            // One page per yard line, then the approach on the same card.
            for (int page = 0; page < 4; page++)
            {
                if (card.BodyKey != M14StraitArrival.AyuanHumsKey &&
                    card.BodyKey != M14StraitArrival.XiaoqiPumpKey &&
                    !card.BodyKey.StartsWith(M14StraitArrival.XiaoqiNamesHimselfKey, StringComparison.Ordinal))
                    break;
                Assert.That(card.Choice(0).IsInteractable(), Is.True);
                card.Choice(0).onClick.Invoke();
                Assert.That(card.IsDisposed, Is.False, "The same card turns to the next page.");
            }
            Assert.That(card.BodyKey, Does.StartWith("m14.landing."));
            Assert.That(card.BodyKey, Does.Not.Contain(M14StraitArrival.AyuanHumsKey));
            Assert.That(card.BodyKey, Does.Not.Contain(M14StraitArrival.XiaoqiPumpKey));
            Assert.That(card.BodyKey, Does.Not.StartWith(M14StraitArrival.XiaoqiNamesHimselfKey));
        }

        internal static void RecordM13RouteA(Func<string, int> read, Action<string, int> write)
        {
            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                M13ApproachRoute.RouteASupervisedCivilian, false, false, false, false), read, write), Is.True);
        }

        [Test]
        public void HuilanLandingNeedsADayDepartureAndTakesPapersFromTheBellTowerRecord()
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            RecordM12(read, write, true);
            Assert.That(M14StraitArrival.TryBegin(read, out _), Is.False,
                "Without a saved departure there is no landing at Huilan.");
            RecordM13RouteA(read, write);
            var before = new Dictionary<string, int>(facts);
            Assert.That(M14StraitArrival.TryBegin(read, out var visit), Is.True);
            using (visit)
            {
                Assert.That(visit.AtStraitAction, Is.False, "Offering the landing is not standing in the square.");
                Assert.That(visit.ValidSupervisionCredentials, Is.False);
                Assert.That(visit.ValidPortGuarantee, Is.False);
                Assert.That(visit.CivilianCounts, Is.EqualTo(default(M14CivilianCounts)));
                Assert.That(visit.TryLandAtSquare(), Is.True);
                Assert.That(visit.AtStraitAction, Is.True);
                Assert.That(visit.ValidSupervisionCredentials, Is.True,
                    "Yi Lei kept her authority at the bell tower, so her supervision copy holds.");
                Assert.That(visit.ValidPortGuarantee, Is.True, "Han Qiao is still in office.");
                Assert.That(visit.LuJunPresentAtPass, Is.True);
                Assert.That(visit.CivilianCounts.Departing + visit.CivilianCounts.Staying +
                    visit.CivilianCounts.Undecided, Is.EqualTo(22));
                Assert.That(visit.TryLandAtSquare(), Is.False, "A late callback cannot land twice.");
                Assert.That(facts, Is.EquivalentTo(before), "Landing never writes or repairs a save.");

                write(M05LandingFacts.ArrivalSequenceKey, read(M05LandingFacts.ArrivalSequenceKey) + 1);
                Assert.That(visit.AtStraitAction, Is.False);
                Assert.That(visit.ValidPortGuarantee, Is.False);
                Assert.That(visit.CivilianCounts, Is.EqualTo(default(M14CivilianCounts)));
            }
        }

        [Test]
        public void ContinueAfterTheDayDepartureLandsAtHuilanAndSettlesTheSquare()
        {
            var root = new GameObject("M14 Huilan landing");
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            RecordM12(read, write, true);
            RecordM13RouteA(read, write);
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                Assert.That(resumed.ActiveDockEveCard, Is.Null, "M13 is already saved.");
                var card = resumed.ActiveStraitCard;
                Assert.That(card, Is.Not.Null, "After the departure the story goes on to Huilan.");
                SailOutOfTheYard(card);
                Assert.That(card.Heading.text, Does.Contain("拔锚"));
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("回澜关"));
                Assert.That(resumed.ActiveCampaignEntry.TryOpenNextMainStoryStage(), Is.False,
                    "A saved departure is not yet standing in the Huilan square.");
                Assert.That(resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM14Host, Is.Null);

                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    card.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        $"m14-landing-card-portrait-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}",
                        320, 800);
                }
                AssertNoClosingPunctuationStartsALine(card.Body);
                Assert.That(card.Choice(0).IsInteractable(), Is.True);
                card.Choice(0).onClick.Invoke();
                Assert.That(resumed.ActiveStraitCard, Is.Null);
                var m14 = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM14Host;
                var view = m14?.ActiveView;
                Assert.That(view, Is.Not.Null, "Making the landing opens the Huilan square.");
                Assert.That(view.Heading.text, Does.Contain("回澜关广场"));
                Assert.That(facts, Is.EquivalentTo(before), "Walking into the square records nothing yet.");
                view.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    "m14-square-portrait-zh", 320, 800);

                view.Pager.FinishAll();
                Assert.That(view.DetainLuJunButton.IsInteractable(), Is.True);
                view.DetainLuJunButton.onClick.Invoke();
                Assert.That(m14.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification),
                    "The bell-tower record carries valid papers, so the square clears.");
                Assert.That(view.Pager.FullText, Does.Contain("伊蕾"),
                    "Yi Lei kept her authority at the bell tower, so she runs the tables.");
                view.Pager.FinishAll();
                view.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    "m14-square-tables-portrait-zh", 320, 800);
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(m14.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                view.Pager.FinishAll();
                view.SettleAyuanSafeButton.onClick.Invoke();
                Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True, "Settling A Yuan saves the passage.");
                Assert.That(saved.Value.ExecutedRoute, Is.EqualTo(M13ApproachRoute.RouteASupervisedCivilian));
                Assert.That(saved.Value.LuJunDisposition, Is.EqualTo(M14LuJunDisposition.Detained));
                Assert.That(saved.Value.YiLeiPresentWithAuthority, Is.True);
                Assert.That(saved.Value.LuJunPresentAtPass, Is.True);
                Assert.That(saved.Value.VerifiedDepartingCount, Is.EqualTo(M14StraitArrival.StandardDeparting));
                Assert.That(saved.Value.TotalAccountedCivilians, Is.EqualTo(22));
                Assert.That(saved.Value.AyuanOutcome, Is.EqualTo(M14AyuanOutcome.Safe));
                Assert.That(resumed.ActiveStraitCard, Is.Null);
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RecordM13Night(Func<string, int> read, Action<string, int> write,
            M13ApproachRoute route)
        {
            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                route, true, false, false, route == M13ApproachRoute.RouteBBellTowerAssault),
                read, write), Is.True);
        }

        [Test]
        public void NightApproachesTakeTheirOwnProofAndLeaveTheDayPapersAtTheDock()
        {
            foreach (var route in new[] {
                M13ApproachRoute.RouteBBellTowerAssault, M13ApproachRoute.RouteCOldCanalNightRun })
            {
                var facts = new Dictionary<string, int>();
                SeedThroughM09(facts);
                Func<string, int> read = Reader(facts);
                Action<string, int> write = (key, value) => facts[key] = value;
                WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
                RecordM10AndM11(read, write, true);
                RecordM12(read, write, true);
                RecordM13Night(read, write, route);
                if (route == M13ApproachRoute.RouteCOldCanalNightRun)
                    Assert.That(RC04DingYueReefFacts.TryRecord(new RC04ReefRecord(
                        RC04DingYueReefFacts.RequiredListeningRounds, false,
                        RC04Resolution.BringDingYueBack), read, write), Is.True);
                var before = new Dictionary<string, int>(facts);
                Assert.That(M14StraitArrival.TryBegin(read, out var visit), Is.True, route.ToString());
                using (visit)
                {
                    bool tower = route == M13ApproachRoute.RouteBBellTowerAssault;
                    Assert.That(visit.Route, Is.EqualTo(route));
                    Assert.That(visit.NeedsActingPortGuarantee, Is.False);
                    Assert.That(visit.ThreeOpenDoorBellsRung, Is.False, "Not up in the tower yet.");
                    Assert.That(visit.FogRelayCompleted, Is.False, "Not in the canal yet.");
                    Assert.That(visit.TryLandAtSquare(), Is.True);
                    Assert.That(visit.AtStraitAction, Is.True);
                    Assert.That(visit.ThreeOpenDoorBellsRung, Is.EqualTo(tower));
                    Assert.That(visit.FogRelayCompleted, Is.EqualTo(!tower));
                    Assert.That(visit.FogMasteryBonusAvailable, Is.EqualTo(!tower),
                        "Only the canal run uses what the reef taught.");
                    Assert.That(visit.ValidSupervisionCredentials, Is.False, "Nobody shows papers at night.");
                    Assert.That(visit.ValidPortGuarantee, Is.False);
                    Assert.That(visit.YiLeiPresentWithAuthority, Is.False);
                    Assert.That(visit.LuJunPresentAtPass, Is.False,
                        "The day witnesses belong to the square, not the night routes.");
                    Assert.That(visit.CivilianCounts.Departing, Is.GreaterThan(0));
                    Assert.That(facts, Is.EquivalentTo(before), "The approach never writes a save.");

                    write(M05LandingFacts.ArrivalSequenceKey, read(M05LandingFacts.ArrivalSequenceKey) + 1);
                    Assert.That(visit.ThreeOpenDoorBellsRung, Is.False);
                    Assert.That(visit.FogRelayCompleted, Is.False);
                    Assert.That(visit.FogMasteryBonusAvailable, Is.False);
                }
            }
        }

        [Test]
        public void ContinueAfterTheTowerDepartureRingsTheBellsAndCastsOffWithAYuan() =>
            CheckNightPassage(M13ApproachRoute.RouteBBellTowerAssault);

        [Test]
        public void ContinueAfterTheCanalDepartureRelaysTheNamesAndCastsOffWithAYuan() =>
            CheckNightPassage(M13ApproachRoute.RouteCOldCanalNightRun);

        private static void CheckNightPassage(M13ApproachRoute route)
        {
            bool tower = route == M13ApproachRoute.RouteBBellTowerAssault;
            // No scene ORK assets to borrow, whatever ran before this test.
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            var root = new GameObject("M14 night passage");
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            RecordM12(read, write, true);
            RecordM13Night(read, write, route);
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            string name = tower ? "tower" : "canal";
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                var card = resumed.ActiveStraitCard;
                Assert.That(card, Is.Not.Null, "After a night departure the story goes on to Huilan.");
                SailOutOfTheYard(card);
                Assert.That(card.Heading.text, Does.Contain("拔锚"));
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain(tower ? "钟楼" : "旧运渠"));
                Assert.That(card.Body.text, Does.Not.Contain("码头"),
                    "The night routes never tie up at the day dock.");
                Assert.That(resumed.ActiveCampaignEntry.TryOpenNextMainStoryStage(), Is.False,
                    "Weighing anchor is not yet the night action.");
                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    card.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        $"m14-{name}-card-portrait-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}",
                        320, 800);
                }
                AssertNoClosingPunctuationStartsALine(card.Body);
                card.Choice(0).onClick.Invoke();
                Assert.That(resumed.ActiveStraitCard, Is.Null);
                var m14 = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM14Host;
                var view = m14?.ActiveView;
                Assert.That(view, Is.Not.Null, "The approach opens the night action.");
                Assert.That(view.Heading.text, Does.Contain(tower ? "钟楼" : "旧运渠"));
                Assert.That(facts, Is.EquivalentTo(before), "Arriving records nothing yet.");
                view.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    $"m14-{name}-portrait-zh", 320, 800);

                if (tower)
                {
                    // The stairs are fought for first. Without scene ORK assets
                    // the fight steps aside and the night goes on as written.
                    Assert.That(view.OffersTowerFight, Is.True);
                    view.Pager.FinishAll();
                    view.StormTowerButton.onClick.Invoke();
                    Assert.That(m14.ActiveBellTowerFight, Is.Not.Null);
                    Assert.That(m14.ActiveBellTowerFight.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Unavailable));
                    m14.ActiveBellTowerFight.View.Commands[0].onClick.Invoke();
                    Assert.That(m14.ActiveBellTowerFight, Is.Null);
                    Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True);
                    Assert.That(facts, Is.EquivalentTo(before), "The fight records nothing.");
                }

                view.Pager.FinishAll();
                var act = tower ? view.StopAtEscortButton : view.CompleteFogRelayButton;
                Assert.That(act.IsInteractable(), Is.True);
                act.onClick.Invoke();
                Assert.That(m14.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification),
                    tower ? "The convoy was told three strokes mean open, so the grate rises."
                        : "Boat after boat answers in the fog, so the canal run holds.");
                view.Pager.FinishAll();
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(m14.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                Assert.That(view.Heading.text, Does.Contain("开船"),
                    "With the six preparations behind his post A Yuan comes back to the helm.");
                view.Pager.FinishAll();
                view.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    $"m14-{name}-cast-off-portrait-zh", 320, 800);
                view.SettleAyuanSafeButton.onClick.Invoke();
                Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True, "Settling A Yuan saves the passage.");
                Assert.That(saved.Value.ExecutedRoute, Is.EqualTo(route));
                Assert.That(saved.Value.BorderForceAction, Is.EqualTo(tower
                    ? M14BorderForceAction.StopAtEscort : M14BorderForceAction.NotRouteB));
                Assert.That(saved.Value.YiLeiPresentWithAuthority, Is.False);
                Assert.That(saved.Value.LuJunPresentAtPass, Is.False);
                Assert.That(saved.Value.FogMasteryBonusApplied, Is.False, "The reef case is not closed in this save.");
                Assert.That(saved.Value.AyuanOutcome, Is.EqualTo(M14AyuanOutcome.Safe));
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Dictionary<string, int> SeedThroughM13WithHanOutOfOffice()
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true, M10HanLedgerUse.PublishDraft);
            Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                false, false, M12LuConfrontationReply.YouTookTheirRoad, true,
                M12StatementFlags.AllWithShenLi, false, true, M12TruthDisclosure.WillingKnowersLedger,
                M12JiangShenPresence.InPerson, true), read, write), Is.True);
            RecordM13RouteA(read, write);
            return facts;
        }

        [Test]
        public void WithHanQiaoOutOfOfficeTheHarborStaffGuaranteeTheBerthsBeforeTheLanding()
        {
            var facts = SeedThroughM13WithHanOutOfOffice();
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            var before = new Dictionary<string, int>(facts);
            Assert.That(M14StraitArrival.TryBegin(read, out var visit), Is.True);
            using (visit)
            {
                Assert.That(visit.NeedsActingPortGuarantee, Is.True);
                Assert.That(visit.TryLandAtSquare(), Is.False,
                    "The fleet does not sail into the square without a berth guarantee.");
                Assert.That(visit.TrySecureActingPortGuarantee(), Is.True);
                Assert.That(visit.NeedsActingPortGuarantee, Is.False);
                Assert.That(visit.TrySecureActingPortGuarantee(), Is.False, "A late callback cannot ask twice.");
                Assert.That(visit.ValidPortGuarantee, Is.False, "Papers count only once the fleet is in the square.");
                Assert.That(visit.TryLandAtSquare(), Is.True);
                Assert.That(visit.ValidSupervisionCredentials, Is.True);
                Assert.That(visit.ValidPortGuarantee, Is.True,
                    "The harbor staff on duty signed the berth guarantee in Han's place.");
                Assert.That(facts, Is.EquivalentTo(before), "Asking at the harbor office never writes a save.");

                write(M05LandingFacts.ArrivalSequenceKey, read(M05LandingFacts.ArrivalSequenceKey) + 1);
                Assert.That(visit.ValidPortGuarantee, Is.False);
            }

            var standard = new Dictionary<string, int>();
            SeedThroughM09(standard);
            Func<string, int> readStandard = Reader(standard);
            Action<string, int> writeStandard = (key, value) => standard[key] = value;
            WriteM03Camp(writeStandard, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(readStandard, writeStandard, true);
            RecordM12(readStandard, writeStandard, true);
            RecordM13RouteA(readStandard, writeStandard);
            Assert.That(M14StraitArrival.TryBegin(readStandard, out var standardVisit), Is.True);
            using (standardVisit)
            {
                Assert.That(standardVisit.NeedsActingPortGuarantee, Is.False, "Han still holds the port seal.");
                Assert.That(standardVisit.TrySecureActingPortGuarantee(), Is.False);
            }
        }

        [Test]
        public void ContinueWithHanQiaoOutOfOfficeStopsAtTheHarborOfficeThenClearsTheSquare()
        {
            var root = new GameObject("M14 harbor office guarantee");
            var facts = SeedThroughM13WithHanOutOfOffice();
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                var office = resumed.ActiveStraitCard;
                Assert.That(office, Is.Not.Null);
                Assert.That(office.Heading.text, Does.Contain("港务署"));
                Assert.That(office.Body.text.Replace("\n", ""), Does.Contain("当值的港务人员"));
                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    office.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(office.Canvas,
                        $"m14-harbor-office-card-portrait-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}",
                        320, 800);
                }
                AssertNoClosingPunctuationStartsALine(office.Body);
                office.Choice(0).onClick.Invoke();
                Assert.That(office.IsDisposed, Is.True);
                var landing = resumed.ActiveStraitCard;
                Assert.That(landing, Is.Not.Null, "With the guarantee in hand the anchor comes up.");
                SailOutOfTheYard(landing);
                Assert.That(landing.Heading.text, Does.Contain("拔锚"));
                Assert.That(resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM14Host, Is.Null);
                resumed.Tick(0.016f);
                Assert.That(resumed.ActiveStraitCard, Is.SameAs(landing), "The landing card stays up.");

                landing.Choice(0).onClick.Invoke();
                var m14 = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM14Host;
                var view = m14?.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(facts, Is.EquivalentTo(before), "Walking into the square records nothing yet.");
                view.Pager.FinishAll();
                view.DetainLuJunButton.onClick.Invoke();
                Assert.That(m14.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification),
                    "The harbor staff's guarantee clears the square; the save no longer stops here.");
                view.Pager.FinishAll();
                view.VerifyCivilianExitButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.SettleAyuanSafeButton.onClick.Invoke();
                Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True, "Settling A Yuan saves the passage.");
                Assert.That(saved.Value.ExecutedRoute, Is.EqualTo(M13ApproachRoute.RouteASupervisedCivilian));
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        internal static void RecordM14RouteA(Func<string, int> read, Action<string, int> write)
        {
            Assert.That(M14FinalPassageFacts.TryRecord(new M14FinalPassageRecord(
                M13ApproachRoute.RouteASupervisedCivilian, M14PassageOutcome.RouteASupervisedCivilianEstablished,
                true, M14StraitArrival.StandardDeparting, M14StraitArrival.StandardStaying,
                M14StraitArrival.StandardUndecided, M14BorderForceAction.NotRouteB,
                M14LuJunDisposition.Detained, M14AyuanOutcome.Safe, false, true, true), read, write), Is.True);
        }

        [Test]
        public void LinchaoHomecomingNeedsTheSavedPassageAndNeverWritesTheSave()
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            RecordM12(read, write, true);
            RecordM13RouteA(read, write);
            Assert.That(M15HomecomingArrival.TryBegin(read, out _), Is.False,
                "Without a saved passage the fleet has not come home.");
            RecordM14RouteA(read, write);
            var before = new Dictionary<string, int>(facts);
            Assert.That(M15HomecomingArrival.TryBegin(read, out var visit), Is.True);
            using (visit)
            {
                Assert.That(visit.CeremonyReady, Is.False, "Offering the harbor is not standing at the stele.");
                Assert.That(visit.TryComeAshore(), Is.True);
                Assert.That(visit.CeremonyReady, Is.True);
                Assert.That(visit.TryComeAshore(), Is.False, "A late callback cannot come ashore twice.");
                Assert.That(facts, Is.EquivalentTo(before), "Coming ashore never writes or repairs a save.");

                // The roll call writes its payload before the confirmed
                // marker and asks again just before it.
                write(M15FinalRollCallFacts.ReaderKey, (int)M15RollCallReader.Protagonist);
                Assert.That(visit.CeremonyReady, Is.True, "A commit in progress is still the same ceremony.");
                facts.Remove(M15FinalRollCallFacts.ReaderKey);

                write(M05LandingFacts.ArrivalSequenceKey, read(M05LandingFacts.ArrivalSequenceKey) + 1);
                Assert.That(visit.CeremonyReady, Is.False);
            }
        }

        [Test]
        public void ContinueAfterThePassageComesHomeAndHoldsTheRollCall()
        {
            var root = new GameObject("M15 Linchao homecoming");
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            RecordM12(read, write, true);
            RecordM13RouteA(read, write);
            RecordM14RouteA(read, write);
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                Assert.That(resumed.ActiveStraitCard, Is.Null, "M14 is already saved.");
                var card = resumed.ActiveHomecomingCard;
                Assert.That(card, Is.Not.Null, "After the passage the story goes home to Linchao.");
                Assert.That(card.Heading.text, Does.Contain("回临潮"));
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("临潮"));
                Assert.That(resumed.ActiveCampaignEntry.TryOpenNextMainStoryStage(), Is.False,
                    "A saved passage is not yet the anniversary at the stele.");
                Assert.That(resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM15Host, Is.Null);

                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    card.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        $"m15-homecoming-card-portrait-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}",
                        320, 800);
                }
                Assert.That(card.Choice(0).IsInteractable(), Is.True);
                ComeAshoreWithoutAsking(resumed);
                Assert.That(resumed.ActiveHomecomingCard, Is.Null);
                var m15 = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM15Host;
                var view = m15?.ActiveView;
                Assert.That(view, Is.Not.Null, "Coming ashore opens the anniversary at the stele.");
                Assert.That(view.Heading.text, Does.Contain("纪念日"));
                Assert.That(facts, Is.EquivalentTo(before), "Walking up to the stele records nothing yet.");
                view.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    "m15-stele-portrait-zh", 320, 800);

                view.Pager.FinishAll();
                view.ProtagonistReaderButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.PublicTrueNameButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(view.CarveNamesSteleButton.IsInteractable(), Is.False,
                    "Nobody was asked, so no names can be carved.");
                view.KeepOriginalSteleButton.onClick.Invoke();
                Assert.That(m15.IsCompleted, Is.True);
                resumed.Tick(0.016f);
                Assert.That(m15.ActiveView, Is.SameAs(view), "The closing page stays up after the save.");
                Assert.That(resumed.ActiveHomecomingCard, Is.Null);
                view.Pager.FinishAll();
                view.CloseEndingButton.onClick.Invoke();
                Assert.That(m15.ActiveView, Is.Null);
                Assert.That(M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Reader, Is.EqualTo(M15RollCallReader.Protagonist));
                Assert.That(saved.Value.SteleInscription, Is.EqualTo(M15SteleInscription.KeepOriginal));
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        internal static void RecordM15KeptStele(Func<string, int> read, Action<string, int> write)
        {
            Assert.That(M15FinalRollCallFacts.TryRecord(new M15FinalRollCallRecord(
                M15RollCallReader.Protagonist, M15FinalIdentityResponse.PublicTrueName,
                M15PensionClosure.StoppedAndReconciled, M15SteleInscription.KeepOriginal,
                0, true), read, write), Is.True);
        }

        // Through the saved M14 passage: the fleet is due home to Linchao.
        internal static Dictionary<string, int> SeedThroughM14(bool shenCame = true)
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, shenCame);
            RecordM12(read, write, shenCame);
            RecordM13RouteA(read, write);
            RecordM14RouteA(read, write);
            return facts;
        }

        private static Dictionary<string, int> SeedThroughM15()
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            RecordM12(read, write, true);
            RecordM13RouteA(read, write);
            RecordM14RouteA(read, write);
            RecordM15KeptStele(read, write);
            return facts;
        }

        // Through M15 with the banquet answered, so the afternoon is next.
        internal static Dictionary<string, int> SeedThroughBanquet(M15ShenFuturePlan plan)
        {
            var facts = SeedThroughM15();
            Assert.That(M15FinalRollCallFacts.TryRecordShenFuturePlan(
                plan, Reader(facts), (key, value) => facts[key] = value), Is.True);
            return facts;
        }

        [Test]
        public void ShenLisBanquetQuestionIsSavedOnceAfterTheRollCall()
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            RecordM12(read, write, true);
            RecordM13RouteA(read, write);
            RecordM14RouteA(read, write);
            Assert.That(M15FinalRollCallFacts.TryRecordShenFuturePlan(
                M15ShenFuturePlan.OpenWorkshopTogether, read, write), Is.False,
                "No banquet before the roll call is saved.");
            Assert.That(M16AfternoonArrival.BanquetDue(read), Is.False);

            RecordM15KeptStele(read, write);
            Assert.That(M16AfternoonArrival.BanquetDue(read), Is.True, "She stayed with the crew, so she asks.");
            Assert.That(M16AfternoonArrival.TryBegin(read, out _), Is.False,
                "The afternoon waits until you have answered her.");
            Assert.That(M15FinalRollCallFacts.TryRecordShenFuturePlan((M15ShenFuturePlan)9, read, write), Is.False);
            Assert.That(M15FinalRollCallFacts.TryRecordShenFuturePlan(
                M15ShenFuturePlan.KeepSailing, read, write), Is.True);
            Assert.That(M15FinalRollCallFacts.TryRecordShenFuturePlan(
                M15ShenFuturePlan.KeepSailing, read, write), Is.True, "Saving the same answer again is a retry.");
            Assert.That(M15FinalRollCallFacts.TryRecordShenFuturePlan(
                M15ShenFuturePlan.PartWays, read, write), Is.False, "A saved answer is not rewritten.");
            Assert.That(M15FinalRollCallFacts.TryReadShenFuturePlan(read, out M15ShenFuturePlan? saved), Is.True);
            Assert.That(saved, Is.EqualTo(M15ShenFuturePlan.KeepSailing));
            Assert.That(M16AfternoonArrival.BanquetDue(read), Is.False);
            Assert.That(M16AfternoonArrival.TryBegin(read, out var visit), Is.True);
            visit.Dispose();
            Assert.That(M16AfternoonArrival.ResolveClosingTone(read),
                Is.EqualTo(M16RespectAgencyTone.RespectedOthersChoices), "Going to sea is not a parting.");

            facts[M15FinalRollCallFacts.ShenFuturePlanKey] = (int)M15ShenFuturePlan.PartWays;
            Assert.That(M16AfternoonArrival.ResolveClosingTone(read),
                Is.EqualTo(M16RespectAgencyTone.PartedWaysWithClosure),
                "Telling her you part ways means she only comes to settle things.");

            facts[M15FinalRollCallFacts.ConfirmedKey] = 0;
            Assert.That(M15FinalRollCallFacts.TryReadShenFuturePlan(read, out _), Is.False,
                "An answer without a confirmed roll call is a torn save.");
            Assert.That(M15FinalRollCallFacts.HasAnyPersistedFacts(read), Is.True);
            facts[M15FinalRollCallFacts.ConfirmedKey] = 1;

            Assert.That(M15FinalRollCallFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(read(M15FinalRollCallFacts.ShenFuturePlanKey), Is.Zero, "A new voyage forgets the answer.");

            var split = new Dictionary<string, int>();
            SeedThroughM09(split);
            RecordM10AndM11(Reader(split), (key, value) => split[key] = value, false);
            Assert.That(M16AfternoonArrival.BanquetDue(Reader(split)), Is.False);
            Assert.That(M16AfternoonArrival.BanquetSettled(Reader(split)), Is.True,
                "She left the crew in M08, so nobody asks at the banquet.");
        }

        [Test]
        public void LinchaoAfternoonNeedsTheSavedRollCallAndNeverWritesTheSave()
        {
            var facts = new Dictionary<string, int>();
            SeedThroughM09(facts);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            RecordM10AndM11(read, write, true);
            RecordM12(read, write, true);
            RecordM13RouteA(read, write);
            RecordM14RouteA(read, write);
            Assert.That(M16AfternoonArrival.TryBegin(read, out _), Is.False,
                "Without a saved roll call the epilogue has not started.");
            RecordM15KeptStele(read, write);
            Assert.That(M15FinalRollCallFacts.TryRecordShenFuturePlan(
                M15ShenFuturePlan.OpenWorkshopTogether, read, write), Is.True);
            var before = new Dictionary<string, int>(facts);
            Assert.That(M16AfternoonArrival.TryBegin(read, out var visit), Is.True);
            using (visit)
            {
                Assert.That(visit.AtLinchaoAfternoon, Is.False, "Offering the afternoon is not being outside.");
                Assert.That(visit.ShenLiWillingToMeet, Is.True, "She stayed with the crew in M08.");
                Assert.That(visit.ClosingTone, Is.EqualTo(M16RespectAgencyTone.RespectedOthersChoices),
                    "Liang Bo chose for himself and Shen Li was asked first.");
                Assert.That(visit.TryStepOutside(), Is.True);
                Assert.That(visit.AtLinchaoAfternoon, Is.True);
                Assert.That(visit.TryStepOutside(), Is.False, "A late callback cannot step out twice.");
                Assert.That(facts, Is.EquivalentTo(before), "Stepping out never writes or repairs a save.");

                write(M16EpilogueFacts.StandingSpotKey, (int)M16StandingSpot.MemorialSteleSunset);
                Assert.That(visit.AtLinchaoAfternoon, Is.True, "An epilogue commit in progress is the same afternoon.");
                facts.Remove(M16EpilogueFacts.StandingSpotKey);

                write(M05LandingFacts.ArrivalSequenceKey, read(M05LandingFacts.ArrivalSequenceKey) + 1);
                Assert.That(visit.AtLinchaoAfternoon, Is.False);
            }
        }

        [Test]
        public void ClosingToneOnlyCountsChoicesThatRecordWhetherSomeoneWasAsked()
        {
            var standard = new Dictionary<string, int>();
            SeedThroughM09(standard);
            RecordM10AndM11(Reader(standard), (key, value) => standard[key] = value, true);
            Assert.That(M16AfternoonArrival.ResolveClosingTone(Reader(standard)),
                Is.EqualTo(M16RespectAgencyTone.RespectedOthersChoices));

            var split = new Dictionary<string, int>();
            SeedThroughM09(split);
            RecordM10AndM11(Reader(split), (key, value) => split[key] = value, false);
            Assert.That(M16AfternoonArrival.ShenLiStillAround(Reader(split)), Is.False);
            Assert.That(M16AfternoonArrival.ResolveClosingTone(Reader(split)),
                Is.EqualTo(M16RespectAgencyTone.ShenLiDeclinedMeeting),
                "She split from the crew in M08, so she never speaks the closing line.");

            var even = new Dictionary<string, int>();
            SeedThroughM09(even);
            Func<string, int> readEven = Reader(even);
            Action<string, int> writeEven = (key, value) => even[key] = value;
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                false, false, true), readEven, writeEven), Is.True);
            writeEven(M08FirstWorldNoticeFacts.ShenDivisionKey, (int)M08ShenDivision.ContinueTogether);
            Assert.That(M11ReverseRescueFacts.TryRecord(new M11ReverseRescueRecord(
                true, M11PassEntryMethod.LandGateNegotiation, true,
                M11ThirdSquadConscriptionStance.NotInPass, M11RescueProvider.ShenLiShallowBoat, 3, true,
                M11ShenDivisionPact.CallItEvenNextTime), readEven, writeEven), Is.True);
            Assert.That(M16AfternoonArrival.ResolveClosingTone(readEven),
                Is.EqualTo(M16RespectAgencyTone.NeutralMixedExperience),
                "Calling it even keeps a promise but does not record asking her first.");

            standard[M07ExtractionFacts.LiangChoiceKey] = (int)M07LiangChoice.ForcedToBoard;
            Assert.That(M16AfternoonArrival.ResolveClosingTone(Reader(standard)),
                Is.EqualTo(M16RespectAgencyTone.NeutralMixedExperience),
                "One recorded override is not yet a habit of deciding for others.");

            foreach (var (liang, resolution, expected) in new[]
            {
                (M07LiangChoice.StayOnIsland, RC02Resolution.ExposeImpostor,
                    M16RespectAgencyTone.NeutralMixedExperience),
                (M07LiangChoice.ForcedToBoard, RC02Resolution.ExposeImpostor,
                    M16RespectAgencyTone.DecidedForOthersOften),
                (M07LiangChoice.ForcedToBoard, RC02Resolution.AdoptAsShiLeng,
                    M16RespectAgencyTone.NeutralMixedExperience),
                (M07LiangChoice.StayOnIsland, RC02Resolution.AdoptAsShiLeng,
                    M16RespectAgencyTone.RespectedOthersChoices)
            })
            {
                var facts = new Dictionary<string, int>();
                SeedThroughM09(facts);
                facts[M07ExtractionFacts.LiangChoiceKey] = (int)liang;
                bool adopted = resolution == RC02Resolution.AdoptAsShiLeng;
                Assert.That(RC02ZhengYuanFacts.TryRecord(new RC02ZhengYuanRecord(
                    RC02IntakeChecks.All, true, resolution, adopted, adopted, false),
                    Reader(facts), (key, value) => facts[key] = value), Is.True);
                RecordM10AndM11(Reader(facts), (key, value) => facts[key] = value, true);
                Assert.That(M16AfternoonArrival.ResolveClosingTone(Reader(facts)),
                    Is.EqualTo(expected), $"{liang} / {resolution}");
            }
        }

        [Test]
        public void ContinueAfterTheRollCallSpendsAnOrdinaryAfternoonInLinchao()
        {
            var root = new GameObject("M16 Linchao afternoon");
            var facts = SeedThroughBanquet(M15ShenFuturePlan.OpenWorkshopTogether);
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                Assert.That(resumed.ActiveHomecomingCard, Is.Null, "M15 is already saved.");
                Assert.That(resumed.ActiveBanquetCard, Is.Null, "The banquet is already answered.");
                var card = resumed.ActiveAfternoonCard;
                Assert.That(card, Is.Not.Null, "After the roll call the story stays in Linchao for the epilogue.");
                Assert.That(card.Heading.text, Does.Contain("纪念日之后"));
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("临潮"));
                Assert.That(resumed.ActiveCampaignEntry.TryOpenNextMainStoryStage(), Is.False,
                    "A saved roll call is not yet the afternoon walk.");
                Assert.That(resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM16Host, Is.Null);

                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    card.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        $"m16-afternoon-card-portrait-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}",
                        320, 800);
                }
                AssertNoClosingPunctuationStartsALine(card.Body);
                Assert.That(card.Choice(0).IsInteractable(), Is.True);
                card.Choice(0).onClick.Invoke();
                Assert.That(resumed.ActiveAfternoonCard, Is.Null);
                var m16 = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM16Host;
                var view = m16?.ActiveView;
                Assert.That(view, Is.Not.Null, "Stepping out opens the ordinary afternoon.");
                Assert.That(view.Heading.text, Does.Contain("普通的下午"));
                Assert.That(facts, Is.EquivalentTo(before), "Walking out records nothing yet.");
                view.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    "m16-afternoon-portrait-zh", 320, 800);

                view.Pager.FinishAll();
                view.ProceedToDeskButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.StepOutsideButton.onClick.Invoke();
                Assert.That(m16.Session.Phase, Is.EqualTo(M16Phase.FinalStandingAndFadeOut));
                view.Pager.FinishAll();
                Assert.That(view.Body.text.Replace("\n", ""), Does.Contain("椅子给你留着"),
                    "Asking first all the way gets Shen Li's respected line.");
                view.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                    "m16-evening-portrait-zh", 320, 800);
                view.SteleButton.onClick.Invoke();
                Assert.That(m16.IsCompleted, Is.True);
                resumed.Tick(0.016f);
                Assert.That(m16.ActiveView, Is.SameAs(view), "The closing page stays up after the save.");
                Assert.That(resumed.ActiveAfternoonCard, Is.Null);
                view.Pager.FinishAll();
                view.CloseEndingButton.onClick.Invoke();
                Assert.That(m16.ActiveView, Is.Null);
                Assert.That(M16EpilogueFacts.TryRead(read, out M16EpilogueRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.StandingSpot, Is.EqualTo(M16StandingSpot.MemorialSteleSunset));
                Assert.That(saved.Value.ShenLiWillingToMeet, Is.True);
                Assert.That(saved.Value.ClosingTone, Is.EqualTo(M16RespectAgencyTone.RespectedOthersChoices));
                Assert.That(resumed.ActiveCampaignEntry.CommandHub.FinaleHub.EvaluateNextStage(),
                    Is.EqualTo(ReturnFinaleStage.Completed));
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AtTheBanquetTellingShenLiYouPartLeadsToHerSettlingThingsAtTheEnd()
        {
            var root = new GameObject("M15 banquet");
            var facts = SeedThroughM15();
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            var before = new Dictionary<string, int>(facts);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                var card = resumed.ActiveBanquetCard;
                Assert.That(card, Is.Not.Null, "The evening of the roll call, Shen Li asks at the banquet.");
                Assert.That(resumed.ActiveAfternoonCard, Is.Null);
                Assert.That(card.Heading.text, Does.Contain("小宴"));
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("她问你"));
                Assert.That(card.ChoiceCount, Is.EqualTo(3));
                resumed.Tick(0.016f);
                Assert.That(resumed.ActiveBanquetCard, Is.SameAs(card), "The question waits for an answer.");
                Assert.That(facts, Is.EquivalentTo(before), "Asking records nothing.");

                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    card.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        $"m15-banquet-card-portrait-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}",
                        320, 800);
                }
                AssertNoClosingPunctuationStartsALine(card.Body);
                card.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "m15-banquet-card-landscape-zh", 1280, 720);
                card.LayoutForViewportAspect(320f / 800f);

                card.Choice(2).onClick.Invoke();
                Assert.That(M15FinalRollCallFacts.TryReadShenFuturePlan(read, out M15ShenFuturePlan? plan), Is.True);
                Assert.That(plan, Is.EqualTo(M15ShenFuturePlan.PartWays));
                Assert.That(resumed.ActiveBanquetCard, Is.SameAs(card), "Her answer shows on the same card.");
                Assert.That(card.ChoiceCount, Is.EqualTo(1));
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("端着碗坐到长桌另一头"));
                Assert.That(card.Body.text, Does.Not.Contain("我来修"), "She has left the table.");
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "m15-banquet-part-portrait-zh", 320, 800);
                resumed.Tick(0.016f);
                Assert.That(resumed.ActiveBanquetCard, Is.SameAs(card), "The answer stays up until you leave.");

                card.Choice(0).onClick.Invoke();
                Assert.That(resumed.ActiveBanquetCard, Is.Null);
                var afternoon = resumed.ActiveAfternoonCard;
                Assert.That(afternoon, Is.Not.Null, "After the banquet the days in Linchao go on.");
                afternoon.Choice(0).onClick.Invoke();
                var m16 = resumed.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM16Host;
                var view = m16?.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(m16.Session.ClosingTone, Is.EqualTo(M16RespectAgencyTone.PartedWaysWithClosure));
                view.Pager.FinishAll();
                view.ProceedToDeskButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.StepOutsideButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(view.Body.text.Replace("\n", ""), Does.Contain("账也清了"),
                    "She comes only to settle things.");
                Assert.That(view.Body.text, Does.Not.Contain("椅子给你留着"));
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void UnprovenOrMissingSceneContextCannotOpenAnyFinaleStage()
        {
            var root = new GameObject("UnprovenFinaleContextRoot");
            var values = new Dictionary<string, int>();
            SeedThroughM09(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var context = new ReturnFinaleFlowContext();

            try
            {
                Assert.That(context.ReadCivilianCounts(), Is.EqualTo(default(M14CivilianCounts)));
                Assert.That(context.ConsentedVerifiedNamesCount(), Is.Zero);

                using (var flow = new ReturnFinaleFlowHost(root.transform, context, read, write))
                {
                    Assert.That(flow.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M10Assembly));
                    Assert.That(flow.TryOpenNextStage(), Is.False);
                    Assert.That(flow.HasActiveHost, Is.False);
                    Assert.That(root.transform.childCount, Is.Zero);

                    // Null delegate must fail closed without throwing.
                    context.AtJingwanAssembly = null;
                    Assert.That(flow.TryOpenNextStage(), Is.False);
                    Assert.That(flow.HasActiveHost, Is.False);

                    // Open M10 once observed, settle M10, and verify a missing M11
                    // delegate fails closed without tearing down the prior active host.
                    context.AtJingwanAssembly = () => true;
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M10Assembly));
                    var m10Host = flow.ActiveM10Host;
                    Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                        true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                        M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                        false, false, true), read, write), Is.True);

                    context.AtHuilanPass = null;
                    Assert.That(flow.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M11ReverseRescue));
                    Assert.That(flow.TryOpenNextStage(), Is.False);
                    Assert.That(flow.ActiveM10Host, Is.SameAs(m10Host));
                    Assert.That(m10Host.IsDisposed, Is.False);

                    // Unproven defaults also block M12 through M16 even when prior chapters exist.
                    flow.CloseActiveHost();
                    Assert.That(M11ReverseRescueFacts.TryRecord(new M11ReverseRescueRecord(
                        true, M11PassEntryMethod.LandGateNegotiation, true,
                        M11ThirdSquadConscriptionStance.NotInPass,
                        M11RescueProvider.FallbackPaidArtisans, 0, false,
                        M11ShenDivisionPact.NoneShenAbsent), read, write), Is.True);
                    Assert.That(flow.TryOpenNextStage(), Is.False);

                    Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                        true, true, M12LuConfrontationReply.YouSaidThatLastTime,
                        false, M12StatementFlags.RequiredBase, false, false,
                        M12TruthDisclosure.SealTruth), read, write), Is.True);
                    Assert.That(flow.TryOpenNextStage(), Is.False);

                    Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                        M13ApproachRoute.RouteASupervisedCivilian, true, false, false, false),
                        read, write), Is.True);
                    Assert.That(flow.TryOpenNextStage(), Is.False);

                    Assert.That(M14FinalPassageFacts.TryRecord(new M14FinalPassageRecord(
                        M13ApproachRoute.RouteASupervisedCivilian,
                        M14PassageOutcome.RouteASupervisedCivilianEstablished,
                        true, 12, 2, 1, M14BorderForceAction.NotRouteB,
                        M14LuJunDisposition.RelievedOfCommand, M14AyuanOutcome.Safe, false),
                        read, write), Is.True);
                    Assert.That(flow.TryOpenNextStage(), Is.False);

                    Assert.That(M15FinalRollCallFacts.TryRecord(new M15FinalRollCallRecord(
                        M15RollCallReader.Protagonist,
                        M15FinalIdentityResponse.PublicTrueName,
                        M15PensionClosure.StoppedAndReconciled,
                        M15SteleInscription.CarveConsentedVerifiedNames,
                        12, false), read, write), Is.True);
                    Assert.That(flow.TryOpenNextStage(), Is.False);
                    Assert.That(flow.HasActiveHost, Is.False);
                    Assert.That(root.transform.childCount, Is.Zero);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void M15EndingStaysOpenUntilContinueThenFlowOpensM16()
        {
            var root = new GameObject("FinaleFlowM15EndingRoot");
            var values = new Dictionary<string, int>();
            SeedThroughM09(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;

            try
            {
                Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                    true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                    M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                    false, false, true), read, write), Is.True);
                Assert.That(M11ReverseRescueFacts.TryRecord(new M11ReverseRescueRecord(
                    true, M11PassEntryMethod.LandGateNegotiation, true,
                    M11ThirdSquadConscriptionStance.NotInPass,
                    M11RescueProvider.FallbackPaidArtisans, 0, false,
                    M11ShenDivisionPact.NoneShenAbsent), read, write), Is.True);
                Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                    true, true, M12LuConfrontationReply.YouSaidThatLastTime,
                    false, M12StatementFlags.RequiredBase, false, false,
                    M12TruthDisclosure.SealTruth), read, write), Is.True);
                Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                    M13ApproachRoute.RouteASupervisedCivilian, true, false, false, false),
                    read, write), Is.True);
                Assert.That(M14FinalPassageFacts.TryRecord(new M14FinalPassageRecord(
                    M13ApproachRoute.RouteASupervisedCivilian,
                    M14PassageOutcome.RouteASupervisedCivilianEstablished,
                    true, 12, 2, 1, M14BorderForceAction.NotRouteB,
                    M14LuJunDisposition.RelievedOfCommand, M14AyuanOutcome.Safe, false),
                    read, write), Is.True);

                using (var flow = new ReturnFinaleFlowHost(
                    root.transform, ObservedFinaleScenes(), read, write))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M15FinalRollCall));
                    var m15Host = flow.ActiveM15Host;
                    var m15View = m15Host.ActiveView;
                    m15View.HanQiaoReaderButton.onClick.Invoke();
                    m15View.PrivateCustodianButton.onClick.Invoke();
                    m15View.LeaveBlankSteleButton.onClick.Invoke();

                    // Saved at the choice; the stele result stays on screen.
                    Assert.That(m15Host.IsCompleted, Is.True);
                    Assert.That(flow.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M16Epilogue));
                    Assert.That(m15Host.ActiveView, Is.SameAs(m15View));
                    Assert.That(m15View.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                    m15View.Pager.FinishAll();
                    Assert.That(m15View.Body.text, Does.Contain("one line is left empty"));
                    Assert.That(m15View.CloseEndingButton.interactable, Is.True);

                    // Polling the flow neither retires the ending nor opens M16.
                    Assert.That(flow.TryOpenNextStage(), Is.False);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M15FinalRollCall));
                    Assert.That(flow.ActiveM15Host, Is.SameAs(m15Host));
                    Assert.That(flow.HasActiveHost, Is.True);
                    Assert.That(flow.ActiveM16Host, Is.Null);

                    m15View.CloseEndingButton.onClick.Invoke();
                    Assert.That(m15View.IsDisposed, Is.True);
                    Assert.That(m15Host.ActiveView, Is.Null);
                    Assert.That(flow.HasActiveHost, Is.False);

                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M16Epilogue));
                    Assert.That(flow.ActiveM16Host.ActiveView, Is.Not.Null);
                    Assert.That(m15Host.IsDisposed, Is.True);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FailsClosedBeforeM09AndResumesAtExactNextUncompletedStage()
        {
            var root = new GameObject("FinaleFlowResumeRoot");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            try
            {
                using (var flow = new ReturnFinaleFlowHost(
                    root.transform, ObservedFinaleScenes(), read, write))
                {
                    Assert.That(flow.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.None));
                    Assert.That(flow.TryOpenNextStage(), Is.False);

                    SeedThroughM09(values);
                    Assert.That(flow.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M10Assembly));

                    // Seed M10, M11, and M12 (SealTruth) directly as if resuming a mid-Act-3 save.
                    Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                        true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                        M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                        false, false, true), read, write), Is.True);
                    Assert.That(M11ReverseRescueFacts.TryRecord(new M11ReverseRescueRecord(
                        true, M11PassEntryMethod.LandGateNegotiation, true,
                        M11ThirdSquadConscriptionStance.NotInPass,
                        M11RescueProvider.FallbackPaidArtisans, 0, false,
                        M11ShenDivisionPact.NoneShenAbsent), read, write), Is.True);
                    Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                        m03PriorConfession: true,
                        m03SecrecyPromised: true,
                        luReply: M12LuConfrontationReply.YouSaidThatLastTime,
                        shenLiParticipating: false,
                        statementsHeard: M12StatementFlags.RequiredBase,
                        linSuEchoHeard: false,
                        m10HanExposedPublicly: false,
                        disclosure: M12TruthDisclosure.SealTruth), read, write), Is.True);

                    Assert.That(flow.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M13DepartureRisk));
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M13DepartureRisk));
                    Assert.That(flow.ActiveM13Host, Is.Not.Null);
                    // Cannot re-open the same stage while already open.
                    Assert.That(flow.TryOpenNextStage(), Is.False);

                    // Seed M13 & M14 and verify M15 automatically derives BridgeTruthSealed == true from M12.
                    Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                        M13ApproachRoute.RouteASupervisedCivilian, true, false, false, false),
                        read, write), Is.True);
                    Assert.That(M14FinalPassageFacts.TryRecord(new M14FinalPassageRecord(
                        M13ApproachRoute.RouteASupervisedCivilian,
                        M14PassageOutcome.RouteASupervisedCivilianEstablished,
                        true, 12, 2, 1, M14BorderForceAction.NotRouteB,
                        M14LuJunDisposition.RelievedOfCommand, M14AyuanOutcome.Safe, false),
                        read, write), Is.True);

                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M15FinalRollCall));
                    Assert.That(flow.ActiveM15Host, Is.Not.Null);
                    Assert.That(flow.ActiveM15Host.Session.BridgeTruthSealed, Is.True);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FullM10ThroughM16ChainAdvancesThroughEveryLiveHostToCompletion()
        {
            var root = new GameObject("FinaleFlowFullChainRoot");
            var values = new Dictionary<string, int>();
            SeedThroughM09(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            try
            {
                using (var flow = new ReturnFinaleFlowHost(
                    root.transform, ObservedFinaleScenes(), read, write))
                {
                    // M10
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M10Assembly));
                    var m10 = flow.ActiveM10Host.Session;
                    Assert.That(m10.TryObserveWorldNoticeThree(), Is.True);
                    Assert.That(m10.TryReconcileThreeRecords(true), Is.True);
                    Assert.That(m10.TrySecureBattleReportCopy(M10BattleReportSource.CarriedFromM02), Is.True);
                    Assert.That(m10.TryDecideHanLedgerUse(M10HanLedgerUse.KeepConfidential), Is.True);
                    Assert.That(m10.TrySignSupplyContract(M10SupplyContractStatus.SignedFullCoverage), Is.True);
                    Assert.That(m10.TryReceiveBellTowerSeizureReport(), Is.True);
                    Assert.That(m10.TryCommit(read, write), Is.True);

                    // M11
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M11ReverseRescue));
                    var m11 = flow.ActiveM11Host.Session;
                    Assert.That(m11.TryObserveThreeBellsAndEnter(M11PassEntryMethod.LandGateNegotiation), Is.True);
                    Assert.That(m11.TryObserveConscriptionAndCoverReturnees(), Is.True);
                    Assert.That(m11.TryHearShenLiFogCall(), Is.True);
                    Assert.That(m11.TryHearShenLiFogCall(), Is.True);
                    Assert.That(m11.TryHearShenLiFogCall(), Is.True);
                    Assert.That(m11.TryAnswerPresentForShenLiExtraction(), Is.True);
                    Assert.That(m11.TryChooseDivisionPact(M11ShenDivisionPact.MutualConsultAndDivision), Is.True);
                    Assert.That(m11.TryCommit(read, write), Is.True);

                    // M12
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M12BridgeTruth));
                    var m12 = flow.ActiveM12Host.Session;
                    Assert.That(m12.TryConfrontLuJun(M12LuConfrontationReply.YouSaidThatLastTime), Is.True);
                    Assert.That(m12.TryHearStatement(M12StatementFlags.JiangShenHeard), Is.True);
                    Assert.That(m12.TryHearStatement(M12StatementFlags.HanAndYiLeiHeard), Is.True);
                    Assert.That(m12.TryHearStatement(M12StatementFlags.ShenLiHeard), Is.True);
                    Assert.That(m12.TryDecideTruthAndCommit(M12TruthDisclosure.PublishTruth, read, write), Is.True);

                    // M13
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M13DepartureRisk));
                    Assert.That(flow.ActiveM13Host.Session.TryConfirmDeparture(
                        M13ApproachRoute.RouteASupervisedCivilian, read, write), Is.True);

                    // M14
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M14FinalPassage));
                    var m14 = flow.ActiveM14Host.Session;
                    Assert.That(m14.TryResolveRouteASupervisedSquare(
                        validSupervisionCredentials: true,
                        validPortGuarantee: true,
                        luJunDisposition: M14LuJunDisposition.RelievedOfCommand), Is.True);
                    Assert.That(m14.TryVerifyCivilianExit(12, 2, 1), Is.True);
                    Assert.That(m14.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, write), Is.True);

                    // M15
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M15FinalRollCall));
                    Assert.That(flow.ActiveM15Host.Session.BridgeTruthSealed, Is.False);
                    var m15View = flow.ActiveM15Host.ActiveView;
                    m15View.ProtagonistReaderButton.onClick.Invoke();
                    m15View.PublicTrueNameButton.onClick.Invoke();
                    m15View.CarveNamesSteleButton.onClick.Invoke();
                    Assert.That(flow.ActiveM15Host.IsCompleted, Is.True);

                    // Polling the saved roll call must not close the stele result.
                    Assert.That(flow.TryOpenNextStage(), Is.False);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M15FinalRollCall));
                    Assert.That(flow.ActiveM15Host.ActiveView, Is.SameAs(m15View));
                    m15View.Pager.FinishAll();
                    m15View.CloseEndingButton.onClick.Invoke();

                    // M16
                    Assert.That(flow.TryOpenNextStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M16Epilogue));
                    var m16View = flow.ActiveM16Host.ActiveView;
                    m16View.ProceedToDeskButton.onClick.Invoke();
                    m16View.StepOutsideButton.onClick.Invoke();
                    m16View.PierButton.onClick.Invoke();
                    Assert.That(flow.ActiveM16Host.IsCompleted, Is.True);

                    // Polling the persisted stage must not close the ending.
                    Assert.That(flow.TryOpenNextStage(), Is.False);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M16Epilogue));
                    Assert.That(flow.ActiveM16Host.ActiveView, Is.SameAs(m16View));
                    m16View.Pager.FinishAll();
                    m16View.CloseEndingButton.onClick.Invoke();

                    Assert.That(flow.TryOpenNextStage(), Is.False);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.Completed));
                    Assert.That(flow.HasActiveHost, Is.False);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AssemblyCallbackClosingFlowCannotPublishLateStage()
        {
            AssertAssemblyCallbackCancellingFlowCannotPublishLateStage(false);
        }

        [Test]
        public void AssemblyCallbackDisposingFlowCannotPublishLateStage()
        {
            AssertAssemblyCallbackCancellingFlowCannotPublishLateStage(true);
        }

        private static void AssertAssemblyCallbackCancellingFlowCannotPublishLateStage(bool disposeFlow)
        {
            var root = new GameObject("Finale flow cancelled during assembly entry");
            var values = new Dictionary<string, int>();
            SeedThroughM09(values);
            var context = ObservedFinaleScenes();
            ReturnFinaleFlowHost flow = null;
            int writes = 0;
            try
            {
                context.AtJingwanAssembly = () =>
                {
                    if (disposeFlow) flow.Dispose();
                    else flow.CloseActiveHost();
                    return true;
                };
                flow = new ReturnFinaleFlowHost(root.transform, context, Reader(values),
                    (k, v) => { writes++; values[k] = v; });
                Assert.That(flow.TryOpenNextStage(), Is.False);
                Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.None));
                Assert.That(flow.HasActiveHost, Is.False);
                Assert.That(flow.ActiveM10Host, Is.Null);
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(writes, Is.Zero);
                context.AtJingwanAssembly = () => true;
                Assert.That(flow.TryOpenNextStage(), Is.EqualTo(!disposeFlow));
            }
            finally
            {
                flow?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AssemblyCallbackCannotRecursivelyDispatchNextStage()
        {
            var root = new GameObject("Finale flow nested stage opening");
            var values = new Dictionary<string, int>();
            SeedThroughM09(values);
            var context = ObservedFinaleScenes();
            ReturnFinaleFlowHost flow = null;
            bool attempted = false;
            try
            {
                context.AtJingwanAssembly = () =>
                {
                    if (!attempted)
                    {
                        attempted = true;
                        Assert.That(flow.TryOpenNextStage(), Is.False);
                    }
                    return true;
                };
                flow = new ReturnFinaleFlowHost(root.transform, context, Reader(values),
                    (k, v) => values[k] = v);
                Assert.That(flow.TryOpenNextStage(), Is.True);
                Assert.That(attempted, Is.True);
                Assert.That(flow.CurrentStage, Is.EqualTo(ReturnFinaleStage.M10Assembly));
                Assert.That(flow.ActiveM10Host.ActiveView, Is.Not.Null);
                flow.CloseActiveHost();
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(flow.TryOpenNextStage(), Is.True);
            }
            finally
            {
                flow?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposalClosesActiveSubHostAndRejectsFurtherOpens()
        {
            var root = new GameObject("FinaleFlowDisposeRoot");
            var values = new Dictionary<string, int>();
            SeedThroughM09(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            try
            {
                var flow = new ReturnFinaleFlowHost(
                    root.transform, ObservedFinaleScenes(), read, write);
                Assert.That(flow.TryOpenNextStage(), Is.True);
                var m10Host = flow.ActiveM10Host;
                Assert.That(m10Host.IsDisposed, Is.False);

                flow.Dispose();
                Assert.That(flow.IsDisposed, Is.True);
                Assert.That(flow.HasActiveHost, Is.False);
                Assert.That(m10Host.IsDisposed, Is.True);
                Assert.That(flow.TryOpenNextStage(), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
