using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M10 on foot (M10JingwanArrival): after the M09 berth table the day
    /// goes on in Linchao; the ferry notice board opens the M10 notice, the
    /// Jingwan ferry waits behind a deadline card with no timer, Jiang
    /// Shen's gate still opens the ledger, and boarding crosses to the
    /// Jingwan quay, where the registry desk, Yi Lei's bench and the
    /// merchants' hall lead to the M10 assembly. The walk writes only the
    /// notice; the matched name is never saved.
    /// </summary>
    public sealed class M10JingwanArrivalTests
    {
        private const int PortraitWidth = 960;
        private const int PortraitHeight = 2400;

        private GameObject root;
        private string previousLanguage;
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(
                UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("M10 Jingwan test root");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            foreach (EventSystem system in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include))
                if (system != null && !previousEventSystems.Contains(system))
                    UnityEngine.Object.DestroyImmediate(system.gameObject);
            previousEventSystems.Clear();
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        // ------------------------------------------------------------ seeds

        /// <summary>A save through the confirmed M09 berth table (Act 3 is next).</summary>
        internal static Dictionary<string, int> SeedThroughBerthTable()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
            return values;
        }

        private static M06MineCampSceneHost Resume(Transform parent, Dictionary<string, int> values,
            List<string> written, Action onExit)
        {
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Action<string, int> write = (k, v) =>
            {
                written.Add(k);
                values[k] = v;
            };
            Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
            Assert.That(M06MineCampSceneHost.TryCreateResume(parent,
                ReturnStoryResumePoint.CampaignEntry, read, write, onExit, out M06MineCampSceneHost host), Is.True);
            return host;
        }

        private static string En(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.English);

        private static readonly string[] NoticeKeys =
        {
            M10WorldNoticeThreeFacts.ConfirmedKey, M10WorldNoticeThreeFacts.ArrivalIdentityKey
        };

        // ------------------------------------------------------------ tests

        [Test]
        public void TheDayAfterTheBerthTableOpensOnTheQuayWithTheFerryNoticeAndTheGate()
        {
            Dictionary<string, int> values = SeedThroughBerthTable();
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => exits++);
            try
            {
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                Assert.That(trip, Is.Not.Null, "After the M09 table, Act 3 starts on foot in Linchao.");
                Assert.That(host.ActiveNightTown, Is.Null);
                Assert.That(trip.IsWalkingTown, Is.True);
                Assert.That(trip.Walk.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(trip.Walk.HasSpot(M10JingwanArrival.NoticeSpot), Is.True);
                Assert.That(trip.Walk.HasSpot(M10JingwanArrival.LedgerSpot), Is.True);
                Assert.That(trip.Walk.HasSpot(M10JingwanArrival.FerrySpot), Is.False,
                    "The ferry waits until the notice is read.");
                Assert.That(trip.Walk.ObjectiveText, Is.EqualTo(En(M10JingwanArrival.BoardGoalKey)));
                Assert.That(trip.AtLinchaoFerry, Is.False);
                Assert.That(trip.ThreeRecordsMatched, Is.False);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(host.ActiveCampaignEntry.CommandHub.FinaleHub.EvaluateNextStage(),
                    Is.EqualTo(ReturnFinaleStage.M10Assembly));
                Assert.That(written, Is.Empty);
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void BeforeTheBerthTableThereIsNoJingwanFerry()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, M08LinchaoNightTownTests.Reader(values),
                (k, v) => values[k] = v), Is.True);
            var written = new List<string>();
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => { });
            try
            {
                Assert.That(host.ActiveJingwanArrival, Is.Null);
                Assert.That(host.ActiveNightTown, Is.Not.Null, "Qi Que's table still comes first.");
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void TheNoticeThenTheFerryCardWithoutATimerAndBackFromTheQuay()
        {
            Dictionary<string, int> values = SeedThroughBerthTable();
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => exits++);
            try
            {
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                LinchaoTownWalk walk = trip.Walk;

                // The ferry notice board opens the third notice over the town.
                Assert.That(walk.PlaceAtSpot(M10JingwanArrival.NoticeSpot), Is.True);
                Assert.That(walk.TryArriveAtSpot(), Is.True);
                M10WorldNoticeThreeView notice = entry.CommandHub.FinaleHub.ActiveM10Host?.ActiveWorldNoticeView;
                Assert.That(notice, Is.Not.Null, "The board opens the M10 notice.");
                Assert.That(trip.IsHeldForNotice && trip.AtLinchaoFerry, Is.True);
                Assert.That(notice.IsDelivered, Is.False);
                notice.AcknowledgeButton.onClick.Invoke();
                Assert.That(notice.IsDisposed, Is.True);
                Assert.That(M10WorldNoticeThreeFacts.TryReadForCurrentArrival(read, out bool observed) && observed,
                    Is.True);
                host.Tick(0.016f);
                Assert.That(trip.IsWalkingTown, Is.True, "The walk goes on once the notice is read.");
                Assert.That(trip.AtLinchaoFerry, Is.False);
                Assert.That(trip.Walk, Is.SameAs(walk));
                Assert.That(walk.HasSpot(M10JingwanArrival.NoticeSpot), Is.False);
                Assert.That(walk.HasSpot(M10JingwanArrival.FerrySpot), Is.True);
                Assert.That(walk.ObjectiveText, Is.EqualTo(En(M10JingwanArrival.FerryGoalKey)));
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys), "Only the notice is written.");

                // The ferry: a deadline card with two choices and no timer.
                var before = new Dictionary<string, int>(values);
                Assert.That(walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
                Assert.That(walk.TryArriveAtSpot(), Is.True);
                RpgStoryChoiceCardView card = trip.ActiveCard;
                Assert.That(card, Is.Not.Null);
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.FerryCard));
                Assert.That(card.ChoiceCount, Is.EqualTo(2));
                Assert.That(card.Choice(M10JingwanArrival.BoardChoice).GetComponentInChildren<Text>().text,
                    Is.EqualTo("Board for Jingwan"));
                Assert.That(card.Body.text, Does.Contain("whereabouts unknown"));
                for (int i = 0; i < 30; i++)
                    host.Tick(1f);
                Assert.That(trip.ActiveCard, Is.SameAs(card), "Waiting never closes the card.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(card.Choice(M10JingwanArrival.BoardChoice).GetComponentInChildren<Text>().text,
                    Is.EqualTo("上船，去镜湾"));
                Assert.That(card.Choice(M10JingwanArrival.NotYetChoice).GetComponentInChildren<Text>().text,
                    Is.EqualTo("还有事要办"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

                card.Choice(M10JingwanArrival.NotYetChoice).onClick.Invoke();
                Assert.That(card.IsDisposed, Is.True);
                Assert.That(trip.IsWalkingTown, Is.True);
                Assert.That(trip.Walk, Is.SameAs(walk), "Not yet: the same town, still walking.");
                Assert.That(values, Is.EquivalentTo(before), "Turning back writes nothing.");

                // Board: the crossing card plays over the town the boat leaves.
                Assert.That(walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
                Assert.That(walk.TryArriveAtSpot(), Is.True);
                trip.ActiveCard.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.Crossing));
                Assert.That(trip.Quay, Is.Null, "No Jingwan before the crossing.");
                Assert.That(trip.Walk, Is.Not.Null);
                trip.ActiveCard.Choice(0).onClick.Invoke();

                // The Jingwan quay: the berths, with the registry desk ahead.
                Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.Quay));
                Assert.That(trip.Walk, Is.Null, "The town is gone.");
                RpgCampaignRoute quay = trip.Quay;
                Assert.That(quay, Is.Not.Null);
                Assert.That(quay.HasTroupe, Is.False);
                Assert.That(quay.Hud.PlaceText, Is.EqualTo(En("m10.jingwan.place.berths")));
                Assert.That(quay.Hud.DirectionText, Is.EqualTo(En(M10JingwanArrival.RegistryGoalKey)));
                Assert.That(quay.Hud.ReturnText, Does.StartWith(En("m10.jingwan.return")));
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                Assert.That(trip.AtJingwanAssembly, Is.False);
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                host.Tick(0.016f);
                Assert.That(host.ActiveJingwanArrival, Is.SameAs(trip), "Walking the quay is play.");

                // Return ferries back to the Linchao quay steps.
                quay.Hud.ReturnButton.onClick.Invoke();
                Assert.That(trip.Quay, Is.Null);
                Assert.That(trip.IsWalkingTown, Is.True);
                Assert.That(trip.Walk.SpotInReach, Is.EqualTo(M10JingwanArrival.FerrySpot));
                Assert.That(UnityEngine.Object.FindObjectsByType<RpgMapPlayModeController>(FindObjectsInactive.Include)
                    .Count(map => map != null && map.CampaignRoute != null), Is.Zero);
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        [Test]
        public void JiangShensGateStillOpensTheLedgerAndClosingItReturnsToTheFerryTown()
        {
            Dictionary<string, int> values = SeedThroughBerthTable();
            var written = new List<string>();
            int exits = 0;
            M06MineCampSceneHost host = Resume(root.transform, values, written, () => exits++);
            try
            {
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.LedgerSpot), Is.True);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                Assert.That(trip.WantsLedger, Is.True);
                host.Tick(0.016f);
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.StoryLedger));
                Assert.That(host.ActiveJingwanArrival, Is.Null);
                ReturnStoryLedgerView ledger = entry.CommandHub.LedgerHost.ActiveView;
                Assert.That(ledger, Is.Not.Null);
                ledger.CloseButton.onClick.Invoke();
                host.Tick(0.016f);
                Assert.That(host.ActiveJingwanArrival, Is.Not.Null, "Closing the ledger walks the town again.");
                Assert.That(host.ActiveJingwanArrival.IsWalkingTown, Is.True);
                Assert.That(written, Is.Empty);
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                host.Dispose();
            }
        }

        // ------------------------------------------------------- play mode

        [UnityTest]
        public IEnumerator LinchaoFerryToTheJingwanAssemblyCapturesGameView()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Lambdas' closures created before the reload would be lost:
            // the walk runs in its own iterator.
            yield return RunFerryToAssembly();
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunFerryToAssembly()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("M10 Jingwan loop");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                InputSystem.AddDevice<Gamepad>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Dictionary<string, int> values = SeedThroughBerthTable();
                Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
                var written = new List<string>();
                host = Resume(owner.transform, values, written, () => { });
                yield return Frames(host, 2);
                M10JingwanArrival trip = host.ActiveJingwanArrival;
                Assert.That(trip, Is.Not.Null);
                ReturnCampaignEntryHost entry = host.ActiveCampaignEntry;

                // The notice at the ferry board.
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.NoticeSpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                M10WorldNoticeThreeView notice = entry.CommandHub.FinaleHub.ActiveM10Host?.ActiveWorldNoticeView;
                Assert.That(notice, Is.Not.Null);
                CaptureFrames(trip.Walk.World, notice.Panel.GetComponentInParent<Canvas>(), "m10-ferry-notice",
                    notice.LayoutForViewportAspect);
                notice.AcknowledgeButton.onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.IsWalkingTown, Is.True);

                // The ferry's deadline card, then the crossing over the town.
                Assert.That(trip.Walk.PlaceAtSpot(M10JingwanArrival.FerrySpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(trip.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                RpgStoryChoiceCardView card = trip.ActiveCard;
                Assert.That(card, Is.Not.Null);
                CaptureFrames(trip.Walk.World, card.Canvas, "m10-ferry-deadline-card", card.LayoutForViewportAspect);
                card.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView crossing = trip.ActiveCard;
                Assert.That(crossing, Is.Not.Null);
                CaptureFrames(trip.Walk.World, crossing.Canvas, "m10-crossing-card", crossing.LayoutForViewportAspect);
                crossing.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                RpgMapPlayModeController map = trip.Map;
                RpgCampaignRoute quay = trip.Quay;
                Assert.That(quay, Is.Not.Null);
                RpgCampaignMapHud hud = quay.Hud;
                CaptureHud(hud, "m10-jingwan-quay");

                // The hall door before the name is matched: Yi Lei's line, no assembly.
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.HallStop,
                    new Vector2(38.5f, 18.5f));
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True);
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView locked = trip.ActiveCard;
                Assert.That(locked, Is.Not.Null);
                Assert.That(locked.Body.text, Does.Contain("empty-handed"));
                Assert.That(entry.CommandHub.FinaleHub.ActiveM10Host?.ActiveView, Is.Null);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutCaseForViewportAspect(locked, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(locked.Canvas, "m10-hall-locked-zh-960x540", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                locked.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                // The bench waits for the registry desk.
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.BenchStop,
                    new Vector2(26.5f, 16.5f));
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False,
                    "Yi Lei's bench opens after the registry desk.");
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.RegistryStop,
                    new Vector2(15.5f, 18.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                Assert.That(trip.ActiveCard.Body.text, Does.Contain("Ruiya"));
                trip.ActiveCard.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.RegistryVisited, Is.True);
                Assert.That(hud.DirectionText, Is.EqualTo(En(M10JingwanArrival.BenchGoalKey)));

                // Yi Lei's bench: a wrong comparison retries at no cost.
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.BenchStop,
                    new Vector2(26.5f, 16.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView bench = trip.ActiveCard;
                Assert.That(bench.ChoiceCount, Is.EqualTo(3));
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(320, 800) })
                    {
                        hud.LayoutCaseForViewportAspect(bench, (float)size.x / size.y);
                        hud.WorldCamera.Render();
                        RpgFrameCapture.CaptureOverlayCanvasAt(bench.Canvas,
                            $"m10-yilei-bench-{suffix}-{size.x}x{size.y}", size.x, size.y);
                    }
                }
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var beforeChoice = new Dictionary<string, int>(values);
                bench.Choice(M10JingwanArrival.BerthChoice).onClick.Invoke();
                Assert.That(trip.ThreeRecordsMatched, Is.False);
                Assert.That(bench.ChoiceCount, Is.EqualTo(3), "The same three records, again.");
                bench.Choice(M10JingwanArrival.OwnNameChoice).onClick.Invoke();
                Assert.That(trip.ThreeRecordsMatched, Is.False);
                bench.Choice(M10JingwanArrival.FamilyChoice).onClick.Invoke();
                Assert.That(trip.ThreeRecordsMatched, Is.True);
                Assert.That(bench.ChoiceCount, Is.EqualTo(1));
                Assert.That(bench.Body.text, Does.Contain("seal"));
                Assert.That(values, Is.EquivalentTo(beforeChoice), "Matching the name is not saved.");
                bench.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(hud.DirectionText, Is.EqualTo(En(M10JingwanArrival.HallGoalKey)));

                // The hall door opens the M10 assembly over the quay.
                yield return WalkTo(host, map, () => quay.StopHere == M10JingwanArrival.HallStop,
                    new Vector2(38.5f, 18.5f));
                Assert.That(trip.AtJingwanAssembly, Is.True);
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 2);
                M10AssemblyView assembly = entry.CommandHub.FinaleHub.ActiveM10Host?.ActiveView;
                Assert.That(assembly, Is.Not.Null, "The hall door opens the assembly.");
                Assert.That(assembly.Session.Phase, Is.EqualTo(M10AssemblyPhase.ThreeRecordReconciliation),
                    "The notice read at the ferry is carried in.");
                Assert.That(entry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.FinaleFlow));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                hud.LayoutCaseForViewportAspect(assembly, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(assembly.Panel.GetComponentInParent<Canvas>(),
                    "m10-assembly-at-hall-zh-960x540", 960, 540);
                Assert.That(written.Distinct(), Is.EquivalentTo(NoticeKeys),
                    "Up to the assembly only the notice is written.");
                Assert.That(read(M10AssemblyFacts.ConfirmedKey), Is.Zero);

                void ChooseAssembly(Button choice)
                {
                    assembly.Pager.FinishAll();
                    Assert.That(choice.IsActive() && choice.IsInteractable(), Is.True, choice.name);
                    choice.onClick.Invoke();
                }
                ChooseAssembly(assembly.ReconcileRecordsButton);
                assembly.Pager.FinishAll();
                ChooseAssembly(assembly.PresentM02CopyButton.IsActive()
                    ? assembly.PresentM02CopyButton : assembly.RetrieveArchiveCopyButton);
                ChooseAssembly(assembly.KeepConfidentialButton);
                ChooseAssembly(assembly.SignFullCoverageButton);
                ChooseAssembly(assembly.HearBellTowerReportButton);
                ChooseAssembly(assembly.ConfirmAssemblyButton);
                yield return Frames(host, 2);
                Assert.That(M10AssemblyFacts.TryRead(read, out M10AssemblyRecord? savedAssembly), Is.True);
                Assert.That(savedAssembly.HasValue, Is.True);
                Assert.That(host.ActiveJingwanArrival, Is.Null);
                var ferry = host.ActiveHuilanFerryCard;
                Assert.That(ferry, Is.Not.Null, "Leaving the hall after confirming opens the coast ferry, not the ledger.");
                Assert.That(entry.CommandHub.FinaleHub.ActiveM11Host?.ActiveView, Is.Null);
                var beforeFerry = new Dictionary<string, int>(values);

                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    string lang = locale == RpgUiLocalization.Chinese ? "zh" : "en";
                    var label = ferry.Choice(0).GetComponentInChildren<Text>();
                    var button = (RectTransform)ferry.Choice(0).transform;
                    foreach (int height in new[] { 800, 568 })
                    {
                        ferry.LayoutForViewportAspect(320f / height);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(ferry.Heading.fontSize, Is.EqualTo(42));
                        Assert.That(ferry.Body.fontSize, Is.EqualTo(40));
                        Assert.That(label.fontSize, Is.EqualTo(40));
                        Assert.That(label.resizeTextForBestFit || ferry.Heading.resizeTextForBestFit, Is.False);
                        Assert.That(ferry.Body.preferredHeight, Is.LessThanOrEqualTo(ferry.Body.rectTransform.rect.height));
                        Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width));
                        Assert.That(button.rect.height * 320f / 960f, Is.GreaterThanOrEqualTo(44f));
                        string frame = height == 800 ? $"m11-huilan-coast-ferry-portrait-{lang}"
                            : $"m11-huilan-coast-ferry-short-{lang}";
                        RpgFrameCapture.CaptureOverlayCanvasAt(ferry.Canvas, frame, 320, height);
                    }
                    ferry.LayoutForViewportAspect(16f / 9f);
                    Assert.That(ferry.Body.fontSize, Is.EqualTo(16));
                    Assert.That(label.fontSize, Is.EqualTo(15));
                    Assert.That(label.resizeTextForBestFit, Is.True);
                }
                ferry.LayoutForViewportAspect(320f / 800f);
                ferry.Choice(0).onClick.Invoke();
                yield return Frames(host, 1);
                var rescue = entry.CommandHub.FinaleHub.ActiveM11Host?.ActiveView;
                Assert.That(rescue, Is.Not.Null, "The ferry lands outside Huilan Pass.");
                Assert.That(rescue.Session.Phase, Is.EqualTo(M11Phase.ThreeBellsAndEntry));
                Assert.That(values, Is.EquivalentTo(beforeFerry), "Moving to the shore cannot write an outcome.");
                rescue.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(rescue.Panel.GetComponentInParent<Canvas>(),
                    "m11-huilan-coast-arrival-portrait-zh", 320, 800);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
            }
        }

        // Drive the scene host as ReturnOpeningContinuation.Update does.
        private static IEnumerator Frames(M06MineCampSceneHost host, int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
                if (host != null && !host.IsDisposed)
                    host.Tick(Time.unscaledDeltaTime);
            }
        }

        // Walk the quay's real tiles toward a point: along the cobbled lane
        // (y 14.5) first, then across, until done or the walk stalls.
        private static IEnumerator WalkTo(M06MineCampSceneHost host, RpgMapPlayModeController map,
            Func<bool> done, Vector2 target)
        {
            const float dt = 1f / 30f;
            RpgCampaignRoute route = map.CampaignRoute;
            for (int leg = 0; leg < 3 && !done(); leg++)
            {
                for (int i = 0; i < 600 && !done(); i++)
                {
                    Vector2 at = route.Position;
                    Vector2 goal = leg == 0 ? new Vector2(at.x, 14.5f)
                        : leg == 1 ? new Vector2(target.x, 14.5f) : target;
                    Vector2 delta = goal - at;
                    if (delta.magnitude < 0.2f)
                        break;
                    map.ProcessInputFrame(new RpgMapInputFrame { Move = delta.normalized }, dt);
                }
                yield return Frames(host, 1);
            }
            Assert.That(done(), Is.True, $"Walking toward {target} stopped at {route.Position}.");
        }

        private static void CaptureHud(RpgCampaignMapHud hud, string stage)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(320, 800) })
                    {
                        hud.LayoutForViewportAspect((float)size.x / size.y);
                        hud.WorldCamera.Render();
                        RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas,
                            $"{stage}-{suffix}-{size.x}x{size.y}", size.x, size.y);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static void CaptureFrames(RpgStageWorld world, Canvas canvas, string stage, Action<float> layout)
        {
            Assert.That(world, Is.Not.Null, stage);
            Assert.That(canvas, Is.Not.Null, stage);
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureWorldWithCanvas(world, canvas, stage + "-" + suffix + "-16x9", 960, 540,
                        (width, height) => layout?.Invoke((float)width / height));
                    RpgFrameCapture.CaptureWorldWithCanvas(world, canvas, stage + "-" + suffix + "-portrait",
                        PortraitWidth, PortraitHeight, (width, height) => layout?.Invoke((float)width / height));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                layout?.Invoke((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
