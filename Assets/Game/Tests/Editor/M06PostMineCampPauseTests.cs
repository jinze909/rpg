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
    public sealed class M06PostMineCampPauseTests
    {
        private static readonly Type PauseType = typeof(RpgDialogueLog).Assembly.GetType(
            "Rpg.Runtime.RpgStoryPauseView", throwOnError: true);
        private static readonly FieldInfo SortingOrderConst = PauseType.GetField(
            "PauseCanvasSortingOrder", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly FieldInfo OpenedFrameField = PauseType.GetField(
            "openedFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ConfirmFrameField = PauseType.GetField(
            "confirmFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo HostPauseField = typeof(M06MineCampSceneHost).GetField(
            "pause", BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject hostObject;
        private GameObject cameraObject;

        [SetUp]
        public void SetUp()
        {
            hostObject = new GameObject("M06PostMineCampPauseTestsHost");
            cameraObject = new GameObject("M06PostMineCampPauseTestsCamera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
        }

        [TearDown]
        public void TearDown()
        {
            if (hostObject != null)
                UnityEngine.Object.DestroyImmediate(hostObject);
            if (cameraObject != null)
                UnityEngine.Object.DestroyImmediate(cameraObject);
        }

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static Dictionary<string, int> CreateSettledM06Values()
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
            Assert.That(M05LettersFacts.TryRecord(
                M05LetterDecision.TakePacket, read, write), Is.True);
            foreach (M06FamilyLetterRecipient recipient in new[]
            {
                M06FamilyLetterRecipient.TaoJi,
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            })
            {
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(recipient, read, write), Is.True);
            }
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover, true, M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
            return values;
        }

        private static void AdvanceM07ToDockRollCall(M07ExtractionNightView view)
        {
            view.ExecutePlanButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.ArrestRusButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
        }

        private static void BackdatePauseFrames(M06MineCampSceneHost sceneHost)
        {
            object pause = HostPauseField.GetValue(sceneHost);
            Assert.That(pause, Is.Not.Null);
            OpenedFrameField.SetValue(pause, Time.frameCount - 2);
            ConfirmFrameField.SetValue(pause, Time.frameCount - 2);
        }

        [Test]
        public void PauseOverM07ExtractionNightSortsAboveM07AndPreservesFactsOnResumeOrConfirmedExit()
        {
            Dictionary<string, int> values = CreateSettledM06Values();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            int exits = 0;

            using var sceneHost = new M06MineCampSceneHost(
                hostObject.transform,
                cameraObject.GetComponent<Camera>(),
                read, write, () => exits++);

            Assert.That(sceneHost.Exploration.TryPlaceAtWalkableTile(new Vector2Int(54, 35)), Is.True);
            Assert.That(sceneHost.Exploration.TryInteractAtCurrentPosition(), Is.True);
            Assert.That(sceneHost.ActiveExtractionNight, Is.Not.Null);
            Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.Not.Null);

            Canvas m07Canvas = hostObject.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "M07 extraction night canvas");

            Assert.That(sceneHost.OpenPause(), Is.True);
            Assert.That(sceneHost.IsPaused, Is.True);

            Canvas pauseCanvas = hostObject.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "Story pause canvas");
            int expectedOrder = (int)SortingOrderConst.GetRawConstantValue();
            Assert.That(pauseCanvas.sortingOrder, Is.EqualTo(expectedOrder));
            Assert.That(pauseCanvas.sortingOrder, Is.GreaterThan(m07Canvas.sortingOrder));
            Assert.That(pauseCanvas.sortingOrder, Is.GreaterThan(170));
            Assert.That(pauseCanvas.sortingOrder, Is.LessThan(190));

            Button resumeButton = pauseCanvas.GetComponentsInChildren<Button>(true)
                .Single(b => b.name == "Story pause continue");

            // Resume preserves M07 view and writes no M07 facts.
            BackdatePauseFrames(sceneHost);
            resumeButton.onClick.Invoke();
            Assert.That(sceneHost.IsPaused, Is.False);
            Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.Not.Null);
            Assert.That(M07ExtractionFacts.HasAnyPersistedFacts(read), Is.False);
            Assert.That(exits, Is.Zero);

            // Open pause again: first Exit click requests confirmation without exiting.
            Assert.That(sceneHost.OpenPause(), Is.True);
            pauseCanvas = hostObject.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "Story pause canvas");
            Button exitButton = pauseCanvas.GetComponentsInChildren<Button>(true)
                .Single(b => b.name == "Story pause return");
            BackdatePauseFrames(sceneHost);
            exitButton.onClick.Invoke();
            Assert.That(sceneHost.IsPaused, Is.True);
            Assert.That(exits, Is.Zero);
            Assert.That(M07ExtractionFacts.HasAnyPersistedFacts(read), Is.False);

            // Second Exit click on a later frame exits cleanly without mutating M07 facts.
            BackdatePauseFrames(sceneHost);
            exitButton.onClick.Invoke();
            Assert.That(exits, Is.EqualTo(1));
            Assert.That(sceneHost.IsDisposed, Is.True);
            Assert.That(M07ExtractionFacts.HasAnyPersistedFacts(read), Is.False);
        }

        [Test]
        public void ExternalLanguageChangesRefreshPauseCardAndOpenLogUntilDisposed()
        {
            string originalLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            Dictionary<string, int> values = CreateSettledM06Values();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            using var sceneHost = new M06MineCampSceneHost(
                hostObject.transform,
                cameraObject.GetComponent<Camera>(),
                read, write, () => { });
            try
            {
                // Open pause directly over camp exploration so no underlying
                // dialogue panel re-records lines into RpgDialogueLog on language switch.
                Assert.That(sceneHost.OpenPause(), Is.True);

                Canvas pauseCanvas = hostObject.GetComponentsInChildren<Canvas>(true)
                    .Single(c => c.name == "Story pause canvas");
                Text heading = pauseCanvas.GetComponentsInChildren<Text>(true)
                    .Single(t => t.text == "Paused");
                Text language = pauseCanvas.GetComponentsInChildren<Text>(true)
                    .Single(t => t.text == "Language: English");
                object pause = HostPauseField.GetValue(sceneHost);
                Assert.That(pause, Is.Not.Null);

                FieldInfo changedField = typeof(RpgUiLocalization).GetField(
                    "Changed", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(changedField, Is.Not.Null);
                Delegate handlers = (Delegate)changedField.GetValue(null);
                Assert.That(handlers.GetInvocationList().Any(handler => ReferenceEquals(handler.Target, pause)),
                    Is.True, "The open pause view subscribes to external localization refreshes.");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(heading.text, Is.EqualTo("已暂停"));
                Assert.That(language.text, Is.EqualTo("语言：简体中文"));

                Button logButton = pauseCanvas.GetComponentsInChildren<Button>(true)
                    .Single(b => b.name == "Story pause dialogue log");
                RpgDialogueLog.Clear();
                BackdatePauseFrames(sceneHost);
                logButton.onClick.Invoke();

                Transform logPanel = pauseCanvas.GetComponentsInChildren<Transform>(true)
                    .Single(t => t.name == "Story pause log");
                Text logTitle = logPanel.GetComponentsInChildren<Text>(true)
                    .Single(t => t.text == "对话记录");
                Text logBody = logPanel.GetComponentsInChildren<Text>(true)
                    .Single(t => t.text == "这一路上还没有对话。");
                Text logBack = logPanel.GetComponentsInChildren<Text>(true)
                    .Single(t => t.text == "返回");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(logTitle.text, Is.EqualTo("Dialogue log"));
                Assert.That(logBody.text, Is.EqualTo("Nothing has been said yet on this journey."));
                Assert.That(logBack.text, Is.EqualTo("Back"));

                sceneHost.Dispose();
                Delegate handlersAfterDispose = (Delegate)changedField.GetValue(null);
                Assert.That(handlersAfterDispose == null ||
                    !handlersAfterDispose.GetInvocationList().Any(handler => ReferenceEquals(handler.Target, pause)),
                    Is.True, "Disposing the pause view removes its localization subscription.");
            }
            finally
            {
                RpgDialogueLog.Clear();
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
        }

        [Test]
        public void PauseOverStoryLedgerKeepsTheRegionalTabAndRequiresExitConfirmation()
        {
            Dictionary<string, int> values = CreateSettledM06Values();
            Func<string, int> read = Reader(values);
            var original = new Dictionary<string, int>(values);
            int writes = 0;
            int exits = 0;
            using var sceneHost = new M06MineCampSceneHost(
                hostObject.transform, cameraObject.GetComponent<Camera>(),
                read, (key, value) => { writes++; values[key] = value; }, () => exits++);

            // Feed incomplete post-mine-camp progress into the shipped campaign
            // fallback; it opens the real ledger when no main stage is available.
            var enter = typeof(M06MineCampSceneHost).GetMethod(
                "OpenCampaignEntry", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(enter, Is.Not.Null);
            enter.Invoke(sceneHost, null);
            var entry = sceneHost.ActiveCampaignEntry;
            Assert.That(entry, Is.Not.Null);
            Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
            var ledgerView = entry.CommandHub.LedgerHost.ActiveView;
            Assert.That(ledgerView, Is.Not.Null);
            ledgerView.RegionalTabButton.onClick.Invoke();
            var selectedTab = ledgerView.ActiveTab;
            Assert.That(selectedTab, Is.EqualTo(ReturnStoryLedgerTab.RegionalTales));
            string regionalBody = ledgerView.Body.text;

            Canvas ledgerCanvas = ledgerView.Panel.GetComponentInParent<Canvas>();
            Assert.That(sceneHost.OpenPause(), Is.True);
            Canvas pauseCanvas = hostObject.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "Story pause canvas");
            Assert.That(pauseCanvas.sortingOrder, Is.GreaterThan(ledgerCanvas.sortingOrder));
            Button resume = pauseCanvas.GetComponentsInChildren<Button>(true)
                .Single(b => b.name == "Story pause continue");
            BackdatePauseFrames(sceneHost);
            resume.onClick.Invoke();
            Assert.That(sceneHost.IsPaused, Is.False);
            Assert.That(entry.CommandHub.LedgerHost.ActiveView, Is.SameAs(ledgerView));
            Assert.That(ledgerView.ActiveTab, Is.EqualTo(selectedTab));
            Assert.That(ledgerView.Body.text, Is.EqualTo(regionalBody));
            Assert.That(exits, Is.Zero);

            Assert.That(sceneHost.OpenPause(), Is.True);
            pauseCanvas = hostObject.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "Story pause canvas");
            Button quit = pauseCanvas.GetComponentsInChildren<Button>(true)
                .Single(b => b.name == "Story pause return");
            BackdatePauseFrames(sceneHost);
            quit.onClick.Invoke();
            Assert.That(sceneHost.IsPaused, Is.True);
            Assert.That(exits, Is.Zero);
            Assert.That(entry.CommandHub.LedgerHost.ActiveView, Is.SameAs(ledgerView));
            BackdatePauseFrames(sceneHost);
            quit.onClick.Invoke();
            Assert.That(exits, Is.EqualTo(1));
            Assert.That(sceneHost.IsDisposed, Is.True);
            Assert.That(writes, Is.Zero, "Neither ledger navigation nor pause may update the saved facts.");
            Assert.That(values, Is.EquivalentTo(original));
        }

        [Test]
        public void PauseOverM08WorkshopOrderSortsAboveM08AndResumesWithoutSubmittingChoice()
        {
            Dictionary<string, int> values = CreateSettledM06Values();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            int exits = 0;

            using var sceneHost = new M06MineCampSceneHost(
                hostObject.transform,
                cameraObject.GetComponent<Camera>(),
                read, write, () => exits++);

            Assert.That(sceneHost.Exploration.TryPlaceAtWalkableTile(new Vector2Int(54, 35)), Is.True);
            Assert.That(sceneHost.Exploration.TryInteractAtCurrentPosition(), Is.True);

            // Complete M07 to enter M08 Workshop Order.
            M07ExtractionNightView m07View = sceneHost.ActiveExtractionNight.ActiveView;
            AdvanceM07ToDockRollCall(m07View);
            m07View.LiangStayButton.onClick.Invoke();
            // The voyage home follows the roll call; closing its roster ends M07.
            Assert.That(m07View.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            for (int page = 0; page < 4; page++)
                m07View.AdvanceButton.onClick.Invoke();
            sceneHost.Tick(0.016f);

            Assert.That(sceneHost.ActiveCampaignEntry, Is.Not.Null);
            var workshop = sceneHost.ActiveCampaignEntry.MidgameHub.ActiveWorkshopHost;
            Assert.That(workshop, Is.Not.Null);
            var workshopView = workshop.ActiveView;
            Assert.That(workshopView, Is.Not.Null);
            var originalStage = workshopView.Session.Stage;
            var savedBeforePause = new Dictionary<string, int>(values);
            Assert.That(M08WorkshopDepositFacts.TryRead(read, out bool completedBefore), Is.True);
            Assert.That(completedBefore, Is.False, "The workshop order must not already be complete.");

            Canvas m08Canvas = hostObject.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "M08 first winch order canvas");

            Assert.That(sceneHost.OpenPause(), Is.True);
            Canvas pauseCanvas = hostObject.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "Story pause canvas");
            Assert.That(pauseCanvas.sortingOrder, Is.GreaterThan(m08Canvas.sortingOrder));

            Button resumeButton = pauseCanvas.GetComponentsInChildren<Button>(true)
                .Single(b => b.name == "Story pause continue");
            BackdatePauseFrames(sceneHost);
            resumeButton.onClick.Invoke();

            Assert.That(sceneHost.IsPaused, Is.False);
            Assert.That(sceneHost.ActiveCampaignEntry.MidgameHub.ActiveWorkshopHost.ActiveView, Is.SameAs(workshopView));
            Assert.That(workshopView.Session.Stage, Is.EqualTo(originalStage));
            Assert.That(M08WorkshopDepositFacts.TryRead(read, out bool completedAfter), Is.True);
            Assert.That(completedAfter, Is.False, "Resuming pause must not earn the deposit.");
            Assert.That(read(M08WorkshopDepositFacts.CompletedKey), Is.Zero);
            Assert.That(values, Is.EquivalentTo(savedBeforePause), "No persisted facts may change.");
            Assert.That(exits, Is.Zero);
        }
    }
}
