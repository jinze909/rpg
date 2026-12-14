using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Title Continue after M07: ReturnStoryResume names the resume point
    /// from saved facts only; a resumed voyage home starts on its first page
    /// with the saved roll call and writes the same marker as a live night;
    /// M08 waits for that marker; the resumed scene host never rebuilds the
    /// mine camp and always shows something or returns to the title.
    /// </summary>
    public sealed class ReturnStoryResumeTests
    {
        private static readonly Type PauseType = typeof(RpgDialogueLog).Assembly.GetType(
            "Rpg.Runtime.RpgStoryPauseView", throwOnError: true);
        private static readonly FieldInfo OpenedFrameField = PauseType.GetField(
            "openedFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ConfirmFrameField = PauseType.GetField(
            "confirmFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo HostPauseField = typeof(M06MineCampSceneHost).GetField(
            "pause", BindingFlags.Instance | BindingFlags.NonPublic);

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        // A verified M04 departure, M05 landing (A Yuan sailed it), the Seran
        // letter packet, the M06 letters and a settled M06 rescue plan.
        private static Dictionary<string, int> SeedVerifiedM06(M06RescuePlan plan)
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(Reader(values), (k, v) => values[k] = v, plan);
            return values;
        }

        internal static void SeedVerifiedM06(
            Func<string, int> read, Action<string, int> write, M06RescuePlan plan)
        {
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
            Assert.That(M05LettersFacts.TryRecord(
                M05LetterDecision.TakePacket, read, write), Is.True);
            foreach (M06FamilyLetterRecipient recipient in new[]
                     {
                         M06FamilyLetterRecipient.TaoJi,
                         M06FamilyLetterRecipient.LedgerMiner,
                         M06FamilyLetterRecipient.PendingMiner
                     })
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(recipient, read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    plan, true, M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
        }

        internal static M07ExtractionRecord RecordFor(M06RescuePlan plan, M07LiangChoice liang,
            bool taoJiRescued, int boarded)
        {
            bool shutdown = plan == M06RescuePlan.MinerShutdown;
            return new M07ExtractionRecord(
                (M07ExecutedRoute)(int)plan,
                shutdown ? M07PumpShutdownState.SafelyStoppedThreeHours : M07PumpShutdownState.KeptRunning,
                M07ExtractionFacts.RequiredCostForPlan(plan),
                boarded,
                shutdown ? M07ExtractionFacts.LowerLevelMinerCount : 0,
                M07RusFate.LostContract, M07LedgerState.Preserved,
                liang, M07YidaChoice.HandToInspector, taoJiRescued);
        }

        // A save that committed the dock roll call (voyage marker still 0).
        internal static Dictionary<string, int> SeedRollCall(
            M06RescuePlan plan = M06RescuePlan.OfficialHandover,
            M07LiangChoice liang = M07LiangChoice.StayOnIsland,
            bool taoJiRescued = false, int boarded = 120)
        {
            Dictionary<string, int> values = SeedVerifiedM06(plan);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M07ExtractionFacts.TryRecord(
                RecordFor(plan, liang, taoJiRescued, boarded), read, write), Is.True);
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
            return values;
        }

        internal static void PayWorkshopDeposit(Func<string, int> read, Action<string, int> write)
        {
            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
        }

        private static bool HasNamedChild(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Any(t => t.name == name);

        private static void SailToRoster(M07ExtractionNightView view)
        {
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            while (view.Session.VoyagePage != M07ReturnVoyagePage.Roster)
                view.AdvanceButton.onClick.Invoke();
        }

        private static void BackdatePauseFrames(M06MineCampSceneHost sceneHost)
        {
            object pause = HostPauseField.GetValue(sceneHost);
            Assert.That(pause, Is.Not.Null);
            OpenedFrameField.SetValue(pause, Time.frameCount - 2);
            ConfirmFrameField.SetValue(pause, Time.frameCount - 2);
        }

        private static Button PauseButton(GameObject root, string name) =>
            root.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "Story pause canvas")
                .GetComponentsInChildren<Button>(true)
                .Single(b => b.name == name);

        // ---------------------------------------------------- resume point

        [Test]
        public void EvaluateOffersNothingWithoutAReadableExtraction()
        {
            Assert.That(ReturnStoryResume.Evaluate(null), Is.EqualTo(ReturnStoryResumePoint.None));
            Assert.That(ReturnStoryResume.Evaluate(Reader(new Dictionary<string, int>())),
                Is.EqualTo(ReturnStoryResumePoint.None));

            Dictionary<string, int> m06Only = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
            Assert.That(ReturnStoryResume.Evaluate(Reader(m06Only)),
                Is.EqualTo(ReturnStoryResumePoint.M07ExtractionNight));

            // Missing M05 landing or orphaned M08+ facts must still refuse resume.
            var m06WithoutLanding = new Dictionary<string, int>(m06Only);
            m06WithoutLanding[M05LandingFacts.ConfirmedKey] = 0;
            Assert.That(ReturnStoryResume.Evaluate(Reader(m06WithoutLanding)), Is.EqualTo(ReturnStoryResumePoint.None));

            var m06WithOrphanM08 = new Dictionary<string, int>(m06Only);
            m06WithOrphanM08[M08DockTruthFacts.ShenRelationResponseKey] = 2;
            Assert.That(ReturnStoryResume.Evaluate(Reader(m06WithOrphanM08)), Is.EqualTo(ReturnStoryResumePoint.None));

            // Leftover fields (and even a voyage marker) without a confirmed record.
            m06Only[M07ExtractionFacts.ExecutedRouteKey] = 1;
            m06Only[M07ExtractionFacts.RusFateKey] = 1;
            Assert.That(ReturnStoryResume.Evaluate(Reader(m06Only)), Is.EqualTo(ReturnStoryResumePoint.None));
            m06Only[M07ExtractionFacts.ReturnVoyageKey] = 1;
            Assert.That(ReturnStoryResume.Evaluate(Reader(m06Only)), Is.EqualTo(ReturnStoryResumePoint.None));

            // A torn record: confirmed, but a field no longer reads back.
            Dictionary<string, int> torn = SeedRollCall();
            Assert.That(ReturnStoryResume.Evaluate(Reader(torn)), Is.EqualTo(ReturnStoryResumePoint.ReturnVoyage));
            torn[M07ExtractionFacts.ExecutedRouteKey] = 0;
            Assert.That(ReturnStoryResume.Evaluate(Reader(torn)), Is.EqualTo(ReturnStoryResumePoint.None));

            // The M06 plan the record depends on is no longer readable.
            Dictionary<string, int> noPlan = SeedRollCall();
            noPlan[M06RescuePlanFacts.ConfirmedKey] = 0;
            Assert.That(ReturnStoryResume.Evaluate(Reader(noPlan)), Is.EqualTo(ReturnStoryResumePoint.None));
        }

        [Test]
        public void EvaluateFollowsTheVoyageMarkerAndRejectsTornMarkers()
        {
            var cases = new[]
            {
                (TaoJi: false, Key: 0, Expected: ReturnStoryResumePoint.ReturnVoyage),
                (TaoJi: true, Key: 0, Expected: ReturnStoryResumePoint.ReturnVoyage),
                (TaoJi: false, Key: 1, Expected: ReturnStoryResumePoint.CampaignEntry),
                (TaoJi: true, Key: 2, Expected: ReturnStoryResumePoint.CampaignEntry),
                // Tao Ji at the rudder although the roll call did not rescue her.
                (TaoJi: false, Key: 2, Expected: ReturnStoryResumePoint.None),
                // Played without her although she was rescued.
                (TaoJi: true, Key: 1, Expected: ReturnStoryResumePoint.None),
                (TaoJi: false, Key: 3, Expected: ReturnStoryResumePoint.None),
                (TaoJi: false, Key: -1, Expected: ReturnStoryResumePoint.None),
            };
            foreach (var c in cases)
            {
                Dictionary<string, int> values = SeedRollCall(taoJiRescued: c.TaoJi);
                values[M07ExtractionFacts.ReturnVoyageKey] = c.Key;
                Assert.That(ReturnStoryResume.Evaluate(Reader(values)), Is.EqualTo(c.Expected),
                    $"Tao Ji rescued {c.TaoJi}, voyage marker {c.Key}");
            }
        }

        [Test]
        public void AnUnplayedVoyageWithoutAReadableLandingIsNotOffered()
        {
            // The voyage could never close its roster without the landing it
            // belongs to, so Continue must not offer it.
            Dictionary<string, int> noLanding = SeedRollCall();
            noLanding[M05LandingFacts.ConfirmedKey] = 0;
            Assert.That(M07ExtractionNightSession.TryCreateReturnVoyageFromSavedFacts(
                Reader(noLanding), out M07ExtractionNightSession refused), Is.False);
            Assert.That(refused, Is.Null);
            Assert.That(ReturnStoryResume.Evaluate(Reader(noLanding)), Is.EqualTo(ReturnStoryResumePoint.None));

            Dictionary<string, int> badArrival = SeedRollCall();
            badArrival[M05LandingFacts.ArrivalSequenceKey] = -1;
            Assert.That(ReturnStoryResume.Evaluate(Reader(badArrival)), Is.EqualTo(ReturnStoryResumePoint.None));
        }

        [Test]
        public void AnOldSavePastM08WithoutTheVoyageMarkerReadsTheVoyageOnceThenContinues()
        {
            Dictionary<string, int> values = SeedRollCall(taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            // Written before the voyage existed: M08 deposit and dawn notice.
            PayWorkshopDeposit(read, write);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);

            var root = new GameObject("Old save voyage replay");
            try
            {
                Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.ReturnVoyage));
                using (var flow = new ReturnMidgameFlowHost(
                    root.transform, new ReturnMidgameFlowContext(), read, write))
                {
                    Assert.That(flow.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.None),
                        "M08 and later wait for the voyage home even when M08 was already paid.");

                    Assert.That(M07ExtractionNightSession.TryCreateReturnVoyageFromSavedFacts(
                        read, out M07ExtractionNightSession session), Is.True);
                    for (int i = 0; i < 3; i++)
                        session.AdvanceReturnVoyagePage();
                    Assert.That(session.TryCompleteReturnVoyage(read, write), Is.True);
                    Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                        Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder));

                    Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
                    Assert.That(flow.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.M09BerthTable));
                    Assert.That(M07ExtractionNightSession.TryCreateReturnVoyageFromSavedFacts(read, out _), Is.False,
                        "The voyage home is read once.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------- resumed voyage

        [Test]
        public void ResumedVoyageStartsAtCastOffWithTheSavedRollCall()
        {
            Dictionary<string, int> values = SeedRollCall(
                M06RescuePlan.MinerShutdown, M07LiangChoice.ForcedToBoard, taoJiRescued: false, boarded: 240);
            Func<string, int> read = Reader(values);
            var before = new Dictionary<string, int>(values);

            Assert.That(M07ExtractionNightSession.TryCreateReturnVoyageFromSavedFacts(null, out _), Is.False);
            Assert.That(M07ExtractionNightSession.TryCreateReturnVoyageFromSavedFacts(
                read, out M07ExtractionNightSession session), Is.True);
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            Assert.That(session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.CastOff));
            Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
            Assert.That(session.CompletedRecord, Is.EqualTo(saved));
            Assert.That(session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.MinerShutdown));
            Assert.That(session.PumpState, Is.EqualTo(M07PumpShutdownState.SafelyStoppedThreeHours));
            Assert.That(session.BoardedFirstBatchCount, Is.EqualTo(240));
            Assert.That(session.LowerLevelEvacuatedCount, Is.EqualTo(M07ExtractionFacts.LowerLevelMinerCount));
            Assert.That(session.RusFate, Is.EqualTo(M07RusFate.LostContract));
            Assert.That(session.LedgerState, Is.EqualTo(M07LedgerState.Preserved));
            Assert.That(session.OldZhangFarewellSpoken, Is.True);
            Assert.That(session.AYuanAboard, Is.True, "A Yuan sailed the saved landing.");
            Assert.That(session.TaoJiAboard, Is.False);
            Assert.That(session.ReturnVoyageOutcome, Is.Null);
            Assert.That(values, Is.EquivalentTo(before), "Creating the session writes nothing.");
        }

        [Test]
        public void ResumedRosterReadsTheSavedBoardingUpperLevelAndUncleLiang()
        {
            Dictionary<string, int> values = SeedRollCall(
                M06RescuePlan.MinerShutdown, M07LiangChoice.ForcedToBoard, taoJiRescued: false, boarded: 240);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var root = new GameObject("Resumed voyage roster");
            string language = RpgUiLocalization.Language;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(root.transform, () => true, () => false, read, write);
                Assert.That(host.TryOpen(), Is.False, "The live night refuses a committed roll call.");
                Assert.That(host.TryOpenReturnVoyage(), Is.True);
                Assert.That(host.TryOpenReturnVoyage(), Is.False, "One view at a time.");
                M07ExtractionNightView view = host.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.CastOff));
                Assert.That(view.VoyageSea, Is.Not.Null, "The voyage is shown on the sea card from its first page.");

                Assert.That(view.Session.DockCapacity.IsKnown, Is.True);
                Assert.That(view.Session.DockCapacity.BerthShortfall, Is.Zero);
                Assert.That(view.Session.HasVerifiedNextBoatWaiters, Is.False,
                    "The saved total of boarded miners is not a verified shortfall.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Body.text, Does.Not.Contain("下一班我来接"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Body.text, Does.Not.Contain("I'll come back for you on the next run."));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                SailToRoster(view);
                string zh = view.Body.text;
                Assert.That(zh, Does.Contain("这一班 240 人离岛，记作在途。"));
                Assert.That(zh, Does.Contain("撤到上层的五百人另记一页。"));
                Assert.That(zh, Does.Contain("本人不愿，被强带"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                string en = view.Body.text;
                Assert.That(en, Does.Contain("This run takes 240 people off the island, all marked in transit."));
                Assert.That(en, Does.Contain("The five hundred moved up to the upper level"));
                Assert.That(en, Does.Contain("Unwilling, taken aboard by force"));
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero, "Reading pages writes nothing.");

                view.AdvanceButton.onClick.Invoke();
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                    Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi));
                Assert.That(host.IsReturnVoyageCompleted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(host.TryOpenReturnVoyage(), Is.False, "A recorded voyage is not offered again.");
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ResumedVoyageMarkerIsWrittenOnceAcrossACommitThenThrowRetry()
        {
            Dictionary<string, int> values = SeedRollCall(taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            int markerWrites = 0;
            Action<string, int> lostAck = (k, v) =>
            {
                values[k] = v;
                if (k != M07ExtractionFacts.ReturnVoyageKey)
                    return;
                markerWrites++;
                throw new InvalidOperationException("Commit succeeded; acknowledgement lost.");
            };
            Action<string, int> counted = (k, v) =>
            {
                if (k == M07ExtractionFacts.ReturnVoyageKey)
                    markerWrites++;
                write(k, v);
            };

            Assert.That(M07ExtractionNightSession.TryCreateReturnVoyageFromSavedFacts(
                read, out M07ExtractionNightSession session), Is.True);
            for (int i = 0; i < 3; i++)
                session.AdvanceReturnVoyagePage();
            Assert.Throws<InvalidOperationException>(() => session.TryCompleteReturnVoyage(read, lostAck));
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            Assert.That(session.TryCompleteReturnVoyage(read, counted), Is.True);
            Assert.That(markerWrites, Is.EqualTo(1));
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder));
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
        }

        [Test]
        public void ResumedVoyageRefusesARecordedVoyageAnotherArrivalOrAnUnreadyScene()
        {
            Dictionary<string, int> values = SeedRollCall();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var root = new GameObject("Resumed voyage refusals");
            M07ExtractionNightHost unready = null;
            M07ExtractionNightHost host = null;
            try
            {
                unready = new M07ExtractionNightHost(root.transform, () => false, () => false, read, write);
                Assert.That(unready.TryOpenReturnVoyage(), Is.False);
                Assert.That(root.transform.childCount, Is.Zero);

                values[M07ExtractionFacts.ReturnVoyageKey] = (int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi;
                Assert.That(M07ExtractionNightSession.TryCreateReturnVoyageFromSavedFacts(read, out _), Is.False);
                host = new M07ExtractionNightHost(root.transform, () => true, () => false, read, write);
                Assert.That(host.TryOpenReturnVoyage(), Is.False);
                values.Remove(M07ExtractionFacts.ReturnVoyageKey);

                // Another arrival replaces the saved landing while the roster
                // is open: closing it must not mark the new voyage.
                Assert.That(host.TryOpenReturnVoyage(), Is.True);
                M07ExtractionNightView view = host.ActiveView;
                SailToRoster(view);
                values[M05LandingFacts.ArrivalSequenceKey] = read(M05LandingFacts.ArrivalSequenceKey) + 1;
                view.AdvanceButton.onClick.Invoke();
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
                Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                Assert.That(host.IsReturnVoyageCompleted, Is.False);
            }
            finally
            {
                unready?.Dispose();
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------- M08 gate

        [Test]
        public void MidgameFlowAndCampaignEntryWaitForTheVoyageHome()
        {
            Dictionary<string, int> values = SeedRollCall();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var root = new GameObject("Voyage gate");
            try
            {
                using (var entry = new ReturnCampaignEntryHost(root.transform, read, write))
                {
                    Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.None));
                    Assert.That(entry.TryOpenNextMainStoryStage(), Is.False);
                    Assert.That(entry.HasAnyActivePanel, Is.False);

                    values[M07ExtractionFacts.ReturnVoyageKey] = (int)M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder;
                    Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.None),
                        "An unreadable voyage marker never opens M08.");

                    values[M07ExtractionFacts.ReturnVoyageKey] = 0;
                    Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
                    Assert.That(entry.MidgameHub.EvaluateNextRequiredStage(),
                        Is.EqualTo(ReturnMidgameStage.M08WorkshopOrder));
                    Assert.That(entry.TryOpenNextMainStoryStage(), Is.True);
                    Assert.That(entry.MidgameHub.CurrentStage, Is.EqualTo(ReturnMidgameStage.M08WorkshopOrder));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ---------------------------------------------- resumed scene host

        [Test]
        public void ResumedVoyageOpensWithoutTheCampAndHandsOffToTheCampaignEntry()
        {
            Dictionary<string, int> values = SeedRollCall(taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var root = new GameObject("Resumed voyage scene host");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            try
            {
                int exits = 0;
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.ReturnVoyage, read, write, () => exits++, out host), Is.True);
                Assert.That(host.Exploration, Is.Null);
                Assert.That(host.CameraRig, Is.Null);
                Assert.That(HasNamedChild(root, "M06 mine camp camera bounds"), Is.False);
                Assert.That(HasNamedChild(root, "M06 mine camp HUD canvas"), Is.False);
                Assert.That(HasNamedChild(root, "M06 Red Salt Mine Camp chunks"), Is.False);
                Assert.That(root.GetComponentsInChildren<RpgCameraRig>(true), Is.Empty);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.False);

                M07ExtractionNightView view = host.ActiveExtractionNight.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.CastOff));
                host.Tick(0.016f);
                Assert.That(host.IsDisposed, Is.False);
                Assert.That(host.IsCampHiddenForVoyage, Is.False, "There is no camp to hide.");

                // Evidence: the resumed voyage on its first page.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Canvas voyageCanvas = view.Panel.GetComponentInParent<Canvas>();
                view.LayoutForViewportAspect(960f / 540f);
                Canvas.ForceUpdateCanvases();
                RpgFrameCapture.CaptureOverlayCanvasAt(voyageCanvas, "m07-resumed-voyage-castoff-zh", 960, 540);

                SailToRoster(view);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                    Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder));
                host.Tick(0.016f);
                Assert.That(host.ActiveExtractionNight, Is.Null);
                Assert.That(host.ActiveCampaignEntry, Is.Not.Null);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.MidgameFlow));
                Assert.That(host.ActiveCampaignEntry.MidgameHub.CurrentStage,
                    Is.EqualTo(ReturnMidgameStage.M08WorkshopOrder));
                Assert.That(exits, Is.Zero);

                M08FirstWinchOrderView workshop =
                    host.ActiveCampaignEntry.MidgameHub.ActiveWorkshopHost.ActiveView;
                Assert.That(workshop, Is.Not.Null);
                Canvas workshopCanvas = root.GetComponentsInChildren<Canvas>(true)
                    .Single(c => c.name == "M08 first winch order canvas");
                workshop.LayoutForViewportAspect(960f / 540f);
                Canvas.ForceUpdateCanvases();
                RpgFrameCapture.CaptureOverlayCanvasAt(workshopCanvas, "m08-resumed-campaign-entry-zh", 960, 540);

                // Pause -> return to the title (confirmed): exits once.
                Assert.That(host.OpenPause(), Is.True);
                BackdatePauseFrames(host);
                Button quit = PauseButton(root, "Story pause return");
                quit.onClick.Invoke();
                Assert.That(exits, Is.Zero, "The first press asks to confirm.");
                BackdatePauseFrames(host);
                quit.onClick.Invoke();
                Assert.That(exits, Is.EqualTo(1));
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(RpgInputAdapter.IsEntryContextActive, Is.True, "Leaving restores the entry context.");
                Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LeavingAResumedVoyageEarlyKeepsItOfferedForTheNextContinue()
        {
            Dictionary<string, int> values = SeedRollCall();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var root = new GameObject("Resumed voyage quit");
            M06MineCampSceneHost host = null;
            try
            {
                int exits = 0;
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.ReturnVoyage, read, write, () => exits++, out host), Is.True);
                M07ExtractionNightView view = host.ActiveExtractionNight.ActiveView;
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.RudderTenon));
                var saved = new Dictionary<string, int>(values);

                Assert.That(host.OpenPause(), Is.True);
                BackdatePauseFrames(host);
                Button quit = PauseButton(root, "Story pause return");
                quit.onClick.Invoke();
                BackdatePauseFrames(host);
                quit.onClick.Invoke();

                Assert.That(exits, Is.EqualTo(1));
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(values, Is.EquivalentTo(saved), "Leaving mid-voyage writes nothing.");
                Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.ReturnVoyage));
                host.Tick(0.016f);
                Assert.That(exits, Is.EqualTo(1));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ResumedCampaignEntryWalksTheQuayUntilTheTableThenFallsBackToTheLedgerAndRefusesStalePoints()
        {
            Dictionary<string, int> values = SeedRollCall();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
            PayWorkshopDeposit(read, write);
            // Past the M08 night town: the dawn notice has been read.
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            var root = new GameObject("Resumed campaign entry");
            M06MineCampSceneHost host = null;
            try
            {
                int exits = 0;
                Assert.Throws<ArgumentNullException>(() => M06MineCampSceneHost.TryCreateResume(
                    root.transform, ReturnStoryResumePoint.CampaignEntry, read, write, null, out _));
                foreach (ReturnStoryResumePoint stale in new[]
                         {
                             ReturnStoryResumePoint.None, ReturnStoryResumePoint.ReturnVoyage
                         })
                {
                    Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform, stale,
                        read, write, () => exits++, out M06MineCampSceneHost refused), Is.False, stale.ToString());
                    Assert.That(refused, Is.Null);
                    Assert.That(root.transform.childCount, Is.Zero);
                }
                Assert.That(exits, Is.Zero, "A refused resume never reports an exit.");

                // The next chapter (the M09 berth table) is reached on the
                // day quay at Qi Que's door (M09BerthTableInputsTests), so
                // the resume lands in the town, not on a blank screen. Once
                // the table is settled Act 3 starts on foot at the Linchao
                // ferry (M10JingwanArrivalTests).
                // (Before the notice the resume lands in the M08 night town:
                // M08LinchaoNightTownTests.)
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => exits++, out host), Is.True);
                Assert.That(host.Exploration, Is.Null);
                Assert.That(host.CameraRig, Is.Null);
                Assert.That(host.ActiveNightTown, Is.Not.Null);
                Assert.That(host.ActiveNightTown.IsAfterNotice, Is.True);
                host.Dispose();
                Assert.That(exits, Is.Zero, "Disposing is not an exit.");

                Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                    M09BerthTableFacts.DefaultBaseBerths, M09WaitingList.AuthoredBaseRows,
                    M09BerthExchangeFlags.None, false, false), read, write), Is.True);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => exits++, out host), Is.True);
                Assert.That(host.ActiveNightTown, Is.Null);
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                Assert.That(trip, Is.Not.Null, "The resume lands on the Linchao quay, the ferry notice ahead.");
                Assert.That(trip.IsWalkingTown, Is.True);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                host.Tick(0.016f);
                Assert.That(exits, Is.Zero);
                host.Dispose();
                Assert.That(exits, Is.Zero, "Disposing is not an exit.");
                Assert.That(trip.IsDisposed, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ResumedExtractionNightOpensWithoutCampAndKeepsOfferWhenLeftEarly()
        {
            Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var root = new GameObject("Resumed extraction night");
            M06MineCampSceneHost host = null;
            try
            {
                int exits = 0;
                Assert.That(ReturnStoryResume.Evaluate(read),
                    Is.EqualTo(ReturnStoryResumePoint.M07ExtractionNight));
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.M07ExtractionNight, read, write, () => exits++, out host), Is.True);
                Assert.That(host.Exploration, Is.Null);
                Assert.That(host.CameraRig, Is.Null);
                M07ExtractionNightView view = host.ActiveExtractionNight.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                var saved = new Dictionary<string, int>(values);

                Assert.That(host.OpenPause(), Is.True);
                BackdatePauseFrames(host);
                Button quit = PauseButton(root, "Story pause return");
                quit.onClick.Invoke();
                BackdatePauseFrames(host);
                quit.onClick.Invoke();

                Assert.That(exits, Is.EqualTo(1));
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(values, Is.EquivalentTo(saved), "Leaving M07 before roll call writes nothing.");
                Assert.That(ReturnStoryResume.Evaluate(read),
                    Is.EqualTo(ReturnStoryResumePoint.M07ExtractionNight));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Dictionary<string, int> SeedVerifiedM05ForMineCamp(
            M05LetterDecision? decision = M05LetterDecision.TakePacket)
        {
            var values = new Dictionary<string, int>();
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
            if (decision.HasValue)
                Assert.That(M05LettersFacts.TryRecord(decision.Value, read, write), Is.True);
            return values;
        }

        [Test]
        public void EvaluateOffersM06MineCampAfterVerifiedLandingAndLettersOnly()
        {
            Dictionary<string, int> tookPacket = SeedVerifiedM05ForMineCamp(M05LetterDecision.TakePacket);
            Assert.That(ReturnStoryResume.Evaluate(Reader(tookPacket)),
                Is.EqualTo(ReturnStoryResumePoint.M06MineCamp));

            Dictionary<string, int> leftForNextBoat = SeedVerifiedM05ForMineCamp(M05LetterDecision.LeaveForNextBoat);
            Assert.That(ReturnStoryResume.Evaluate(Reader(leftForNextBoat)),
                Is.EqualTo(ReturnStoryResumePoint.M06MineCamp));

            Dictionary<string, int> noLetters = SeedVerifiedM05ForMineCamp(decision: null);
            Assert.That(ReturnStoryResume.Evaluate(Reader(noLetters)),
                Is.EqualTo(ReturnStoryResumePoint.M05RedSaltHarbor));

            var tornPlan = new Dictionary<string, int>(tookPacket);
            tornPlan[M06RescuePlanFacts.PlanKey] = (int)M06RescuePlan.OfficialHandover;
            Assert.That(ReturnStoryResume.Evaluate(Reader(tornPlan)),
                Is.EqualTo(ReturnStoryResumePoint.None));

            var orphanM08 = new Dictionary<string, int>(tookPacket);
            orphanM08[M08DockTruthFacts.ShenRelationResponseKey] = 2;
            Assert.That(ReturnStoryResume.Evaluate(Reader(orphanM08)),
                Is.EqualTo(ReturnStoryResumePoint.None));
        }

        [Test]
        public void ResumedMineCampOpensExplorationAndKeepsOfferWhenLeftEarly()
        {
            Dictionary<string, int> values = SeedVerifiedM05ForMineCamp(M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var root = new GameObject("Resumed mine camp");
            var camObj = new GameObject("Resumed mine camp camera", typeof(Camera));
            Camera camera = camObj.GetComponent<Camera>();
            camera.orthographic = true;
            M06MineCampSceneHost host = null;
            try
            {
                int exits = 0;
                Assert.That(ReturnStoryResume.Evaluate(read),
                    Is.EqualTo(ReturnStoryResumePoint.M06MineCamp));
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.M06MineCamp, read, write, () => exits++, out host, camera), Is.True);
                Assert.That(host.Exploration, Is.Not.Null);
                Assert.That(host.CameraRig, Is.Not.Null);
                Assert.That(host.ActiveExtractionNight, Is.Null);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                var saved = new Dictionary<string, int>(values);

                Assert.That(host.OpenPause(), Is.True);
                BackdatePauseFrames(host);
                Button quit = PauseButton(root, "Story pause return");
                quit.onClick.Invoke();
                BackdatePauseFrames(host);
                quit.onClick.Invoke();

                Assert.That(exits, Is.EqualTo(1));
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(RpgInputAdapter.IsEntryContextActive, Is.True);
                Assert.That(values, Is.EquivalentTo(saved), "Leaving M06 early writes nothing.");
                Assert.That(ReturnStoryResume.Evaluate(read),
                    Is.EqualTo(ReturnStoryResumePoint.M06MineCamp));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(camObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EvaluateOffersM05RedSaltHarborAfterVerifiedLandingOnly()
        {
            Dictionary<string, int> landingOnly = SeedVerifiedM05ForMineCamp(decision: null);
            Assert.That(ReturnStoryResume.Evaluate(Reader(landingOnly)),
                Is.EqualTo(ReturnStoryResumePoint.M05RedSaltHarbor));

            var corruptLetters = new Dictionary<string, int>(landingOnly);
            corruptLetters[M05LettersFacts.DecisionKey] = 99;
            Assert.That(ReturnStoryResume.Evaluate(Reader(corruptLetters)),
                Is.EqualTo(ReturnStoryResumePoint.None));

            var corruptVisit = new Dictionary<string, int>(landingOnly);
            corruptVisit[M05HarborVisitFacts.VisitedMaskKey] =
                M05HarborVisitFacts.AllBeatsMask + 1;
            Assert.That(ReturnStoryResume.Evaluate(Reader(corruptVisit)),
                Is.EqualTo(ReturnStoryResumePoint.None));

            var orphanM06 = new Dictionary<string, int>(landingOnly);
            orphanM06[M06RescuePlanFacts.PlanKey] = (int)M06RescuePlan.OfficialHandover;
            Assert.That(ReturnStoryResume.Evaluate(Reader(orphanM06)),
                Is.EqualTo(ReturnStoryResumePoint.None));
        }

        [Test]
        public void ResumedRedSaltHarborOpensExplorationAndKeepsOfferWhenLeftEarly()
        {
            Dictionary<string, int> values = SeedVerifiedM05ForMineCamp(decision: null);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var root = new GameObject("Resumed red salt harbor");
            var camObj = new GameObject("Resumed red salt harbor camera", typeof(Camera));
            Camera camera = camObj.GetComponent<Camera>();
            camera.orthographic = true;
            M05RedSaltHarborSceneHost host = null;
            try
            {
                int completions = 0;
                int exits = 0;
                Assert.That(ReturnStoryResume.Evaluate(read),
                    Is.EqualTo(ReturnStoryResumePoint.M05RedSaltHarbor));
                Assert.That(M05RedSaltHarborSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.M05RedSaltHarbor, read, write,
                    _ => completions++, () => exits++, out host, camera), Is.True);
                Assert.That(host.Exploration, Is.Not.Null);
                Assert.That(host.CameraRig, Is.Not.Null);
                Assert.That(host.ActiveSurvey, Is.Null);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                var saved = new Dictionary<string, int>(values);

                host.Exit();

                Assert.That(exits, Is.EqualTo(1));
                Assert.That(completions, Is.EqualTo(0));
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(RpgInputAdapter.IsEntryContextActive, Is.True);
                Assert.That(values, Is.EquivalentTo(saved), "Leaving M05 early writes nothing.");
                Assert.That(ReturnStoryResume.Evaluate(read),
                    Is.EqualTo(ReturnStoryResumePoint.M05RedSaltHarbor));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(camObj);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
