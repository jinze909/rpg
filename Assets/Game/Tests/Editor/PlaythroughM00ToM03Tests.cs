using System.Collections;
using System.Collections.Generic;
using System.Reflection;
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
    public sealed class PlaythroughM00ToM03Tests
    {
        private const float StallSeconds = 45f;
        private const float RunSeconds = 900f;

        [UnityTest]
        [Timeout(1500000)]
        public IEnumerator AControllerPlayerWalksFromTheMemorialToTheEndOfLuJunsCamp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return Play();
            yield return new ExitPlayMode();
        }

        private static IEnumerator Play()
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
                yield return PlayContinuation(memorial, pilot);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = typing;
                RpgUiLocalization.SetLanguage(language);
                if (memorial != null)
                    memorial.Close();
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
                        RpgFrameCapture.CaptureStoryCanvas(canvas,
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
                                RpgFrameCapture.CaptureStoryCanvas(canvas, "playthrough-m00-m03-stuck-m00");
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

        private static IEnumerator PlayContinuation(M00MemorialSquare memorial, RpgPlayPilot pilot)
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
            float end = Time.realtimeSinceStartup + RunSeconds;
            int capture = 20;
            bool sawLuJun = false;
            bool onLostScreen = false;
            int warehouseLosses = 0;
            bool letThemGo = false;
            while (true)
            {
                if (opening == null)
                    Assert.Fail("The opening chapters closed before M03 ended.\n" + pilot.Log);
                if (opening.ActiveLuJun != null)
                    sawLuJun = true;
                if (sawLuJun && opening.ActiveLuJun == null &&
                    (opening.ActiveXiaodouFarewell != null || opening.ActiveQiQueCup != null))
                    break;
                Assert.That(Time.realtimeSinceStartup < end, Is.True,
                    "M01-M03 did not finish in " + RunSeconds + " s.\n" + pilot.Log);

                RpgStageWalk walk = RpgPlayPilot.ActiveStageWalk();
                string screen = walk != null
                    ? "walk " + walk.name + " | " + walk.ObjectiveText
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
                    if (canvas != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas,
                            "playthrough-m00-m03-" + (capture++).ToString("000") + "-" + Slug(screen));
                }
                else if (Time.realtimeSinceStartup - lastChange > StallSeconds)
                {
                    Canvas canvas = RpgPlayPilot.FocusedCanvas();
                    if (canvas != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "playthrough-m00-m03-stalled");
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
                        RpgFrameCapture.CaptureStoryCanvas(walk.GetComponentInChildren<Canvas>(),
                            "playthrough-m00-m03-stuck");
                        Assert.Fail(pilot.Problem + "\nObjective: " + walk.ObjectiveText + "\n" + pilot.Log);
                    }
                    yield return Wait(0.3f);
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
                        RpgFrameCapture.CaptureStoryCanvas(lostCanvas,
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
                Button mainRoad = MainRoadChoice();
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
            pilot.Log.AppendLine("M03 finished. Warehouse fight lost " + warehouseLosses +
                " time(s); let them go: " + letThemGo);
            Assert.That(warehouseLosses == 0 || letThemGo, Is.True,
                "After losing the warehouse fight the player let the thieves go and the story went on.");
            Debug.Log("PLAYTHROUGH M00-M03\n" + pilot.Log);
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
