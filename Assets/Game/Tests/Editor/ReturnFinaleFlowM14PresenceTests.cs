using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class ReturnFinaleFlowM14PresenceTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedThroughM13RouteA(Dictionary<string, int> values)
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
                taoJiRescued: true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            values[M02OfficialDockFacts.LivingRegistrationStampedKey] = 1;
            Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                20, 23, M09BerthExchangeFlags.HanQiaoCivilianVoyage,
                false, false), read, write), Is.True);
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
                M12TruthDisclosure.WillingKnowersLedger,
                M12JiangShenPresence.None, yiLeiPresentWithAuthority: true), read, write), Is.True);
            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                M13ApproachRoute.RouteASupervisedCivilian, true, false, false, false),
                read, write), Is.True);
        }

        [Test]
        public void FinaleFlowDefaultsM14PresenceConservativelyAndFailsClosedWhenDelegatesAreNull()
        {
            var root = new GameObject("FinaleFlowM14DefaultRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedThroughM13RouteA(values);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;

                // Nulling either M14 witness delegate must fail closed without throwing or opening M14.
                var nullYiLeiContext = new ReturnFinaleFlowContext
                {
                    AtStraitAction = () => true,
                    ValidSupervisionCredentials = () => true,
                    ValidPortGuarantee = () => true,
                    ReadCivilianCounts = () => new M14CivilianCounts(12, 2, 1),
                    M14YiLeiPresentWithAuthority = null
                };
                using (var finale = new ReturnFinaleFlowHost(root.transform, nullYiLeiContext, read, write))
                {
                    Assert.That(finale.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M14FinalPassage));
                    Assert.That(finale.TryOpenNextStage(), Is.False);
                    Assert.That(finale.ActiveM14Host, Is.Null);
                }

                var nullLuJunContext = new ReturnFinaleFlowContext
                {
                    AtStraitAction = () => true,
                    ValidSupervisionCredentials = () => true,
                    ValidPortGuarantee = () => true,
                    ReadCivilianCounts = () => new M14CivilianCounts(12, 2, 1),
                    M14LuJunPresentAtPass = null
                };
                using (var finale = new ReturnFinaleFlowHost(root.transform, nullLuJunContext, read, write))
                {
                    Assert.That(finale.TryOpenNextStage(), Is.False);
                    Assert.That(finale.ActiveM14Host, Is.Null);
                }

                // Default M14 callbacks stay false even when M12 YiLeiPresentWithAuthority
                // and generic M14 ValidSupervisionCredentials are true.
                var defaultContext = new ReturnFinaleFlowContext
                {
                    YiLeiPresentWithAuthority = () => true,
                    AtStraitAction = () => true,
                    ValidSupervisionCredentials = () => true,
                    ValidPortGuarantee = () => true,
                    ReadCivilianCounts = () => new M14CivilianCounts(12, 2, 1)
                };
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var finale = new ReturnFinaleFlowHost(root.transform, defaultContext, read, write))
                {
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var view = finale.ActiveM14Host.ActiveView;
                    Assert.That(view, Is.Not.Null);

                    view.Pager.FinishAll();
                    view.RelieveLuJunButton.onClick.Invoke();
                    StringAssert.DoesNotContain("伊蕾把监察副本一页一页摊开", view.Pager.FullText);
                    StringAssert.DoesNotContain("钟楼的栏杆边，陆钧站在高处", view.Pager.FullText);
                    StringAssert.Contains("核验过的监察副本和港务担保摊在副手面前", view.Pager.FullText);

                    view.Pager.FinishAll();
                    view.VerifyCivilianExitButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    view.SettleAyuanSafeButton.onClick.Invoke();
                    Assert.That(finale.ActiveM14Host.IsCompleted, Is.True);
                    Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
                    Assert.That(saved.HasValue, Is.True);
                    Assert.That(saved.Value.YiLeiPresentWithAuthority, Is.False);
                    Assert.That(saved.Value.LuJunPresentAtPass, Is.False);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinaleFlowForwardsVerifiedM14WitnessContextAndBlocksSettlementWhenPresenceChanges()
        {
            var root = new GameObject("FinaleFlowM14PositiveRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedThroughM13RouteA(values);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;

                bool yiLeiAtPass = true;
                bool luJunAtPass = true;
                var context = new ReturnFinaleFlowContext
                {
                    AtStraitAction = () => true,
                    ValidSupervisionCredentials = () => true,
                    ValidPortGuarantee = () => true,
                    ReadCivilianCounts = () => new M14CivilianCounts(12, 2, 1),
                    M14YiLeiPresentWithAuthority = () => yiLeiAtPass,
                    M14LuJunPresentAtPass = () => luJunAtPass
                };

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var finale = new ReturnFinaleFlowHost(root.transform, context, read, write))
                {
                    Assert.That(finale.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M14FinalPassage));
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var view = finale.ActiveM14Host.ActiveView;
                    Assert.That(view, Is.Not.Null);

                    view.Pager.FinishAll();
                    view.RelieveLuJunButton.onClick.Invoke();
                    StringAssert.Contains("伊蕾把监察副本一页一页摊开", view.Pager.FullText);
                    StringAssert.Contains("钟楼的栏杆边，陆钧站在高处", view.Pager.FullText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("Yi Lei spreads the supervision copy page by page", view.Pager.FullText);
                    StringAssert.Contains("By the bell-tower railing, Lu Jun stands above the square", view.Pager.FullText);

                    view.Pager.FinishAll();
                    view.VerifyCivilianExitButton.onClick.Invoke();

                    // Changing either witness proof before settlement must block persistence.
                    view.Pager.FinishAll();
                    yiLeiAtPass = false;
                    view.SettleAyuanSafeButton.onClick.Invoke();
                    Assert.That(finale.ActiveM14Host.IsCompleted, Is.False);
                    Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? blockedByYiLei), Is.True);
                    Assert.That(blockedByYiLei.HasValue, Is.False);
                    Assert.That(M14FinalPassageFacts.HasAnyPersistedFacts(read), Is.False);
                    Assert.That(finale.ActiveM14Host.ActiveView, Is.SameAs(view));

                    yiLeiAtPass = true;
                    luJunAtPass = false;
                    view.Pager.FinishAll();
                    view.SettleAyuanSafeButton.onClick.Invoke();
                    Assert.That(finale.ActiveM14Host.IsCompleted, Is.False);
                    Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? blockedByLuJun), Is.True);
                    Assert.That(blockedByLuJun.HasValue, Is.False);
                    Assert.That(M14FinalPassageFacts.HasAnyPersistedFacts(read), Is.False);

                    // Once live proofs match the opened witness snapshot again, settlement succeeds.
                    luJunAtPass = true;
                    view.Pager.FinishAll();
                    view.SettleAyuanSafeButton.onClick.Invoke();
                    Assert.That(finale.ActiveM14Host.IsCompleted, Is.True);
                    Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
                    Assert.That(saved.HasValue, Is.True);
                    Assert.That(saved.Value.YiLeiPresentWithAuthority, Is.True);
                    Assert.That(saved.Value.LuJunPresentAtPass, Is.True);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
