using System;
using System.Collections;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Plays the opening the way a controller player does: the saved Bootstrap
    /// scene, Begin the story on the title, then Whitewater (S00) with nothing
    /// but the gamepad's left stick and A button, through the bridge defense
    /// to the third bell and into the memorial square (M00). It steers toward
    /// each station the stage asks for, presses A where the stage says it can
    /// be used, and presses A on every dialogue and choice (the default focus,
    /// as a player mashing through would). A frame is captured at every new
    /// phase as "playthrough-s00-*" and the run fails, with the phase, the
    /// narration and the instruction on screen, if nothing moves for a while.
    /// </summary>
    public sealed class PlaythroughS00AutopilotTests
    {
        private const float StallSeconds = 40f;
        private const float RunSeconds = 420f;

        [UnityTest]
        public IEnumerator AControllerPlayerGetsFromTheTitleThroughWhitewaterToTheMemorial()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Locals that lambdas capture must be created after the reload.
            yield return Play();
            yield return new ExitPlayMode();
        }

        private static IEnumerator Play()
        {
            InputTestFixture input = new InputTestFixture();
            input.Setup();
            string language = RpgUiLocalization.Language;
            float typing = RpgDialoguePager.CharactersPerSecond;
            var log = new StringBuilder();
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Gamepad pad = InputSystem.AddDevice<Gamepad>();
                EditorSceneManager.LoadSceneInPlayMode("Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                RpgTitleEntrance entrance = null;
                float deadline = Time.realtimeSinceStartup + 10f;
                while (entrance == null && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
                }
                Assert.That(entrance, Is.Not.Null, "The title must load.");
                yield return null;

                // A saved voyage puts focus on Continue, so move it to Begin
                // the story (as the d-pad would) and confirm starting over.
                GameObject begin = GameObject.Find("S00 Whitewater prologue button");
                Assert.That(begin, Is.Not.Null, "The title offers Begin the story.");
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(begin);
                yield return Tap(input, pad.buttonSouth);
                FieldInfo currentPrelude = typeof(RpgTitleEntrance).GetField("currentPrelude",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo walkerField = typeof(WhitewaterPrelude).GetField("walker",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo rescueField = typeof(WhitewaterPrelude).GetField("rescueMethod",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo rescueX = typeof(WhitewaterPrelude).GetMethod("RescueStationX",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(currentPrelude, Is.Not.Null);
                Assert.That(walkerField, Is.Not.Null);

                WhitewaterPrelude prelude = null;
                deadline = Time.realtimeSinceStartup + 5f;
                while (prelude == null && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    prelude = (WhitewaterPrelude)currentPrelude.GetValue(entrance);
                    GameObject confirm = GameObject.Find("Start over confirm button");
                    if (prelude == null && confirm != null && confirm.activeInHierarchy)
                    {
                        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(confirm);
                        yield return Tap(input, pad.buttonSouth);
                    }
                }
                Assert.That(prelude, Is.Not.Null, "A on Begin the story must open Whitewater.");
                RpgDialoguePager.CharactersPerSecond = 0f;

                int lastPhase = -1;
                string lastScreen = null;
                float lastChange = Time.realtimeSinceStartup;
                float end = Time.realtimeSinceStartup + RunSeconds;
                float nextPress = 0f;
                int capture = 0;
                while (Time.realtimeSinceStartup < end)
                {
                    WhitewaterPrelude live = (WhitewaterPrelude)currentPrelude.GetValue(entrance);
                    if (live == null)
                        break;
                    prelude = live;
                    int phase = prelude.Phase;
                    var defence = entrance.GetComponent<WhitewaterDefenseEncounter>();
                    string screen = phase + "|" + prelude.CurrentNarration + "|" + prelude.CurrentInstructions +
                        "|" + (defence != null && defence.Tutorial != null ? defence.Tutorial.History.Count : -1);
                    if (phase != lastPhase)
                    {
                        log.AppendLine("phase " + phase + ": " + Flat(prelude.CurrentNarration) +
                            " / " + Flat(prelude.CurrentInstructions));
                        RpgFrameCapture.CaptureWhitewater(prelude,
                            "playthrough-s00-" + (capture++).ToString("00") + "-phase-" + phase);
                        lastPhase = phase;
                    }
                    if (screen != lastScreen)
                    {
                        lastScreen = screen;
                        lastChange = Time.realtimeSinceStartup;
                    }
                    else if (Time.realtimeSinceStartup - lastChange > StallSeconds)
                    {
                        RpgFrameCapture.CaptureWhitewater(prelude, "playthrough-s00-stalled-phase-" + phase);
                        Assert.Fail("Whitewater did not move for " + StallSeconds + " s at phase " + phase +
                            ".\nFocus: " + RpgPlayPilot.Selected() + (RpgPlayPilot.FocusOnScreen() ? "" : " (cannot be pressed)") +
                            "\n" + RpgPlayPilot.ScreenText(10) +
                            "\nNarration: " + prelude.CurrentNarration + "\nInstructions: " +
                            prelude.CurrentInstructions + "\nSo far:\n" + log);
                    }

                    // The bridgehead fight: play it like a player who reads the
                    // spearmen's previews, one turn per command.
                    if (phase == 16 && defence != null && defence.Tutorial != null &&
                        (defence.CanAttack || defence.CanShield || defence.CanSteady))
                    {
                        yield return null;
                        S00TutorialAction? move = WinningMove(defence.Tutorial);
                        if (move.HasValue)
                        {
                            log.AppendLine("  turn " + defence.Tutorial.State.Turn + ": " + move.Value);
                            yield return Command(input, pad, defence, entrance, move.Value);
                            yield return Wait(0.4f);
                            continue;
                        }
                    }

                    // A line to answer comes first: the stage waits on it. Before
                    // the last card, A must never land on Back to entry.
                    if (RpgPlayPilot.FocusOnScreen() && Time.realtimeSinceStartup >= nextPress)
                    {
                        GameObject focus = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
                        if (focus.name == "S00 return to Bootstrap" && phase < 17)
                        {
                            RpgFrameCapture.CaptureWhitewater(prelude, "playthrough-s00-focus-on-back-to-entry");
                            Assert.Fail("At phase " + phase + " focus sits on Back to entry: A would quit " +
                                "the prologue.\nNarration: " + prelude.CurrentNarration + "\nSo far:\n" + log);
                        }
                        input.Set(pad.leftStick, Vector2.zero);
                        yield return Tap(input, pad.buttonSouth);
                        nextPress = Time.realtimeSinceStartup + 0.35f;
                        continue;
                    }

                    Vector2 walker = (Vector2)walkerField.GetValue(prelude);
                    Vector2? target = Target(prelude, phase, rescueField, rescueX);
                    if (target.HasValue)
                    {
                        Vector2 delta = target.Value - walker;
                        bool inReach = CanUseHere(prelude, phase);
                        if (inReach)
                        {
                            input.Set(pad.leftStick, Vector2.zero);
                            yield return Tap(input, pad.buttonSouth);
                            continue;
                        }
                        Vector2 stick = new Vector2(
                            Mathf.Abs(delta.x) > 4f ? Mathf.Sign(delta.x) : 0f,
                            Mathf.Abs(delta.y) > 4f ? Mathf.Sign(delta.y) : 0f);
                        input.Set(pad.leftStick, stick);
                        yield return null;
                        continue;
                    }

                    input.Set(pad.leftStick, Vector2.zero);
                    if (Time.realtimeSinceStartup >= nextPress)
                    {
                        yield return Tap(input, pad.buttonSouth);
                        nextPress = Time.realtimeSinceStartup + 0.35f;
                    }
                    else
                    {
                        yield return null;
                    }
                }

                Debug.Log("PLAYTHROUGH S00\n" + log);
                Assert.That(currentPrelude.GetValue(entrance), Is.Null,
                    "Whitewater must end within " + RunSeconds + " s. Last phase " + lastPhase + ".\n" + log);
                Assert.That(entrance.MemorialSquareOpen, Is.True,
                    "After the third bell the story goes on to the memorial square.\n" + log);
                M00MemorialSquare memorial = entrance.CurrentMemorialSquare;
                Assert.That(memorial, Is.Not.Null);
                yield return null;
                yield return null;
                Canvas canvas = memorial.GetComponentInChildren<Canvas>();
                if (canvas != null)
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "playthrough-s00-" + capture.ToString("00") + "-memorial");
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = typing;
                RpgUiLocalization.SetLanguage(language);
                var memorial = Object.FindFirstObjectByType<M00MemorialSquare>();
                if (memorial != null)
                    memorial.Close();
                var open = Object.FindFirstObjectByType<WhitewaterPrelude>();
                if (open != null)
                    open.Close();
                input.TearDown();
            }
        }

        // A first move of a line that wins from here, by the tutorial's own
        // rules (the previews a player reads), or null when none does.
        private static S00TutorialAction? WinningMove(S00BridgeheadTutorial tutorial)
        {
            S00BridgeheadTutorialRules rules = tutorial.Rules;
            var dead = new System.Collections.Generic.HashSet<S00TutorialState>();
            bool Wins(S00TutorialState state, int depth)
            {
                if (depth > 24 || dead.Contains(state))
                    return false;
                foreach (S00TutorialAction action in rules.LegalActions(state))
                {
                    S00TutorialStepResult step = rules.Step(state, action);
                    if (step.Outcome == S00TutorialOutcome.Win ||
                        (step.Outcome == S00TutorialOutcome.Continue && Wins(step.Next, depth + 1)))
                        return true;
                }
                dead.Add(state);
                return false;
            }
            S00TutorialState now = tutorial.State;
            foreach (S00TutorialAction action in rules.LegalActions(now))
            {
                S00TutorialStepResult step = rules.Step(now, action);
                if (step.Outcome == S00TutorialOutcome.Win ||
                    (step.Outcome == S00TutorialOutcome.Continue && Wins(step.Next, 1)))
                    return action;
            }
            return null;
        }

        // Focus the command (the d-pad's job), aim with left / right, press A.
        private static IEnumerator Command(InputTestFixture input, Gamepad pad,
            WhitewaterDefenseEncounter defence, RpgTitleEntrance entrance, S00TutorialAction action)
        {
            string name = action.Kind == S00TutorialActionKind.Attack ? "S00 ORK attack"
                : action.Kind == S00TutorialActionKind.Shield ? "S00 ORK shield" : "S00 ORK steady";
            Transform found = null;
            foreach (Transform child in entrance.GetComponentsInChildren<Transform>(true))
                if (child.name == name)
                    found = child;
            if (found == null)
                yield break;
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(found.gameObject);
            yield return null;
            for (int i = 0; action.Kind == S00TutorialActionKind.Attack && defence.AttackTarget != action.Target && i < 6; i++)
                yield return Tap(input, defence.AttackTarget < action.Target ? pad.dpad.right : pad.dpad.left);
            yield return Tap(input, pad.buttonSouth);
        }

        private static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
                yield return null;
        }

        // Where the stage wants the player to stand in this phase, or null
        // when the phase is read and answered with A.
        private static Vector2? Target(WhitewaterPrelude prelude, int phase,
            FieldInfo rescueField, MethodInfo rescueX)
        {
            switch (phase)
            {
                case 1:
                    return new Vector2(178f, 0f);
                case 7:
                    int method = rescueField != null ? (int)rescueField.GetValue(prelude) : 0;
                    float x = rescueX != null && method >= 0
                        ? (float)rescueX.Invoke(null, new object[] { method }) : 0f;
                    return new Vector2(x, 0f);
                case 9:
                    return prelude.EvacueePosition;
                case 10:
                    return new Vector2(-285f, prelude.EvacueePosition.y);
                case 12:
                case 15:
                    return new Vector2(208f, 0f);
                case 14:
                    return new Vector2(75f, 0f);
                default:
                    return null;
            }
        }

        private static bool CanUseHere(WhitewaterPrelude prelude, int phase)
        {
            switch (phase)
            {
                case 1: return prelude.CanRepair;
                case 7: return prelude.CanRescue;
                case 9: return prelude.CanHelpEvacuee;
                case 10: return prelude.CanDeliverEvacuee;
                case 12: return prelude.CanTakeBridgePost;
                case 14: return prelude.CanWarnFarBank;
                case 15: return prelude.CanHoldCable;
                default: return false;
            }
        }

        private static IEnumerator Tap(InputTestFixture input, ButtonControl button)
        {
            input.Press(button);
            yield return null;
            input.Release(button);
            yield return null;
        }

        private static string Flat(string text) =>
            string.IsNullOrEmpty(text) ? string.Empty : text.Replace("\n", " ");
    }
}
