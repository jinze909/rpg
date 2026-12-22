using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class ST06TaoJiHomecomingViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        internal static void SeedM07TaoJiRescued(Dictionary<string, int> values)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);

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
                    M06RescuePlan.OfficialHandover,
                    true,
                    M06LetterDeliveryOutcome.NotCarried,
                    true),
                read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(
                new M07ExtractionRecord(
                    M07ExecutedRoute.OfficialHandover,
                    M07PumpShutdownState.KeptRunning,
                    M07RouteCostFlags.HarborSupplyDebt,
                    boardedFirstBatchCount: 300,
                    lowerLevelEvacuatedCount: 0,
                    M07RusFate.Arrested,
                    M07LedgerState.Preserved,
                    M07LiangChoice.StayOnIsland,
                    M07YidaChoice.HandToInspector,
                    taoJiRescued: true),
                read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
        }

        [Test]
        public void CoverUpShowsRemediateOptionAndSettlesRemediatedWithWelcomeDinnerOnce()
        {
            var root = new GameObject("ST06 view coverup");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                int saves = 0;
                view = new ST06TaoJiHomecomingView(root.transform, session, s =>
                {
                    saves++;
                    Assert.That(s.TrySettle(read, write), Is.True);
                });

                view.CoverUpButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.PostResolution));
                Assert.That(view.RemediateCoverUpButton.gameObject.activeSelf, Is.True);
                Assert.That(view.Body.text, Does.Contain("调不了座高"));

                view.RemediateCoverUpButton.onClick.Invoke();
                Assert.That(view.RemediateCoverUpButton.gameObject.activeSelf, Is.False);
                view.HoldWelcomeDinnerButton.onClick.Invoke();
                Assert.That(view.HoldWelcomeDinnerButton.interactable, Is.False);

                view.SettleButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Completed));
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
                Assert.That(saved.Value.ChairResolution, Is.EqualTo(ST06ChairResolution.CoverUp));
                Assert.That(saved.Value.CoverUpRemediated, Is.True);
                Assert.That(saved.Value.WelcomeDinnerHeld, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChineseChairSceneGivesXiaomanHerOwnPageAndWaitsForTheDecision() =>
            AssertXiaomanChairScene(RpgUiLocalization.Chinese, "小满", "座高");

        [Test]
        public void EnglishChairSceneGivesXiaomanHerOwnPageAndWaitsForTheDecision() =>
            AssertXiaomanChairScene(RpgUiLocalization.English, "Xiaoman", "seat height");

        private static void AssertXiaomanChairScene(string language, string speaker, string copy)
        {
            var root = new GameObject("ST06 spoken chair evidence");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            string previousLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(Reader(values), out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session,
                    _ => Assert.Fail("Reading dialogue must not settle the case."));
                // Xiaoman first speaks at the shop door; page on to her line
                // about the chair.
                for (int i = 0; i < view.Pager.PageCount * 2 &&
                        (view.Pager.CurrentSpeaker != speaker || !view.Pager.PageText.text.Contains(copy)); i++)
                    view.Pager.Continue();

                Assert.That(view.Pager.CurrentSpeaker, Is.EqualTo(speaker));
                Assert.That(view.Heading.text, Is.EqualTo(speaker));
                Assert.That(view.Pager.PageText.text, Does.Contain(copy));
                Assert.That(view.Pager.PageText.text, Does.Not.StartWith(speaker));
                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(view.Pager.ChoiceAlpha, Is.Zero);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureStoryCanvas(canvas, "st06-chair-xiaoman-speaks-" + language);

                view.Pager.FinishAll();
                Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f));
                Assert.That(view.CoverUpButton.interactable, Is.True);
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.ResolveChair));
                Assert.That(session.ChairResolution.HasValue, Is.False);
                RpgFrameCapture.CaptureStoryCanvas(canvas, "st06-chair-decision-after-dialogue-" + language);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChinesePlaneInTheCabinetWaitsForTheSupperAndKeepsTheAnswer() =>
            AssertPlaneInTheCabinet(RpgUiLocalization.Chinese, "刨子", "油瓶", "工作凳", "渡亭");

        [Test]
        public void EnglishPlaneInTheCabinetWaitsForTheSupperAndKeepsTheAnswer() =>
            AssertPlaneInTheCabinet(RpgUiLocalization.English, "plane", "oil bottle", "her own bench", "pavilion");

        private static void AssertPlaneInTheCabinet(
            string language, string planeWord, string oilWord, string keptWord, string marketWord)
        {
            var root = new GameObject("ST06 plane in the cabinet");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, s =>
                {
                    Assert.That(s.TrySettle(read, write), Is.True);
                });

                view.Pager.FinishAll();
                view.TaoJiExplainsButton.onClick.Invoke();
                // Before the supper the last slot already offers market day.
                Assert.That(SlotLabel(view.LookInAtNightButton), Does.Contain(marketWord),
                    "The cabinet waits for the night of the supper.");

                view.Pager.FinishAll();
                view.HoldWelcomeDinnerButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(view.LookInAtNightButton.gameObject.activeSelf, Is.True);
                Assert.That(view.LookInAtNightButton.interactable, Is.True);
                Assert.That(SlotLabel(view.LookInAtNightButton), Does.Not.Contain(marketWord),
                    "The night of the supper comes before market day.");

                view.LookInAtNightButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Plane));
                Assert.That(view.Body.text, Does.Contain(planeWord));
                Assert.That(view.Pager.ChoiceAlpha, Is.Zero,
                    "The three answers wait until Xiaoman has said she doesn't dare touch it.");
                view.Pager.FinishAll();
                Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f));
                Assert.That(view.TalkItOverButton.interactable, Is.True);
                Assert.That(view.FamilyMatterButton.interactable, Is.True);
                Assert.That(view.HandOilButton.interactable, Is.True);
                Assert.That(view.LookInAtNightButton.gameObject.activeSelf, Is.False);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureStoryCanvas(canvas, "st06-plane-choice-" + language);

                view.HandOilButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.PostResolution));
                Assert.That(session.PlaneKeeper, Is.EqualTo(ST06PlaneKeeper.BackToTaoJi));
                Assert.That(view.Body.text, Does.Contain(oilWord));
                Assert.That(view.Body.text, Does.Contain(keptWord));
                view.Pager.FinishAll();
                Assert.That(SlotLabel(view.LookInAtNightButton), Does.Contain(marketWord),
                    "The plane is decided once; the next slot is market day.");
                Assert.That(view.SettleButton.interactable, Is.True);

                view.SettleButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Completed));
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
                Assert.That(saved.Value.PlaneKeeper, Is.EqualTo(ST06PlaneKeeper.BackToTaoJi));
                Assert.That(saved.Value.WelcomeDinnerHeld, Is.True);
                Assert.That(saved.Value.ChairResolution, Is.EqualTo(ST06ChairResolution.TaoJiExplainsHerself));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static string SlotLabel(Button button) =>
            button.GetComponentInChildren<Text>(true).text;

        [Test]
        public void ChineseFerryPavilionOnMarketDayKeepsTheChoice() =>
            AssertFerryPavilion(RpgUiLocalization.Chinese, "推货车的商贩", "旧匾", "朝河");

        [Test]
        public void EnglishFerryPavilionOnMarketDayKeepsTheChoice() =>
            AssertFerryPavilion(RpgUiLocalization.English, "Cart vendor", "old sign", "faces the river");

        private static void AssertFerryPavilion(
            string language, string vendor, string signWord, string riverWord)
        {
            var root = new GameObject("ST06 ferry pavilion");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, s =>
                {
                    Assert.That(s.TrySettle(read, write), Is.True);
                });

                // No supper: market day is the next thing the visit offers.
                view.Pager.FinishAll();
                view.RefundRebuildButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(view.MarketDayButton.gameObject.activeSelf, Is.True);
                view.MarketDayButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Pavilion));
                Assert.That(view.Pager.ChoiceAlpha, Is.Zero,
                    "The three plans wait until the trial walk is done.");
                for (int i = 0; i < view.Pager.PageCount * 2 && view.Pager.CurrentSpeaker != vendor; i++)
                    view.Pager.Continue();
                Assert.That(view.Pager.CurrentSpeaker, Is.EqualTo(vendor),
                    "The vendor speaks on his own page.");
                view.Pager.FinishAll();
                Assert.That(view.KeepOldPavilionButton.interactable, Is.True);
                Assert.That(view.RebuildPavilionButton.interactable, Is.True);
                Assert.That(view.TheirOwnCallButton.interactable, Is.True);
                Assert.That(view.MarketDayButton.gameObject.activeSelf, Is.False);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureStoryCanvas(canvas, "st06-pavilion-choice-" + language);

                view.RebuildPavilionButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.PostResolution));
                Assert.That(session.PavilionRepair, Is.EqualTo(ST06PavilionRepair.RebuildMoveSignInside));
                Assert.That(view.Body.text, Does.Contain(signWord));
                Assert.That(view.Body.text, Does.Contain(riverWord));
                view.Pager.FinishAll();
                Assert.That(view.MarketDayButton.GetComponentInChildren<Text>(true).text,
                    Is.EqualTo(RpgUiLocalization.Get("st06.taoji_homecoming.choice.come_back", language)),
                    "The pavilion is decided once; the same slot now offers going back some days later.");

                view.SettleButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Completed));
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
                Assert.That(saved.Value.PavilionRepair, Is.EqualTo(ST06PavilionRepair.RebuildMoveSignInside));
                Assert.That(saved.Value.PlaneKeeper, Is.EqualTo(ST06PlaneKeeper.NotDecided));
                Assert.That(saved.Value.WelcomeDinnerHeld, Is.False);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChineseLivelihoodTravelSendsTheLetterAndTheMarketTicket() =>
            AssertLivelihood(RpgUiLocalization.Chinese, "陶霁", "流动修补匠");

        [Test]
        public void EnglishLivelihoodTravelSendsTheLetterAndTheMarketTicket() =>
            AssertLivelihood(RpgUiLocalization.English, "Tao Ji", "traveling mender");

        // 六·回访: some days after market day you go back; Tao Ji hears what
        // you think and settles her own work and lodging. Only the traveling
        // mender goes far and writes home.
        private static void AssertLivelihood(string language, string speaker, string outcomeWord)
        {
            var root = new GameObject("ST06 livelihood");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, s =>
                {
                    Assert.That(s.TrySettle(read, write), Is.True);
                });

                view.Pager.FinishAll();
                view.RefundRebuildButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(view.ComeBackLaterButton.GetComponentInChildren<Text>(true).text,
                    Is.EqualTo(RpgUiLocalization.Get("st06.taoji_homecoming.choice.market_day", language)),
                    "Market day comes before going back some days later.");
                view.MarketDayButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.KeepOldPavilionButton.onClick.Invoke();
                view.Pager.FinishAll();

                Assert.That(view.ComeBackLaterButton.gameObject.activeSelf, Is.True);
                view.ComeBackLaterButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Livelihood));
                Assert.That(view.Pager.ChoiceAlpha, Is.Zero,
                    "The three answers wait until she has asked.");
                for (int i = 0; i < view.Pager.PageCount * 2 && view.Pager.CurrentSpeaker != speaker; i++)
                    view.Pager.Continue();
                Assert.That(view.Pager.CurrentSpeaker, Is.EqualTo(speaker), "Tao Ji asks on her own page.");
                view.Pager.FinishAll();
                Assert.That(view.PartnerWithXiaomanButton.interactable, Is.True);
                Assert.That(view.RepairStallButton.interactable, Is.True);
                Assert.That(view.TravelingMenderButton.interactable, Is.True);
                Assert.That(view.ComeBackLaterButton.gameObject.activeSelf, Is.False);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureStoryCanvas(canvas, "st06-livelihood-choice-" + language);

                view.TravelingMenderButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.PostResolution));
                Assert.That(view.Body.text, Does.Contain(outcomeWord));
                view.Pager.FinishAll();
                Assert.That(view.ComeBackLaterButton.gameObject.activeSelf, Is.False,
                    "She settles her work once.");

                view.SettleButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Completed));
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Livelihood, Is.EqualTo(ST06Livelihood.TravelingMender));
                Assert.That(saved.Value.TaoJiTraveledFar, Is.True);
                Assert.That(saved.Value.LetterStatus, Is.EqualTo(ST06LetterStatus.Delivered));
                Assert.That(saved.Value.MarketTicketEnclosed, Is.True,
                    "You were there on market day, so she sends a ticket back for it.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartnerWithXiaomanStaysInQiaoxiAndSendsNoLetter() =>
            AssertStaysInQiaoxi(0, ST06Livelihood.PartnerWithXiaoman);

        [Test]
        public void RepairStallStaysInQiaoxiAndSendsNoLetter() =>
            AssertStaysInQiaoxi(1, ST06Livelihood.RepairStallAcrossTheStreet);

        private static void AssertStaysInQiaoxi(int choice, ST06Livelihood expected)
        {
            var root = new GameObject("ST06 livelihood stays home");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ST06TaoJiHomecomingView view = null;
            try
            {
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, s =>
                {
                    Assert.That(s.TrySettle(read, write), Is.True);
                });
                view.Pager.FinishAll();
                view.TeachJointButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.MarketDayButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.TheirOwnCallButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.ComeBackLaterButton.onClick.Invoke();
                view.Pager.FinishAll();
                (choice == 0 ? view.PartnerWithXiaomanButton : view.RepairStallButton).onClick.Invoke();
                view.Pager.FinishAll();
                view.SettleButton.onClick.Invoke();

                Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
                Assert.That(saved.Value.Livelihood, Is.EqualTo(expected));
                Assert.That(saved.Value.TaoJiTraveledFar, Is.False);
                Assert.That(saved.Value.LetterStatus, Is.EqualTo(ST06LetterStatus.NotSent));
                Assert.That(saved.Value.MarketTicketEnclosed, Is.False);
                Assert.That(read(ST06TaoJiHomecomingFacts.LivelihoodKey), Is.EqualTo((int)expected));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LeavingWithoutLookingInLeavesThePlaneUndecided()
        {
            var root = new GameObject("ST06 plane left in the cabinet");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ST06TaoJiHomecomingView view = null;
            try
            {
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, s =>
                {
                    Assert.That(s.TrySettle(read, write), Is.True);
                });
                view.RefundRebuildButton.onClick.Invoke();
                view.HoldWelcomeDinnerButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Completed));
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
                Assert.That(saved.Value.PlaneKeeper, Is.EqualTo(ST06PlaneKeeper.NotDecided));
                Assert.That(read(ST06TaoJiHomecomingFacts.PlaneKeeperKey), Is.Zero);
                Assert.That(saved.Value.PavilionRepair, Is.EqualTo(ST06PavilionRepair.NotDecided));
                Assert.That(read(ST06TaoJiHomecomingFacts.PavilionRepairKey), Is.Zero);
                Assert.That(saved.Value.Livelihood, Is.EqualTo(ST06Livelihood.NotDecided));
                Assert.That(saved.Value.LetterStatus, Is.EqualTo(ST06LetterStatus.NotSent));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NonCoverUpResolutionHidesRemediateButtonAndSettlesCleanly()
        {
            var root = new GameObject("ST06 view teach");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ST06TaoJiHomecomingView view = null;
            try
            {
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, s =>
                {
                    Assert.That(s.TrySettle(read, write), Is.True);
                });

                view.TeachJointButton.onClick.Invoke();
                Assert.That(view.RemediateCoverUpButton.gameObject.activeSelf, Is.False);
                view.SettleButton.onClick.Invoke();
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
                Assert.That(saved.Value.ChairResolution, Is.EqualTo(ST06ChairResolution.TeachJointTogether));
                Assert.That(saved.Value.HasUnremediatedCoverUpTrustLoss, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedSettleSaveRetainsSettleButtonForCleanRetry()
        {
            var root = new GameObject("ST06 view retry");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ST06TaoJiHomecomingView view = null;
            try
            {
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                int attempts = 0;
                view = new ST06TaoJiHomecomingView(root.transform, session, s =>
                {
                    attempts++;
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted ST06 write");
                    Assert.That(s.TrySettle(read, write), Is.True);
                });

                view.RefundRebuildButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() => view.SettleButton.onClick.Invoke());
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.PostResolution));
                Assert.That(view.SettleButton.interactable, Is.True);

                view.SettleButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.Completed));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleSwitchAspectScalingAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("ST06 view locale");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            string previousLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, _ => { });
                Assert.That(view.Heading.text, Does.Contain("BROKEN CHAIR JOINT"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Heading.text, Does.Contain("修错的椅子"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                var btn = view.RefundRebuildButton;
                view.Dispose();
                btn.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.ResolveChair));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedHomecomingChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("ST06 view choice persistence");
            var values = new Dictionary<string, int>();
            SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            string previousLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, _ => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.RefundRebuildButton);
                AssertControlVisible(view.TeachJointButton);
                AssertControlVisible(view.TaoJiExplainsButton);
                AssertControlVisible(view.CoverUpButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.RefundRebuildButton);
                AssertControlVisible(view.TeachJointButton);
                AssertControlVisible(view.TaoJiExplainsButton);
                AssertControlVisible(view.CoverUpButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.RefundRebuildButton);
                AssertControlVisible(view.TeachJointButton);
                AssertControlVisible(view.TaoJiExplainsButton);
                AssertControlVisible(view.CoverUpButton);

                // Choosing CoverUp changes the passage key and resets paging to page 1.
                view.CoverUpButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.PostResolution));
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.RemediateCoverUpButton);
                AssertControlVisible(view.HoldWelcomeDinnerButton);
                AssertControlVisible(view.SettleButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.RemediateCoverUpButton);
                AssertControlVisible(view.HoldWelcomeDinnerButton);
                AssertControlVisible(view.SettleButton);

                // Remediating changes the passage key and resets paging to page 1.
                view.RemediateCoverUpButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.HoldWelcomeDinnerButton);
                AssertControlVisible(view.SettleButton);

                // Holding welcome dinner changes the passage key and resets paging to page 1.
                view.HoldWelcomeDinnerButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.SettleButton);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertControlVisible(Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
