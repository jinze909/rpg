using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The M08 night town played live: a title Continue into the workshop
    /// over the daytime town, night falls on the quay, the gate turns the
    /// player back to Shen Li, Back pauses the walk and Resume hands it back
    /// at once, the quay steps open the dock truth (silence), the night's
    /// rest breaks the day, the boatmen crowd the notice board and the board
    /// opens the notice; once it is read the day goes on to Qi Que at her
    /// warehouse door, where the M09 berth table opens over the quay; leaving
    /// from the pause over the table writes nothing more and the next
    /// Continue starts on the day quay walking to Qi Que. GameView frames in
    /// Chinese and English at 16:9 and phone portrait (see
    /// M08_NIGHT_TOWN_STAGES in tools/collect_unity_p0.py).
    /// </summary>
    public sealed class M08LinchaoNightTownLoopTests
    {
        // A 320x800 phone screen as the logical canvas the shared Expand fit
        // gives it: 960 wide (CaptureWorldWithCanvas needs >= 960x540).
        private const int PortraitWidth = 960;
        private const int PortraitHeight = 2400;

        private static readonly Type PauseType = typeof(RpgDialogueLog).Assembly.GetType(
            "Rpg.Runtime.RpgStoryPauseView", throwOnError: true);
        private static readonly MethodInfo PauseLayout = PauseType.GetMethod(
            "LayoutForViewportAspect", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo HostPauseField = typeof(M06MineCampSceneHost).GetField(
            "pause", BindingFlags.Instance | BindingFlags.NonPublic);

        [UnityTest]
        public IEnumerator NightTownLoopFromTheWorkshopToTheNoticeCapturesGameView()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Locals that lambdas capture live in a compiler closure created
            // when their scope starts. Created before the domain reload it
            // would be lost, so the loop runs in its own iterator.
            yield return RunNightTownLoop();
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator SplitRouteShipwrightFeeAndPaidBerthsCaptureGameView()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return RunShipwrightFeeLoop();
            // Let deferred destruction clear the first run's input and canvases.
            yield return null;
            yield return RunShipwrightFeeLoop(removeShipwrightArt: true);
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunNightTownLoop()
        {
            // The domain reload reset what DialogueTypingTestSetup set for
            // the suite: read every page at once again, as the panel clicks
            // below expect.
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var root = new GameObject("M08 night town loop");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            M06MineCampSceneHost again = null;
            input.Setup();
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
                Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: false);
                Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
                var written = new List<string>();
                Action<string, int> write = (k, v) =>
                {
                    written.Add(k);
                    values[k] = v;
                };
                int exits = 0;

                // Title Continue after M07: the workshop over the town by day.
                Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => exits++, out host), Is.True);
                yield return Frames(host, 1);
                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null, "The workshop plays over the town, not a black screen.");
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Backdrop));
                Assert.That(town.World.HostsScene, Is.True);
                M08FirstWinchOrderView workshop = host.ActiveCampaignEntry.MidgameHub.ActiveWorkshopHost.ActiveView;
                Assert.That(workshop, Is.Not.Null);
                CaptureFrames(town.World, workshop.Panel.GetComponentInParent<Canvas>(), "m08-workshop-backdrop",
                    workshop.LayoutForViewportAspect);

                // In play mode the pager holds the choices until its last
                // page is read and they have faded in, as for a player.
                yield return ClickWhenReady(host, workshop.Pager, () => workshop.PrimaryButton);
                yield return ClickWhenReady(host, workshop.Pager, () => workshop.SecondaryButton);
                yield return ClickWhenReady(host, workshop.Pager, () => workshop.PrimaryButton);
                yield return ClickWhenReady(host, workshop.Pager, () => workshop.SecondaryButton);
                yield return ClickWhenReady(host, workshop.Pager, () => workshop.PrimaryButton);
                Assert.That(workshop.Session.IsCompleted, Is.True);
                yield return ClickWhenReady(host, workshop.Pager, () => workshop.FinishButton);
                yield return Frames(host, 2);
                // The courtyard supper comes first, still by day.
                M08CourtyardDinnerView dinner = host.ActiveCourtyardDinner;
                Assert.That(dinner, Is.Not.Null, "The courtyard supper comes before night falls.");
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Backdrop));
                yield return ClickWhenReady(host, dinner.Pager, () => dinner.OfferNamesButton);
                yield return ClickWhenReady(host, dinner.Pager, () => dinner.FinishButton);
                yield return Frames(host, 2);
                // Night falls behind the Linchao curtain; the walk waits for it.
                yield return WaitOutCurtain(host, town, input, gamepad, LinchaoTimeOfDay.Day);

                // Night on the quay: the player walks, Shen Li on the steps.
                Assert.That(host.ActiveNightTown, Is.SameAs(town));
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                Assert.That(town.ShenLiOnQuay, Is.True);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo(
                    RpgUiLocalization.Get(M08LinchaoNightTown.NightGoalKey, RpgUiLocalization.English)));
                Canvas walkCanvas = town.Walk.GetComponentsInChildren<Canvas>(true)
                    .Single(c => c.name == M08LinchaoNightTown.WalkName + " canvas");
                CaptureFrames(town.World, walkCanvas, "m08-town-night-quay-spawn", null);
                Dictionary<string, int> afterWorkshop = new Dictionary<string, int>(values);

                // Turning in first: stopped at the gate by Shen Li's words.
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.RestSpot));
                var interact = Resources.Load<InputActionAsset>("Input/RpgControls")
                    .FindActionMap("Gameplay", true).FindAction("Ring", true);
                int keyboardBinding = Enumerable.Range(0, interact.bindings.Count).First(i =>
                    interact.bindings[i].path.StartsWith("<Keyboard>/", StringComparison.Ordinal));
                int padBinding = Enumerable.Range(0, interact.bindings.Count).First(i =>
                    interact.bindings[i].path.StartsWith("<Gamepad>/", StringComparison.Ordinal));
                var savedKey = interact.bindings[keyboardBinding];
                var savedPad = interact.bindings[padBinding];
                try
                {
                    string arrival = RpgUiLocalization.Get(M08LinchaoNightTown.RestArriveKey);
                    string key = RpgInputAdapter.GameplayKeyboardInteractionLabel();
                    string pad = RpgInputAdapter.GameplayGamepadInteractionLabel();
                    Assert.That(key, Is.Not.Empty);
                    Assert.That(pad, Is.Not.Empty);
                    Assert.That(town.Walk.ObjectiveText, Is.EqualTo(string.Format(arrival, key)));
                    interact.ApplyBindingOverride(keyboardBinding, string.Empty);
                    yield return Frames(host, 1);
                    Assert.That(RpgInputAdapter.GameplayKeyboardInteractionLabel(), Is.Empty);
                    Assert.That(town.Walk.ObjectiveText, Is.EqualTo(string.Format(arrival, pad)),
                        "The real objective names the available gamepad button.");
                    CaptureFrames(town.World, walkCanvas, "m08-town-rest-gamepad-only", null);
                    // Compare a native crop with the older logical frame at precisely the
                    // same spot. Do not override the world lens or Pixel Perfect references.
                    Vector3 gatePlayer = town.World.PlayerWorldPosition;
                    RpgFrameCapture.CaptureWorldWithNativePixelCrop(town.World,
                        "m08-town-rest-gamepad-native-960x2400", PortraitWidth, PortraitHeight,
                        requirePictureAtVerticalEdges: true,
                        inspectRenderedCamera: rendered =>
                        {
                            Vector3 projected = rendered.WorldToViewportPoint(
                                town.World.PlayerWorldPosition);
                            Assert.That(projected.x, Is.InRange(0.02f, 0.98f),
                                "The player at the gate remains visible at portrait edges.");
                            Assert.That(projected.y, Is.InRange(0.02f, 0.98f));
                        },
                        overlayCanvas: walkCanvas);
                    Assert.That(town.World.PlayerWorldPosition, Is.EqualTo(gatePlayer));
                    Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.RestSpot));
                    Assert.That(town.Walk.ObjectiveText, Is.EqualTo(string.Format(arrival, pad)));
                    interact.ApplyBindingOverride(padBinding, string.Empty);
                    yield return Frames(host, 1);
                    string unboundObjective = string.Format(arrival,
                        RpgUiLocalization.Get("walk.interact"));
                    Assert.That(town.Walk.ObjectiveText, Is.EqualTo(unboundObjective));
                    Assert.That(TryReadVisibleObjective(walkCanvas, unboundObjective), Is.True,
                        "The walking HUD must show the unbound fallback, not the old controller prompt.");
                    Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.RestSpot));
                    Assert.That(town.IsWalking, Is.True);
                    Assert.That(town.HasCard, Is.False, "Unbinding cannot open the gate conversation.");
                    string languageBeforeFallback = RpgUiLocalization.Language;
                    try
                    {
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        yield return Frames(host, 1);
                        string chineseFallback = string.Format(
                            RpgUiLocalization.Get(M08LinchaoNightTown.RestArriveKey),
                            RpgUiLocalization.Get("walk.interact"));
                        Assert.That(town.Walk.ObjectiveText, Is.EqualTo(chineseFallback));
                        Assert.That(TryReadVisibleObjective(walkCanvas, chineseFallback), Is.True);
                        Assert.That(TryReadVisibleObjective(walkCanvas, unboundObjective), Is.False,
                            "The previous English objective cannot remain in the visible HUD.");
                        Assert.That(town.World.PlayerWorldPosition, Is.EqualTo(gatePlayer));
                        Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.RestSpot));
                        Assert.That(town.HasCard, Is.False);
                        Assert.That(values, Is.EquivalentTo(afterWorkshop),
                            "Unbinding and locale changes must not write story facts.");
                    }
                    finally
                    {
                        RpgUiLocalization.SetLanguage(languageBeforeFallback);
                    }
                    interact.ApplyBindingOverride(keyboardBinding, savedKey);
                    yield return Frames(host, 1);
                    Assert.That(RpgInputAdapter.GameplayGamepadInteractionLabel(), Is.Empty);
                    Assert.That(town.Walk.ObjectiveText, Is.EqualTo(string.Format(arrival, key)));
                    interact.ApplyBindingOverride(padBinding, savedPad);
                    interact.ApplyBindingOverride(keyboardBinding, string.Empty);
                    yield return Frames(host, 1);
                    yield return PressAndWait(host, gamepad, GamepadButton.South, () => town.HasCard);
                }
                finally
                {
                    interact.ApplyBindingOverride(keyboardBinding, savedKey);
                    interact.ApplyBindingOverride(padBinding, savedPad);
                }
                Assert.That(town.HasCard, Is.True, "Pad A at the gate interacts.");
                M08NightTownCardView refusal = town.ActiveCard;
                Assert.That(refusal.BodyKey, Is.EqualTo(M08LinchaoNightTown.RefusalBodyKey));
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                yield return Frames(host, 3);
                Assert.That(town.ActiveCard, Is.SameAs(refusal), "The card waits for the player.");
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                CaptureFrames(town.World, refusal.Canvas, "m08-town-rest-refused", town.LayoutForViewportAspect);
                refusal.ContinueButton.onClick.Invoke();
                yield return Frames(host, 1);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.QuayGoalKey));
                Assert.That(values, Is.EquivalentTo(afterWorkshop), "The gate writes nothing.");

                // Pad B pauses the walk; Resume gives the player the quay back at once.
                Vector2Int steps = town.World.Map.TryGetMarker(M08LinchaoNightTown.QuayStepsMarker,
                    out Vector2Int stepsCell) ? stepsCell : default;
                Assert.That(town.Walk.PlaceAtCell(steps + M08LinchaoNightTown.SpawnOffset), Is.True);
                yield return PressAndWait(host, gamepad, GamepadButton.East, () => host.IsPaused);
                Assert.That(host.IsPaused, Is.True, "Pad B on the walk opens the pause.");
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(exits, Is.Zero);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Canvas pauseCanvas = root.GetComponentsInChildren<Canvas>()
                    .Single(c => c.name == "Story pause canvas");
                object pause = HostPauseField.GetValue(host);
                Assert.That(pause, Is.Not.Null);
                Assert.That(PauseLayout, Is.Not.Null);
                CaptureFrames(town.World, pauseCanvas, "m08-town-pause",
                    aspect => PauseLayout.Invoke(pause, new object[] { aspect }));
                yield return null;
                pauseCanvas.GetComponentsInChildren<Button>(true)
                    .Single(b => b.name == "Story pause continue").onClick.Invoke();
                Assert.That(host.IsPaused, Is.False);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                Vector2 beforeMove = town.Walk.WalkerPosition;
                input.Set(gamepad.leftStick, Vector2.right);
                yield return Frames(host, 3);
                Assert.That(town.Walk.WalkerPosition.x, Is.GreaterThan(beforeMove.x),
                    "The player moves within a few frames after Resume.");
                input.Set(gamepad.leftStick, Vector2.zero);
                yield return Frames(host, 1);

                // Esc pauses the walk too.
                yield return PressKeyAndWait(host, keyboard, Key.Escape, () => host.IsPaused);
                Assert.That(host.IsPaused, Is.True, "Esc on the walk opens the pause.");
                yield return null;
                root.GetComponentsInChildren<Canvas>().Single(c => c.name == "Story pause canvas")
                    .GetComponentsInChildren<Button>(true)
                    .Single(b => b.name == "Story pause continue").onClick.Invoke();
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                yield return Frames(host, 1);

                // Sitting down beside Shen Li: the existing dock truth, answered with silence.
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.QuayStepsSpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.QuayStepsSpot));
                yield return PressAndWait(host, gamepad, GamepadButton.South,
                    () => host.ActiveCampaignEntry.MidgameHub.ActiveDockTruthHost?.ActiveView != null);
                M08DockTruthView dock = host.ActiveCampaignEntry.MidgameHub.ActiveDockTruthHost?.ActiveView;
                Assert.That(dock, Is.Not.Null, "Pad A on the steps opens the dock truth.");
                Assert.That(town.Phase, Is.EqualTo(M08NightTownPhase.Scene));
                CaptureFrames(town.World, dock.Panel.GetComponentInParent<Canvas>(), "m08-town-dock-truth-on-steps",
                    dock.LayoutForViewportAspect);
                yield return ClickWhenReady(host, dock.Pager, () => dock.HearButton);
                yield return ClickWhenReady(host, dock.Pager, () => dock.SecondResponseButton);
                yield return ClickWhenReady(host, dock.Pager, () => dock.FinishButton);
                Assert.That(M08DockTruthFacts.TryRead(read, out M08DockTruthResponse? reply), Is.True);
                Assert.That(reply, Is.EqualTo(M08DockTruthResponse.StaySilent));
                yield return Frames(host, 2);
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.ShenLiOnQuay, Is.False);
                Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.NightGoalKey));

                // The night's rest, then daybreak.
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.RestSpot), Is.True);
                yield return Frames(host, 1);
                yield return PressAndWait(host, gamepad, GamepadButton.South, () => town.HasCard);
                M08NightTownCardView rest = town.ActiveCard;
                Assert.That(rest, Is.Not.Null);
                Assert.That(rest.BodyKey, Is.EqualTo(M08LinchaoNightTown.RestBodyKey));
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
                CaptureFrames(town.World, rest.Canvas, "m08-town-rest-card", town.LayoutForViewportAspect);
                rest.ContinueButton.onClick.Invoke();
                // Dawn breaks behind the curtain; the walk waits for it.
                yield return WaitOutCurtain(host, town, input, gamepad, LinchaoTimeOfDay.Night);
                yield return Frames(host, 1);
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(town.RealDaybreakObserved, Is.True);
                Assert.That(town.IsWalking, Is.True);
                foreach (string boatman in M08LinchaoNightTown.BoatmanKeys)
                    Assert.That(town.World.HasResidentAt(boatman), Is.True, boatman);

                // Morning: boatmen round the notice board; only the board opens the notice.
                Vector2Int board = town.World.Map.TryGetMarker(M08LinchaoNightTown.NoticeBoardMarker,
                    out Vector2Int boardCell) ? boardCell : default;
                Assert.That(town.Walk.PlaceAtCell(board + new Vector2Int(0, -2)), Is.True);
                yield return Frames(host, 3);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo(
                    RpgUiLocalization.Get(M08LinchaoNightTown.BoardGoalKey, RpgUiLocalization.English)));
                CaptureFrames(town.World, walkCanvas, "m08-town-day-notice-crowd", null);
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.NoticeBoardSpot), Is.True);
                yield return Frames(host, 1);
                yield return PressAndWait(host, gamepad, GamepadButton.South,
                    () => host.ActiveCampaignEntry.MidgameHub.ActiveFirstNoticeHost?.ActiveView != null);
                M08FirstWorldNoticeView notice = host.ActiveCampaignEntry.MidgameHub.ActiveFirstNoticeHost?.ActiveView;
                Assert.That(notice, Is.Not.Null, "Pad A at the board opens the notice by day.");
                CaptureFrames(town.World, notice.Panel.GetComponentInParent<Canvas>(), "m08-town-notice-panel",
                    notice.LayoutForViewportAspect);

                Assert.That(notice.ShowsShenLine, Is.True);
                yield return ClickWhenReady(host, null, () => notice.ReadOnButton);
                Assert.That(notice.EveningPending, Is.False);
                yield return ClickWhenReady(host, null, () => notice.AcknowledgeButton);
                Assert.That(M08FirstWorldNoticeFacts.TryRead(read, out bool noticeRead) && noticeRead, Is.True);
                yield return Frames(host, 2);

                // The day goes on: Qi Que waits at her warehouse door.
                Assert.That(host.ActiveNightTown, Is.SameAs(town));
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.IsAfterNotice, Is.True);
                Assert.That(town.World.HasResidentAt(M08LinchaoNightTown.QiQueKey), Is.True);
                Assert.That(host.ActiveCampaignEntry.ActiveMode, Is.EqualTo(ReturnCampaignEntryMode.None));
                Assert.That(town.Walk.ObjectiveText, Is.EqualTo(
                    RpgUiLocalization.Get(M08LinchaoNightTown.QiQueGoalKey, RpgUiLocalization.English)));
                Vector2Int door = town.World.Map.TryGetMarker(M08LinchaoNightTown.QiQueMarker,
                    out Vector2Int doorCell) ? doorCell : default;
                // A few steps short of her door, with her in view.
                bool placed = false;
                foreach (Vector2Int step in new[]
                         {
                             new Vector2Int(4, 0), new Vector2Int(3, -1), new Vector2Int(4, -2),
                             new Vector2Int(-4, -2), new Vector2Int(0, -3),
                         })
                {
                    if (!town.Walk.PlaceAtCell(door + step))
                        continue;
                    placed = true;
                    break;
                }
                Assert.That(placed, Is.True, "A walkable cell near Qi Que's door.");
                yield return Frames(host, 2);
                Assert.That(town.AtSecondBatchTable, Is.False);
                CaptureFrames(town.World, walkCanvas, "m08-town-walk-to-qi-que", null);

                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.QiQueSpot), Is.True);
                yield return Frames(host, 1);
                Assert.That(town.Walk.SpotInReach, Is.EqualTo(M08LinchaoNightTown.QiQueSpot));
                yield return PressAndWait(host, gamepad, GamepadButton.South,
                    () => host.ActiveCampaignEntry.MidgameHub.ActiveBerthTableHost?.ActiveView != null);
                M09BerthTableView table = host.ActiveCampaignEntry.MidgameHub.ActiveBerthTableHost?.ActiveView;
                Assert.That(table, Is.Not.Null, "Pad A at Qi Que's door opens the berth table.");
                Assert.That(town.AtSecondBatchTable, Is.True);
                Assert.That(table.Session.BaseBerths, Is.EqualTo(M09BerthTableFacts.DefaultBaseBerths));
                Assert.That(table.Session.PendingNames, Is.EqualTo(M09WaitingList.AuthoredBaseRows));
                Assert.That(table.Session.ShenLiPresent, Is.True);
                Assert.That(table.OpeningExchangePending, Is.True);
                for (int page = 0; page < M09BerthTableView.OpeningPageCount && table.OpeningExchangePending; page++)
                {
                    int shown = table.OpeningPage;
                    yield return PressAndWait(host, gamepad, GamepadButton.South,
                        () => !table.OpeningExchangePending || table.OpeningPage != shown);
                }
                Assert.That(table.OpeningExchangePending, Is.False);
                AssertBerthOffersKeepContrastBeforeTheirFirstTint(table);
                // Deterministic guard for the shared factory: a button built
                // on a live canvas in play mode rests on its fill from the
                // first frame and stays there (the white-start fade lasted
                // fadeDuration, so the check above alone depends on timing).
                Button probe = RpgUiTheme.CreateButton(table.Panel.transform, "FadeProbe",
                    Vector2.zero, new Vector2(40f, 20f), 12, out Text _);
                Color probeResting = probe.colors.normalColor * probe.colors.colorMultiplier;
                Assert.That(probe.targetGraphic.canvasRenderer.GetColor(), Is.EqualTo(probeResting),
                    "A new themed button starts on its resting fill.");
                yield return null;
                Assert.That(probe.targetGraphic.canvasRenderer.GetColor(), Is.EqualTo(probeResting),
                    "No fade from Unity's white default overwrites the resting fill.");
                yield return null;
                Assert.That(probe.targetGraphic.canvasRenderer.GetColor(), Is.EqualTo(probeResting));
                UnityEngine.Object.Destroy(probe.gameObject);
                // Let the focus and disabled tints finish so the frames show
                // the table as a player sees it.
                float tintsSettle = Time.realtimeSinceStartup + 0.15f;
                while (Time.realtimeSinceStartup < tintsSettle)
                    yield return Frames(host, 1);
                CaptureFrames(town.World, table.Panel.GetComponentInParent<Canvas>(), "m09-table-at-quay",
                    table.LayoutForViewportAspect);

                // Leaving from the pause over the table writes nothing.
                var beforeExit = new Dictionary<string, int>(values);
                int writesBeforeExit = written.Count;
                Assert.That(host.OpenPause(), Is.True);
                yield return null;
                Button leave = root.GetComponentsInChildren<Canvas>()
                    .Single(c => c.name == "Story pause canvas")
                    .GetComponentsInChildren<Button>(true)
                    .Single(b => b.name == "Story pause return");
                leave.onClick.Invoke();
                Assert.That(exits, Is.Zero, "The first press asks to confirm.");
                yield return null;
                leave.onClick.Invoke();
                Assert.That(exits, Is.EqualTo(1));
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(town.IsDisposed, Is.True);
                Assert.That(written.Count, Is.EqualTo(writesBeforeExit), "Exit writes nothing.");
                Assert.That(values, Is.EquivalentTo(beforeExit));
                Assert.That(read(M09BerthTableFacts.ConfirmedKey), Is.Zero);
                Assert.That(written.Distinct(), Is.EquivalentTo(new[]
                {
                    M08WorkshopDepositFacts.CompletedKey,
                    M08CourtyardDinnerFacts.NameAdviceKey,
                    M08DockTruthFacts.ConfirmedKey, M08DockTruthFacts.ShenRelationResponseKey,
                    M08FirstWorldNoticeFacts.ShenDivisionKey, M08FirstWorldNoticeFacts.ConfirmedKey,
                    M09SecondWorldNoticeFacts.ConfirmedArrivalKey,
                }), "Only the workshop, supper answer, dock-truth and notice facts (with Shen Li's division) were written.");

                // The next Continue starts on the day quay, walking to Qi Que.
                Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => exits++, out again), Is.True);
                yield return Frames(again, 1);
                Assert.That(again.ActiveNightTown, Is.Not.Null);
                Assert.That(again.ActiveNightTown.IsWalking, Is.True);
                Assert.That(again.ActiveNightTown.IsAfterNotice, Is.True);
                Assert.That(again.ActiveNightTown.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(again.ActiveNightTown.AtSecondBatchTable, Is.False);
                Assert.That(again.ActiveNightTown.ShenLiOnQuay, Is.False, "She has had her say.");
            }
            finally
            {
                again?.Dispose();
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
                UnityEngine.Object.Destroy(root);
            }
        }

        private static IEnumerator RunShipwrightFeeLoop(bool removeShipwrightArt = false)
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var root = new GameObject("M09 shipwright fee loop");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
                var events = RpgInputAdapter.EnsureEventSystem(root.transform);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
                values[M08FirstWorldNoticeFacts.ConfirmedKey] = 1;
                values[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.SplitPaths;
                Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
                int feeWrites = 0;
                Action<string, int> write = (key, value) =>
                {
                    values[key] = value;
                    if (key == M09BerthTableFacts.ShipwrightFeePaidInWorldKey && value == 1)
                        feeWrites++;
                };
                int exits = 0;

                Assert.That(ReturnStoryResume.Evaluate(read), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => exits++, out host), Is.True);
                yield return Frames(host, 2);

                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.IsAfterNotice, Is.True);
                Assert.That(town.GoalKey, Is.EqualTo(M08LinchaoNightTown.ShipwrightGoalKey));
                string suffix = removeShipwrightArt ? "-no-shipwright-art" : string.Empty;
                if (removeShipwrightArt)
                {
                    Assert.That(town.World.RemoveResident(M08LinchaoNightTown.ShipwrightKey), Is.True);
                    town.RefreshSpots();
                    Assert.That(town.World.HasResidentAt(M08LinchaoNightTown.ShipwrightKey), Is.False);
                }
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.QiQueSpot), Is.False,
                    "The split route must settle the shipwright quote before Qi Que.");
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.ShipwrightSpot), Is.True);
                yield return Frames(host, 1);
                yield return PressAndWait(host, gamepad, GamepadButton.South,
                    () => host.ActiveShipwrightFeeCard != null);

                M08NightTownCardView feeCard = host.ActiveShipwrightFeeCard;
                Assert.That(feeCard, Is.Not.Null);
                CaptureFrames(town.World, feeCard.Canvas, "m09-shipwright-fee-card" + suffix,
                    feeCard.LayoutForViewportAspect);
                CaptureShortShipwrightPanel(feeCard.Canvas, feeCard.Panel, feeCard.Body,
                    feeCard.LayoutForViewportAspect, "m09-fee-quote-short" + suffix,
                    true, feeCard.ContinueButton);
                Assert.That(feeWrites, Is.Zero, "Opening the quote must not pay it.");
                Assert.That(events.currentInputModule, Is.TypeOf<InputSystemUIInputModule>());
                Assert.That(events.currentSelectedGameObject, Is.SameAs(feeCard.ContinueButton.gameObject),
                    "The quote has to focus its own Continue button, without manual selection.");
                yield return PressAndWait(host, gamepad, GamepadButton.South,
                    () => host.ActiveShipwrightFeeCard == null && town.ShipwrightFeePaidInWorld);
                yield return Frames(host, 2);
                Assert.That(host.ActiveShipwrightFeeCard, Is.Null);
                Assert.That(town.ShipwrightFeePaidInWorld, Is.True);
                Assert.That(feeWrites, Is.EqualTo(1), "One fresh Submit writes exactly one receipt.");
                Assert.That(town.IsWalking, Is.True);

                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.QiQueSpot), Is.True);
                yield return Frames(host, 1);
                yield return PressAndWait(host, gamepad, GamepadButton.South,
                    () => host.ActiveCampaignEntry.MidgameHub.ActiveBerthTableHost?.ActiveView != null);
                M09BerthTableView table = host.ActiveCampaignEntry.MidgameHub.ActiveBerthTableHost.ActiveView;
                Assert.That(table, Is.Not.Null);
                Assert.That(table.ShipwrightButton.interactable, Is.True);
                Assert.That(feeWrites, Is.EqualTo(1), "Opening the paid table must not write the fee again.");
                float settle = Time.realtimeSinceStartup + 0.15f;
                while (Time.realtimeSinceStartup < settle)
                    yield return Frames(host, 1);
                CaptureFrames(town.World, table.Panel.GetComponentInParent<Canvas>(),
                    "m09-table-shipwright-paid" + suffix, table.LayoutForViewportAspect);
                CaptureShortShipwrightPanel(table.Panel.GetComponentInParent<Canvas>(), table.Panel,
                    table.Summary, table.LayoutForViewportAspect, "m09-fee-paid-short" + suffix,
                    false, table.HanQiaoButton, table.ShipwrightButton, table.QiQueButton, table.SettleButton);
                Assert.That(feeWrites, Is.EqualTo(1), "Readjusting the paid screen is not a second charge.");
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
                UnityEngine.Object.Destroy(root);
            }
        }

        // Use the actual story Canvas on the existing isolated evidence camera.
        // This pins the short-screen UI without depending on the world camera.
        private static void CaptureShortShipwrightPanel(Canvas canvas, RectTransform panel, Text body,
            Action<float> layout, string stage, bool checkQuoteTapTarget, params Button[] buttons)
        {
            const int width = 320, height = 568;
            string previous = RpgUiLocalization.Language;
            var corners = new Vector3[4];
            void Contained(RectTransform child, RectTransform parent)
            {
                child.GetWorldCorners(corners);
                foreach (Vector3 corner in corners)
                {
                    Vector3 point = parent.InverseTransformPoint(corner);
                    Assert.That(point.x, Is.InRange(parent.rect.xMin - 1f, parent.rect.xMax + 1f), child.name);
                    Assert.That(point.y, Is.InRange(parent.rect.yMin - 1f, parent.rect.yMax + 1f), child.name);
                }
            }
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    layout((float)width / height);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(body.text, Is.Not.Empty, stage);
                    Assert.That(body.preferredHeight, Is.LessThanOrEqualTo(body.rectTransform.rect.height + 0.5f),
                        stage + " must not drop a line.");
                    Contained(body.rectTransform, panel);
                    foreach (Button button in buttons)
                    {
                        Assert.That(button.gameObject.activeInHierarchy, Is.True, button.name);
                        Text label = button.GetComponentInChildren<Text>(true);
                        Assert.That(label, Is.Not.Null, button.name);
                        Assert.That(label.text, Is.Not.Empty, button.name);
                        RectTransform target = (RectTransform)button.transform;
                        Contained(target, panel);
                        if (checkQuoteTapTarget)
                        {
                            Assert.That(target.rect.height, Is.GreaterThanOrEqualTo(132f),
                                "The 320-wide portrait quote button must be at least 44 pixels tall.");
                            target.GetWorldCorners(corners);
                            float targetTop = panel.InverseTransformPoint(corners[1]).y;
                            body.rectTransform.GetWorldCorners(corners);
                            float bodyBottom = panel.InverseTransformPoint(corners[0]).y;
                            Assert.That(targetTop, Is.LessThan(bodyBottom), "The quote button overlaps the text box.");
                        }
                    }
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, stage + "-" + suffix + "-320x568", width, height);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                layout((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                Canvas.ForceUpdateCanvases();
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

        // The town changes time behind the transition curtain: until it has
        // shut the old time still shows, and while it plays a held stick
        // moves no one.
        private static IEnumerator WaitOutCurtain(M06MineCampSceneHost host, M08LinchaoNightTown town,
            InputTestFixture input, Gamepad gamepad, LinchaoTimeOfDay before)
        {
            RpgSceneTransitionCurtainDirector director = RpgSceneTransitionCurtainDirector.Instance;
            Assert.That(director, Is.Not.Null, "Play mode has the scene transition curtain.");
            Assert.That(town.IsInCurtain, Is.True, "The time change plays behind the curtain.");
            Assert.That(town.IsWalking, Is.False);
            Vector2 standing = town.Walk.WalkerPosition;
            input.Set(gamepad.leftStick, Vector2.right);
            // Generous for a slow editor: both sides count at most 50 ms a frame.
            float deadline = Time.realtimeSinceStartup + 10f;
            int timeChanges = 0;
            LinchaoTimeOfDay lastTime = before;
            while (town.IsInCurtain && Time.realtimeSinceStartup < deadline)
            {
                if (director.Phase == TransitionCurtainPhase.Closing)
                    Assert.That(town.World.TimeOfDay, Is.EqualTo(before), "The town changes only once shut.");

                if (town.World.TimeOfDay != lastTime)
                {
                    timeChanges++;
                    lastTime = town.World.TimeOfDay;
                    Assert.That(director.IsCanvasActive, Is.True, "The first new town frame is hidden.");
                    Assert.That(director.ClosedProgress, Is.GreaterThanOrEqualTo(0.98f),
                        "The time changes before the closed curtain reveals the town.");
                    Canvas curtain = director.CurtainCanvas;
                    Assert.That(curtain, Is.Not.Null);
                    string stage = before == LinchaoTimeOfDay.Day ? "nightfall" : "daybreak";
                    string landscapeFrame = "m08-town-" + stage + "-time-swap-960x540";
                    RpgFrameCapture.CaptureWorldWithCanvas(town.World, curtain, landscapeFrame, 960, 540);
                    AssertCurtainTrimVisible(landscapeFrame, 960, 540);
                    string portraitFrame = "m08-town-" + stage + "-time-swap-320x800";
                    RpgFrameCapture.CaptureWorldWithNativePixelCrop(town.World,
                        portraitFrame, 320, 800, overlayCanvas: curtain);
                    AssertCurtainTrimVisible(portraitFrame, 320, 800);
                }

                yield return Frames(host, 1);
            }
            input.Set(gamepad.leftStick, Vector2.zero);
            Assert.That(town.IsInCurtain, Is.False, "The curtain opens and gives the walk back.");
            Assert.That(timeChanges, Is.EqualTo(1), "Observe a single time change during the curtain.");
            Assert.That(director.IsCanvasActive, Is.False, "The curtain hides before returning input.");
            Assert.That(town.Walk.WalkerPosition, Is.EqualTo(standing), "Input is blocked under the curtain.");
            Assert.That(town.World.TimeOfDay, Is.Not.EqualTo(before));
        }

        private static void AssertCurtainTrimVisible(string stage, int width, int height)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            string framePath = Path.Combine("artifacts/p0/story", stage + ".png");
            var frame = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                Assert.That(frame.LoadImage(File.ReadAllBytes(framePath)), Is.True, stage);
                Assert.That(frame.width, Is.EqualTo(width), stage);
                Assert.That(frame.height, Is.EqualTo(height), stage);
                Color32[] pixels = frame.GetPixels32();
                bool hasBothWingsOnSameRow = false;
                const int trimSearchRadius = 20;
                int half = height / 2;
                int edge = width == 320 ? 10 : 20;
                int crestHalfWidth = width == 320 ? 10 : 20;
                int minPerWing = Mathf.CeilToInt((width / 2 - edge - crestHalfWidth - 1) * 0.90f);
                for (int y = half - trimSearchRadius; y <= half + trimSearchRadius; y++)
                {
                    int left = 0, right = 0;
                    for (int x = edge; x < width - edge; x++)
                    {
                        if (Mathf.Abs(x - width / 2) <= crestHalfWidth)
                            continue; // The crest alone is not evidence of a visible trim.
                        Color32 c = pixels[y * frame.width + x];
                        if (c.b < 130 || c.g < 100 || c.b - c.r <= 60)
                            continue;
                        if (x < width / 2)
                            left++;
                        else
                            right++;
                    }
                    if (left >= minPerWing && right >= minPerWing)
                    {
                        hasBothWingsOnSameRow = true;
                        break;
                    }
                }
                Assert.That(hasBothWingsOnSameRow, Is.True,
                    stage + ": TideMist trim must span both wings outside the crest on the same row.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(frame);
            }
        }

        // A fresh press on its own frame, then release, until done or two seconds pass.
        private static IEnumerator PressAndWait(M06MineCampSceneHost host, Gamepad gamepad, GamepadButton button,
            Func<bool> done)
        {
            yield return Frames(host, 1);
            InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(button));
            float deadline = Time.realtimeSinceStartup + 2f;
            do
            {
                yield return Frames(host, 1);
            } while (!done() && Time.realtimeSinceStartup < deadline);
            InputSystem.QueueStateEvent(gamepad, new GamepadState());
            yield return null;
        }

        private static IEnumerator PressKeyAndWait(M06MineCampSceneHost host, Keyboard keyboard, Key key,
            Func<bool> done)
        {
            yield return Frames(host, 1);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            float deadline = Time.realtimeSinceStartup + 2f;
            do
            {
                yield return Frames(host, 1);
            } while (!done() && Time.realtimeSinceStartup < deadline);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        // Read the pager to its last page, wait for the held choice to fade
        // in, then press it: the clicks a player makes, without timing guesses.
        private static IEnumerator ClickWhenReady(M06MineCampSceneHost host, RpgDialoguePager pager,
            Func<Button> button)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                Button target = button();
                if (pager != null)
                {
                    pager.RevealPage();
                    if (pager.HasMorePages)
                    {
                        pager.NextButton.onClick.Invoke();
                        yield return Frames(host, 1);
                        continue;
                    }
                }
                if (target != null && target.IsActive() && target.IsInteractable())
                    break;
                yield return Frames(host, 1);
            }
            Button ready = button();
            Assert.That(ready != null && ready.IsActive() && ready.IsInteractable(), Is.True,
                "The choice " + (ready != null ? ready.name : "(none)") + " never became pressable.");
            ready.onClick.Invoke();
            yield return Frames(host, 1);
        }

        private static void AssertBerthOffersKeepContrastBeforeTheirFirstTint(M09BerthTableView table)
        {
            foreach (Button choice in new[]
            {
                table.HanQiaoButton, table.ShipwrightButton,
                table.QiQueButton, table.ReconcileButton, table.SettleButton
            })
            {
                Assert.That(choice.gameObject.activeInHierarchy, Is.True, choice.name);
                var block = choice.colors;
                float focus = Luminance(choice.image.color * block.selectedColor * block.colorMultiplier);
                float resting = Luminance(choice.image.color * block.normalColor * block.colorMultiplier);
                Assert.That(focus, Is.GreaterThan(resting + 0.02f),
                    choice.name + " must keep its selected state distinguishable from resting.");
                Color ink = choice.GetComponentInChildren<Text>().color;
                // Color.white also represents the untinted moment that made
                // the first real quay frame pale even when normalColor was dark.
                foreach (Color tint in new[]
                {
                    Color.white, block.normalColor, block.highlightedColor, block.selectedColor,
                    block.pressedColor, block.disabledColor, choice.image.canvasRenderer.GetColor()
                })
                {
                    float contrast = (Luminance(ink) + 0.05f) /
                        (Luminance(choice.image.color * tint * block.colorMultiplier) + 0.05f);
                    Assert.That(contrast, Is.GreaterThanOrEqualTo(4.5f),
                        choice.name + " leaves offer text readable in the live quay.");
                }
            }
        }

        private static float Luminance(Color srgb)
        {
            Color rgb = srgb.linear;
            return 0.2126f * rgb.r + 0.7152f * rgb.g + 0.0722f * rgb.b;
        }

        private static bool TryReadVisibleObjective(Canvas canvas, string expected)
        {
            return canvas.GetComponentsInChildren<Text>()
                .Any(label => label.isActiveAndEnabled && label.text == expected);
        }

        // Capture both languages at 16:9 and phone portrait, then restore screen layout.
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
