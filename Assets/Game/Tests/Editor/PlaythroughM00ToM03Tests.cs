using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Plays from the memorial square (M00) to the end of Lu Jun's camp (M03)
    /// with a gamepad only, the way a player does: the walker is steered with
    /// the left stick along routes the scene's own walkability allows (it is
    /// never placed), and every dialogue, choice and continue is answered with
    /// A on whatever has focus. It enters M00 the way Whitewater does after the
    /// third bell. A frame "playthrough-m00-m03-*" is captured each time the
    /// screen turns to a new walk or panel; the run fails with what is on
    /// screen and what has focus when the player could not get on.
    /// </summary>
    /// <summary>What one playthrough run does differently.</summary>
    internal sealed class PlaythroughRun
    {
        /// <summary>Frame name prefix.</summary>
        public string Prefix = "playthrough-m00-m03";
        /// <summary>Take the side trips the cards offer (default: the main road).</summary>
        public bool SideTrips;
        /// <summary>Walk large maps (the wharf, roads, the harbor, the mine).</summary>
        public bool LargeMaps;
        /// <summary>When the run is over; null ends at Lu Jun's camp.</summary>
        public Func<bool> Done;
        public string DoneName = "M03";
        public float Seconds = 900f;
        /// <summary>Once, when the player first walks Red Salt harbor: pause,
        /// return to the title, and continue the story from there.</summary>
        public bool ReloadAtRedSalt;
        public bool Reloaded;
    }

    public sealed class PlaythroughM00ToM03Tests
    {
        private const float StallSeconds = 45f;

        [UnityTest]
        [Timeout(1500000)]
        public IEnumerator AControllerPlayerWalksFromTheMemorialToTheEndOfLuJunsCamp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return Play(new PlaythroughRun());
            yield return new ExitPlayMode();
        }

        internal static IEnumerator Play(PlaythroughRun run)
        {
            InputTestFixture input = new InputTestFixture();
            input.Setup();
            string language = RpgUiLocalization.Language;
            float typing = RpgDialoguePager.CharactersPerSecond;
            M00MemorialSquare memorial = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Gamepad pad = InputSystem.AddDevice<Gamepad>();
                var pilot = new RpgPlayPilot(input, pad);
                EditorSceneManager.LoadSceneInPlayMode("Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                RpgTitleEntrance entry = null;
                float deadline = Time.realtimeSinceStartup + 10f;
                while (entry == null && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    entry = Object.FindFirstObjectByType<RpgTitleEntrance>();
                }
                Assert.That(entry, Is.Not.Null);
                FieldInfo currentPrelude = typeof(RpgTitleEntrance).GetField("currentPrelude",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo thirdBell = typeof(WhitewaterPrelude).GetField("thirdBellStarted",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                entry.OpenPrelude();
                yield return null;
                var prelude = (WhitewaterPrelude)currentPrelude.GetValue(entry);
                thirdBell.SetValue(prelude, true);
                prelude.Close();
                yield return null;
                memorial = entry.CurrentMemorialSquare;
                Assert.That(memorial, Is.Not.Null);
                RpgDialoguePager.CharactersPerSecond = 0f;
                yield return null;

                yield return PlayMemorial(memorial, pilot);
                yield return PlayContinuation(entry, memorial, pilot, run);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = typing;
                RpgUiLocalization.SetLanguage(language);
                if (memorial != null)
                    memorial.Close();
                // A story continued from the title outlives the memorial.
                foreach (ReturnOpeningContinuation story in
                         Object.FindObjectsByType<ReturnOpeningContinuation>(FindObjectsSortMode.None))
                    Object.Destroy(story.gameObject);
                Time.timeScale = 1f;
                input.TearDown();
            }
        }

        private static IEnumerator PlayMemorial(M00MemorialSquare memorial, RpgPlayPilot pilot)
        {
            FieldInfo townField = typeof(M00MemorialSquare).GetField("townWorld",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var town = townField?.GetValue(memorial) as RpgStageWorld;
            Rect bounds = town != null && town.Map != null
                ? RpgPlayPilot.StageBounds(town) : Rect.MinMaxRect(-430f, -42f, 430f, 42f);
            float step = town != null && town.Map != null ? RpgPlayPilot.StageStep(town) : 8f;
            Canvas canvas = memorial.GetComponentInChildren<Canvas>();
            int capture = 0;
            int lastPhase = -1;
            float end = Time.realtimeSinceStartup + 240f;
            float lastChange = Time.realtimeSinceStartup;
            while (memorial.Phase < 6)
            {
                Assert.That(Time.realtimeSinceStartup < end, Is.True, "M00 did not finish.\n" + pilot.Log);
                int phase = memorial.Phase;
                if (phase != lastPhase)
                {
                    lastPhase = phase;
                    lastChange = Time.realtimeSinceStartup;
                    pilot.Log.AppendLine("M00 phase " + phase + ": " + RpgPlayPilot.Flat(memorial.CurrentNarration) +
                        " / " + RpgPlayPilot.Flat(memorial.CurrentInstructions));
                    if (canvas != null)
                        Capture(canvas,
                            "playthrough-m00-m03-" + (capture++).ToString("00") + "-m00-phase-" + phase);
                }
                if (Time.realtimeSinceStartup - lastChange > StallSeconds)
                    Assert.Fail("M00 stalled at phase " + phase + ". Focus: " + RpgPlayPilot.Selected() +
                        "\n" + RpgPlayPilot.ScreenText() + "\n" + pilot.Log);

                float x = phase == 0 ? 70f : phase == 2 ? 210f : phase == 3 ? -45f : float.NaN;
                bool ready = phase == 0 ? memorial.CanInspectStatue
                    : phase == 2 ? memorial.CanInspectOldWoman
                    : phase == 3 && memorial.CanPromptChild;
                if (!float.IsNaN(x) && !ready)
                {
                    bool near = Mathf.Abs(memorial.WalkerPosition.x - x) <= 30f &&
                        memorial.WalkerPosition.y >= -10f && memorial.WalkerPosition.y <= 24f;
                    if (!near)
                    {
                        yield return pilot.WalkTo("M00 phase " + phase, () => memorial.WalkerPosition,
                            memorial.CanStandAt, bounds, step, new Vector2(x, 6f),
                            () => Mathf.Abs(memorial.WalkerPosition.x - x) <= 30f &&
                                memorial.WalkerPosition.y >= -10f && memorial.WalkerPosition.y <= 24f);
                        if (pilot.Problem != null)
                        {
                            if (canvas != null)
                                Capture(canvas, "playthrough-m00-m03-stuck-m00");
                            Assert.Fail(pilot.Problem + "\n" + pilot.Log);
                        }
                        continue;
                    }
                    // Near the stage the child needs a moment to forget the line.
                    yield return null;
                    continue;
                }
                yield return pilot.TapA();
                yield return Wait(0.3f);
            }
        }

        private static IEnumerator PlayContinuation(RpgTitleEntrance entry, M00MemorialSquare memorial,
            RpgPlayPilot pilot, PlaythroughRun run)
        {
            ReturnOpeningContinuation opening = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (opening == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                opening = memorial.GetComponent<ReturnOpeningContinuation>();
            }
            Assert.That(opening, Is.Not.Null, "The roll call hands on to the opening chapters.");

            var visited = new Dictionary<RpgStageWalk, HashSet<string>>();
            string lastScreen = null;
            string lastPage = null;
            int samePresses = 0;
            float lastChange = Time.realtimeSinceStartup;
            float end = Time.realtimeSinceStartup + run.Seconds;
            var mapVisits = new Dictionary<RpgLargeMapExplorerController, HashSet<string>>();
            var mapRounds = new Dictionary<RpgLargeMapExplorerController, int>();
            var movers = new Dictionary<RpgLargeMapExplorerController, bool>();
            var surveyVisits = new Dictionary<string, int>();
            int capture = 20;
            bool sawLuJun = false;
            bool onLostScreen = false;
            int warehouseLosses = 0;
            bool letThemGo = false;
            while (true)
            {
                if (run.Done != null && run.Done())
                    break;
                if (opening == null)
                    Assert.Fail("The story closed before " + run.DoneName + " ended.\n" + pilot.Log);
                if (run.Done == null)
                {
                    if (opening.ActiveLuJun != null)
                        sawLuJun = true;
                    if (sawLuJun && opening.ActiveLuJun == null &&
                        (opening.ActiveXiaodouFarewell != null || opening.ActiveQiQueCup != null))
                        break;
                }
                Assert.That(Time.realtimeSinceStartup < end, Is.True,
                    "The run did not reach the end of " + run.DoneName + " in " + run.Seconds + " s.\n" + pilot.Log);

                if (run.ReloadAtRedSalt && !run.Reloaded && opening.ActiveRedSaltHarbor != null &&
                    !RpgPlayPilot.FocusOnScreen() && RpgPlayPilot.ActiveStageWalk() == null)
                {
                    yield return Wait(1f);
                    yield return ReloadFromTitle(entry, pilot, run);
                    opening = entry.CurrentResume;
                    Assert.That(opening, Is.Not.Null, "Continue on the title picks the story up again.\n" + pilot.Log);
                    lastChange = Time.realtimeSinceStartup;
                    continue;
                }

                RpgStageWalk walk = RpgPlayPilot.ActiveStageWalk();
                RpgLargeMapExplorerController explorer = walk == null && run.LargeMaps &&
                    !RpgPlayPilot.FocusOnScreen() ? RpgPlayPilot.FindExplorer(MapRoots(opening)) : null;
                RpgMapExplorationHost survey = walk == null && run.LargeMaps &&
                    !RpgPlayPilot.FocusOnScreen() ? RpgPlayPilot.FindSurveyHost(MapRoots(opening)) : null;
                if (survey != null && explorer != null)
                {
                    // Two walkers are held: the stick moves only one of them.
                    if (!movers.TryGetValue(explorer, out bool explorerMoves))
                    {
                        Vector2 e0 = explorer.Position, s0 = survey.PlayerPosition;
                        yield return pilot.Push(Vector2.right);
                        float e1 = (explorer.Position - e0).sqrMagnitude, s1 = (survey.PlayerPosition - s0).sqrMagnitude;
                        if (e1 < 0.01f && s1 < 0.01f)
                        {
                            e0 = explorer.Position; s0 = survey.PlayerPosition;
                            yield return pilot.Push(Vector2.left);
                            e1 = (explorer.Position - e0).sqrMagnitude; s1 = (survey.PlayerPosition - s0).sqrMagnitude;
                        }
                        explorerMoves = e1 > s1;
                        movers[explorer] = explorerMoves;
                        pilot.Log.AppendLine("  two walkers: the stick moves the " +
                            (explorerMoves ? "map explorer" : "harbor survey"));
                    }
                    if (explorerMoves) survey = null; else explorer = null;
                }
                string screen = walk != null
                    ? "walk " + walk.name + " | " + walk.ObjectiveText
                    : survey != null
                        ? "survey " + (RpgPlayPilot.SurveyGoal(survey, out RpgWayfindingReading guide)
                            ? guide.TargetId + " " + guide.TitleZh : "(no guide)")
                    : explorer != null
                        ? "map " + string.Join(",", RpgPlayPilot.TriggerIds(explorer))
                        : "ui " + RpgPlayPilot.Selected();
                // A menu of questions answers in place: the text changes, the
                // focus does not. Count that as progress too.
                string page = screen + "\n" + RpgPlayPilot.ScreenText(12);
                if (page != lastPage)
                {
                    lastPage = page;
                    samePresses = 0;
                    lastChange = Time.realtimeSinceStartup;
                }
                if (screen != lastScreen)
                {
                    lastScreen = screen;
                    lastChange = Time.realtimeSinceStartup;
                    pilot.Log.AppendLine(screen);
                    Canvas canvas = walk != null ? walk.GetComponentInChildren<Canvas>() : RpgPlayPilot.FocusedCanvas();
                    if (canvas == null)
                        canvas = TopCanvas();
                    if (canvas != null)
                        Capture(canvas,
                            run.Prefix + "-" + (capture++).ToString("000") + "-" + Slug(screen));
                }
                else if (Time.realtimeSinceStartup - lastChange > StallSeconds)
                {
                    Canvas canvas = RpgPlayPilot.FocusedCanvas() ?? TopCanvas();
                    if (canvas != null)
                        Capture(canvas, run.Prefix + "-stalled");
                    Assert.Fail("The player could not get on for " + StallSeconds + " s.\nScreen: " + screen +
                        "\nFocus: " + RpgPlayPilot.Selected() + "\n" + RpgPlayPilot.ScreenText(10) + "\n" + pilot.Log);
                }

                if (walk != null)
                {
                    string spot = null;
                    if (walk.IsSpotWalk)
                    {
                        if (!visited.TryGetValue(walk, out HashSet<string> seen))
                            visited[walk] = seen = new HashSet<string>();
                        foreach (string key in RpgPlayPilot.SpotKeys(walk))
                            if (!seen.Contains(key))
                            {
                                spot = key;
                                break;
                            }
                        if (spot == null)
                        {
                            seen.Clear();
                            yield return pilot.TapA();
                            continue;
                        }
                        seen.Add(spot);
                        pilot.Log.AppendLine("  walk to spot " + spot);
                    }
                    yield return pilot.WalkStage(walk, spot);
                    if (pilot.Problem != null)
                    {
                        Capture(walk.GetComponentInChildren<Canvas>(),
                            run.Prefix + "-stuck");
                        Assert.Fail(pilot.Problem + "\nObjective: " + walk.ObjectiveText + "\n" + pilot.Log);
                    }
                    yield return Wait(0.3f);
                    continue;
                }

                if (survey != null)
                {
                    // The landing prompt names the bollard to go to, as a
                    // player reads it; the guide alone points at the berth.
                    string shown = RpgPlayPilot.ScreenText(20);
                    Vector2Int? post = shown.Contains(RpgUiLocalization.Get("m05.harbor_survey.mooring.bow_drifting"))
                        ? RpgMapLayout.WestPost
                        : shown.Contains(RpgUiLocalization.Get("m05.harbor_survey.mooring.bow_secured"))
                            ? RpgMapLayout.EastPost : (Vector2Int?)null;
                    if (post.HasValue)
                    {
                        string postKey = post.Value == RpgMapLayout.WestPost ? "west post" : "east post";
                        surveyVisits.TryGetValue(postKey, out int postVisits);
                        surveyVisits[postKey] = ++postVisits;
                        if (postVisits > 3)
                            Assert.Fail("Walking to the " + postKey + " the prompt names did not moor the tender.\n" +
                                RpgPlayPilot.ScreenText(10) + "\n" + pilot.Log);
                        pilot.Log.AppendLine("  the prompt names the " + postKey);
                        // Stand beside the bollard (its own tile is not walkable).
                        yield return pilot.WalkSurvey(survey, post.Value + Vector2Int.up, postKey);
                        if (pilot.Problem != null)
                            Assert.Fail(pilot.Problem + "\n" + RpgPlayPilot.ScreenText(8) + "\n" + pilot.Log);
                        lastChange = Time.realtimeSinceStartup;
                        yield return Wait(0.4f);
                        continue;
                    }
                    if (!RpgPlayPilot.SurveyGoal(survey, out RpgWayfindingReading target))
                    {
                        pilot.Log.AppendLine("  survey: no guide on the HUD; A");
                        yield return pilot.TapA();
                        yield return Wait(0.4f);
                        continue;
                    }
                    surveyVisits.TryGetValue(target.TargetId, out int visits);
                    surveyVisits[target.TargetId] = ++visits;
                    if (visits > 3)
                    {
                        Capture(TopCanvas(), run.Prefix + "-survey-stuck");
                        Assert.Fail("Following the harbor guide to " + target.TitleZh + " three times did not lead on.\n" +
                            RpgPlayPilot.ScreenText(10) + "\n" + pilot.Log);
                    }
                    pilot.Log.AppendLine("  follow the guide to " + target.TargetId + " " + target.TitleZh);
                    yield return pilot.WalkSurvey(survey, target);
                    if (pilot.Problem != null)
                    {
                        Capture(TopCanvas(), run.Prefix + "-survey-blocked");
                        Assert.Fail(pilot.Problem + "\n" + RpgPlayPilot.ScreenText(8) + "\n" + pilot.Log);
                    }
                    lastChange = Time.realtimeSinceStartup;
                    yield return Wait(0.4f);
                    continue;
                }

                if (explorer != null)
                {
                    if (!mapVisits.TryGetValue(explorer, out HashSet<string> done))
                        mapVisits[explorer] = done = new HashSet<string>();
                    string target = RpgPlayPilot.TriggerIds(explorer).FirstOrDefault(id => !done.Contains(id));
                    if (target == null)
                    {
                        // Every point has been tried: A away from them (on most
                        // roads that leaves; on the rest the first A arms Return
                        // and the second leaves).
                        mapRounds.TryGetValue(explorer, out int rounds);
                        mapRounds[explorer] = ++rounds;
                        if (rounds > 3)
                        {
                            Canvas canvas = TopCanvas();
                            if (canvas != null)
                                Capture(canvas, run.Prefix + "-map-stuck");
                            Assert.Fail("Visiting every point on this map three times did not lead on.\n" +
                                screen + "\n" + RpgPlayPilot.ScreenText(10) + "\n" + pilot.Log);
                        }
                        done.Clear();
                        pilot.Log.AppendLine("  map: A away from the points (round " + rounds + ")");
                        yield return pilot.TapA();
                        yield return Wait(0.3f);
                        yield return pilot.TapA();
                        yield return Wait(0.5f);
                        continue;
                    }
                    done.Add(target);
                    pilot.Log.AppendLine("  walk to point " + target);
                    yield return pilot.WalkMap(explorer, target);
                    if (pilot.Problem != null)
                    {
                        Canvas canvas = TopCanvas();
                        if (canvas != null)
                            Capture(canvas, run.Prefix + "-map-blocked");
                        Assert.Fail(pilot.Problem + "\n" + RpgPlayPilot.ScreenText(8) + "\n" + pilot.Log);
                    }
                    lastChange = Time.realtimeSinceStartup;
                    yield return Wait(0.4f);
                    continue;
                }

                // The M02 warehouse fight, played like a player who just
                // presses A: it loses, retries once, loses again, then lets
                // the thieves go. Both must lead on.
                string lostLine = RpgUiLocalization.Get("m02.warehouse_fight.lost");
                bool lostShown = RpgPlayPilot.ScreenText(60).Contains(lostLine);
                if (lostShown && !onLostScreen)
                {
                    onLostScreen = true;
                    warehouseLosses++;
                    Canvas lostCanvas = RpgPlayPilot.FocusedCanvas();
                    if (lostCanvas != null)
                        Capture(lostCanvas,
                            "playthrough-m00-m03-warehouse-lost-" + warehouseLosses);
                    if (warehouseLosses == 1)
                    {
                        pilot.Log.AppendLine("  warehouse fight lost: retry");
                        yield return pilot.TapA();
                    }
                    else
                    {
                        pilot.Log.AppendLine("  warehouse fight lost again: let them go");
                        // The two answers sit side by side on a wide screen
                        // and one above the other on a tall one.
                        yield return pilot.TapDown();
                        if (!RpgPlayPilot.Selected().StartsWith("Skirmish command 1"))
                            yield return pilot.TapRight();
                        Assert.That(RpgPlayPilot.Selected().StartsWith("Skirmish command 1"), Is.True,
                            "The d-pad reaches 让他们走. Focus: " + RpgPlayPilot.Selected());
                        yield return pilot.TapA();
                        letThemGo = true;
                    }
                    yield return Wait(0.5f);
                    continue;
                }
                if (!lostShown)
                    onLostScreen = false;

                // This round plays the main road: where a card offers a side
                // trip, take the option that goes on (side trips get their own
                // round). Moving focus there stands for the d-pad.
                Button mainRoad = run.SideTrips ? null : MainRoadChoice();
                if (mainRoad != null && EventSystem.current != null &&
                    EventSystem.current.currentSelectedGameObject != mainRoad.gameObject)
                {
                    pilot.Log.AppendLine("  pick the main road: " + RpgPlayPilot.Flat(
                        mainRoad.GetComponentInChildren<Text>().text));
                    EventSystem.current.SetSelectedGameObject(mainRoad.gameObject);
                    yield return null;
                }
                // Pressing A twice on the same answer changed nothing: like a
                // player, move down to the next option.
                if (++samePresses > 2)
                {
                    samePresses = 0;
                    pilot.Log.AppendLine("  d-pad down");
                    yield return pilot.TapDown();
                }
                else
                {
                    yield return pilot.TapA();
                }
                yield return Wait(0.3f);
            }
            pilot.Log.AppendLine(run.DoneName + " finished. Warehouse fight lost " + warehouseLosses +
                " time(s); let them go: " + letThemGo);
            Assert.That(warehouseLosses == 0 || letThemGo, Is.True,
                "After losing the warehouse fight the player let the thieves go and the story went on.");
            Debug.Log("PLAYTHROUGH " + run.Prefix + "\n" + pilot.Log);
        }

        // Everything that may hold the walker of a large map now on screen.
        private static IEnumerable<object> MapRoots(ReturnOpeningContinuation opening)
        {
            if (opening != null)
                foreach (PropertyInfo property in typeof(ReturnOpeningContinuation).GetProperties(
                             BindingFlags.Instance | BindingFlags.Public))
                {
                    if (!property.Name.StartsWith("Active") || property.GetIndexParameters().Length > 0 ||
                        property.PropertyType.IsValueType)
                        continue;
                    object value = property.GetValue(opening);
                    if (value != null)
                        yield return value;
                }
            foreach (RpgMapPlayModeController map in Object.FindObjectsByType<RpgMapPlayModeController>(
                         FindObjectsSortMode.None))
                if (map.isActiveAndEnabled)
                    yield return map;
        }

        // A frame is evidence, not the test: a blank capture must not hide
        // why the player got stuck.
        private static void Capture(Canvas canvas, string name)
        {
            if (canvas == null)
                return;
            try
            {
                RpgFrameCapture.CaptureStoryCanvas(canvas, name);
            }
            catch (InvalidOperationException error)
            {
                Debug.LogWarning("Frame " + name + " not captured: " + error.Message);
            }
        }

        private static Canvas TopCanvas()
        {
            Canvas top = null;
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.isActiveAndEnabled && canvas.isRootCanvas &&
                    (top == null || canvas.sortingOrder > top.sortingOrder))
                    top = canvas;
            return top;
        }

        // Pause (Start), choose 返回标题 with the d-pad, then press A on the
        // title's Continue: what a player does to quit and pick the game up.
        private static IEnumerator ReloadFromTitle(RpgTitleEntrance entry, RpgPlayPilot pilot, PlaythroughRun run)
        {
            run.Reloaded = true;
            pilot.Log.AppendLine("  reload: pause, return to title, continue");
            yield return pilot.TapStart();
            yield return Wait(0.4f);
            if (!RpgPlayPilot.Selected().StartsWith("Story pause"))
            {
                pilot.Log.AppendLine("  Start did not pause (focus " + RpgPlayPilot.Selected() + "; " +
                    RpgPlayPilot.ScreenText(4).Replace("\n", " | ") + "); B instead");
                Canvas afterStart = TopCanvas();
                if (afterStart != null)
                    Capture(afterStart, run.Prefix + "-reload-after-start");
                yield return pilot.TapB();
                yield return Wait(0.4f);
            }
            Assert.That(RpgPlayPilot.Selected().StartsWith("Story pause"), Is.True,
                "Start (or B) opens the pause menu. Focus: " + RpgPlayPilot.Selected());
            Capture(RpgPlayPilot.FocusedCanvas(), run.Prefix + "-reload-pause");
            // The story opened from the memorial square is not the title's
            // CurrentResume: look for any story still running.
            Func<bool> storyOpen = () => Object.FindFirstObjectByType<ReturnOpeningContinuation>() != null;
            for (int i = 0; i < 12 && storyOpen(); i++)
            {
                if (RpgPlayPilot.Selected().StartsWith("Story pause return"))
                    yield return pilot.TapA();
                else
                    yield return pilot.TapDown();
                yield return Wait(0.3f);
            }
            Assert.That(storyOpen(), Is.False,
                "返回标题 in the pause menu closes the story. Focus: " + RpgPlayPilot.Selected() + "\n" + pilot.Log);
            yield return Wait(1f);
            Canvas title = RpgPlayPilot.FocusedCanvas() ?? TopCanvas();
            if (title != null)
                Capture(title, run.Prefix + "-reload-title");
            pilot.Log.AppendLine("  title focus: " + RpgPlayPilot.Selected());
            for (int i = 0; i < 8 && entry.CurrentResume == null; i++)
            {
                if (RpgPlayPilot.Selected().StartsWith("Continue story button"))
                    yield return pilot.TapA();
                else
                    yield return pilot.TapDown();
                yield return Wait(0.5f);
            }
            pilot.Log.AppendLine("  continued: " + (entry.CurrentResume != null));
        }

        private static readonly string[] MainRoadKeys =
        {
            ReturnWhiteReedDetour.SkipKey, "st02.luting.word.skip", "st03.zhongling.word.skip",
            "st04.zhongling.word.skip", ReturnM02SideTripWindow.GoOnKey,
        };

        private static Button MainRoadChoice()
        {
            var labels = new HashSet<string>();
            foreach (string key in MainRoadKeys)
                labels.Add(RpgUiLocalization.Get(key));
            foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
            {
                if (!button.isActiveAndEnabled || !button.IsInteractable())
                    continue;
                Text label = button.GetComponentInChildren<Text>();
                if (label != null && labels.Contains(label.text.Trim()))
                    return button;
            }
            return null;
        }

        private static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
                yield return null;
        }

        private static string Slug(string text)
        {
            var chars = new System.Text.StringBuilder();
            foreach (char c in text)
            {
                if (chars.Length >= 40)
                    break;
                if (c < 128 && char.IsLetterOrDigit(c))
                    chars.Append(char.ToLowerInvariant(c));
                else if (chars.Length > 0 && chars[chars.Length - 1] != '-')
                    chars.Append('-');
            }
            return chars.ToString().Trim('-');
        }
    }
}
