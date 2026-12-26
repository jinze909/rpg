using System.Collections;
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

namespace Rpg.Tests.Editor
{
    public sealed class M00MemorialSquareTests
    {
        [UnityTest]
        public IEnumerator MemorialOpeningRequiresPhysicalApproachAndRecordsAuthoredActions()
        {
            // Create the gameplay iterator after Unity reloads its domain.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return ExerciseMemorialAfterPlayModeReload();
            yield return new ExitPlayMode();
        }

        private static IEnumerator ExerciseMemorialAfterPlayModeReload()
        {
            InputTestFixture input = null;
            bool inputReady = false;
            string originalLanguage = null;
            string languageKey = RpgUiLocalization.LanguagePreferenceKey;
            bool hadSavedLanguage = PlayerPrefs.HasKey(languageKey);
            string savedLanguage = PlayerPrefs.GetString(languageKey);
            bool originalSoundMuted = RpgAudioBus.IsMuted;
            M00MemorialSquare memorial = null;
            RpgTitleEntrance entry = null;
            try
            {
                input = new InputTestFixture();
                input.Setup();
                inputReady = true;
                originalLanguage = RpgUiLocalization.Language;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Keyboard keys = InputSystem.AddDevice<Keyboard>();
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();

                // Enter M00 through the same earned S00 -> M00 transition used
                // by the player. Do not construct the scene component in an
                // unrelated root: its parent, entry callback and input handoff
                // are part of the actual playable path being verified.
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                float entryDeadline = Time.realtimeSinceStartup + 8f;
                while (entry == null && Time.realtimeSinceStartup < entryDeadline)
                {
                    yield return null;
                    entry = Object.FindFirstObjectByType<RpgTitleEntrance>();
                }
                Assert.That(entry, Is.Not.Null, "M00 requires the live Bootstrap input/UI owner.");

                var currentPrelude = typeof(RpgTitleEntrance).GetField("currentPrelude",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                var thirdBell = typeof(WhitewaterPrelude).GetField("thirdBellStarted",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(currentPrelude, Is.Not.Null);
                Assert.That(thirdBell, Is.Not.Null);

                entry.OpenPrelude();
                yield return null;
                var prelude = (WhitewaterPrelude)currentPrelude.GetValue(entry);
                Assert.That(prelude, Is.Not.Null);
                thirdBell.SetValue(prelude, true);
                prelude.Close();

                yield return null;
                Assert.That(entry.enabled, Is.True, "The Bootstrap owner must remain enabled during M00.");
                memorial = entry.CurrentMemorialSquare;
                Assert.That(memorial, Is.Not.Null,
                    "The earned third bell must open the authored M00 memorial scene.");
                Assert.That(entry.MemorialSquareOpen, Is.True);
                Assert.That(memorial.transform.parent, Is.EqualTo(entry.transform),
                    "M00 must be owned by the real entry controller.");
                yield return null;
                AssertMemorialFitsViewport(memorial);
                AssertAuthoredImage(memorial, "M00 player", "ferry_guide_idle");
                AssertAuthoredImage(memorial, "M00 distant harbor water", "day_water");
                AssertAuthoredImage(memorial, "M00 memorial square paving", "square_paving");
                AssertAuthoredImage(memorial, "M00 memorial stone", "memorial_polished_stele");
                AssertAuthoredImage(memorial, "M00 memorial statue", "memorial_statue");
                AssertAuthoredImage(memorial, "M00 small stage", "memorial_small_stage");
                AssertAuthoredImage(memorial, "M00 old woman wiping Hao Lie's name", "memorial_woman_wiping");
                AssertAuthoredImage(memorial, "M00 blue-cuffed watcher left", "blue_cuff_veteran");
                AssertAuthoredImage(memorial, "M00 Xiaodou in oversized uniform", "xiaodou_costumed_sugar_figure");
                var squareCanvas = memorial.GetComponentsInChildren<Canvas>(true)
                    .Single(canvas => canvas.gameObject.name == "M00 memorial square canvas");
                RpgFrameCapture.CaptureStoryCanvas(squareCanvas, "m00-memorial-square");

                var skinner = Object.FindAnyObjectByType<RpgLiveUiArtSkinOverhaul>();
                Assert.That(skinner, Is.Not.Null);
                bool scanningWasEnabled = skinner.enabled;
                skinner.enabled = false;
                try
                {
                    input.Press(keys.escapeKey);
                    yield return null;
                    input.Release(keys.escapeKey);
                    yield return null;
                    AssertPauseSkin(squareCanvas);
                }
                finally
                {
                    skinner.enabled = scanningWasEnabled;
                }
                Assert.That(entry.MemorialSquareOpen, Is.True, "Escape must not leave M00.");
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Button resume = memorial.GetComponentsInChildren<Button>()
                    .Single(button => button.name == "M00 pause resume");
                Button returnToTitle = memorial.GetComponentsInChildren<Button>()
                    .Single(button => button.name == "M00 pause return");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(resume.gameObject));
                Button audio = memorial.GetComponentsInChildren<Button>()
                    .Single(button => button.name == "M00 pause audio");
                Assert.That(resume.navigation.selectOnDown, Is.SameAs(audio));
                Button textSpeed = memorial.GetComponentsInChildren<Button>()
                    .Single(button => button.name == "M00 pause text speed");
                Assert.That(audio.navigation.selectOnDown, Is.SameAs(textSpeed));
                Assert.That(textSpeed.navigation.selectOnDown, Is.SameAs(returnToTitle));
                EventSystem.current.SetSelectedGameObject(audio.gameObject);
                input.Press(gamepad.buttonSouth);
                yield return null;
                input.Release(gamepad.buttonSouth);
                yield return null;
                Assert.That(RpgAudioBus.IsMuted, Is.EqualTo(!originalSoundMuted));
                Assert.That(audio.GetComponentInChildren<Text>().text,
                    Is.EqualTo(originalSoundMuted ? "Sound effects: on" : "Sound effects: off"));
                Assert.That(memorial.Phase, Is.Zero, "Changing sound cannot advance the story.");
                RpgFrameCapture.CaptureStoryCanvas(squareCanvas, "m00-memorial-square-pause");
                RpgFrameCapture.CaptureStoryCanvasAt(squareCanvas, "m00-memorial-square-pause-21x9", 1260, 540);
                // Turning the phone while paused re-lays the card and keeps
                // the selected row.
                AssertPauseSurvivesTurns(memorial, audio.gameObject, false);

                returnToTitle.onClick.Invoke();
                Assert.That(entry.MemorialSquareOpen, Is.True, "The first Return only asks for confirmation.");
                Assert.That(returnToTitle.GetComponentInChildren<Text>().text, Is.EqualTo("Confirm return"));
                Assert.That(audio.gameObject.activeInHierarchy, Is.False);
                Assert.That(resume.navigation.selectOnDown, Is.SameAs(returnToTitle));
                audio.onClick.Invoke();
                Assert.That(RpgAudioBus.IsMuted, Is.EqualTo(!originalSoundMuted),
                    "Hidden audio cannot change a preference during exit confirmation.");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(resume.gameObject));
                returnToTitle.onClick.Invoke();
                Assert.That(entry.MemorialSquareOpen, Is.True, "Same-frame Submit must not also confirm.");
                Assert.That(resume.GetComponentInChildren<Text>().text, Is.EqualTo("Cancel"));
                RpgFrameCapture.CaptureStoryCanvas(squareCanvas, "m00-memorial-square-pause-exit-cancel");
                AssertPauseSurvivesTurns(memorial, resume.gameObject, true);
                resume.onClick.Invoke();
                Assert.That(resume.gameObject.activeInHierarchy, Is.True, "Cancel must retain the pause overlay.");
                Assert.That(audio.gameObject.activeInHierarchy, Is.True);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(memorial.Phase, Is.Zero);
                resume.onClick.Invoke();
                yield return null;
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                Assert.That(resume.gameObject.activeInHierarchy, Is.False);

                input.Press(keys.tabKey);
                yield return null;
                input.Release(keys.tabKey);
                yield return null;
                Assert.That(resume.gameObject.activeInHierarchy, Is.True, "Tab pauses the memorial square.");
                returnToTitle.onClick.Invoke();
                input.Press(gamepad.startButton);
                yield return null;
                input.Release(gamepad.startButton);
                yield return null;
                Assert.That(resume.gameObject.activeInHierarchy, Is.True, "Start cancels confirmation before resuming.");
                Assert.That(audio.gameObject.activeInHierarchy, Is.True);
                input.Press(keys.tabKey);
                yield return null;
                input.Release(keys.tabKey);
                yield return null;
                Assert.That(resume.gameObject.activeInHierarchy, Is.False);
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);

                input.Press(gamepad.buttonEast);
                yield return null;
                input.Release(gamepad.buttonEast);
                yield return null;
                Assert.That(resume.gameObject.activeInHierarchy, Is.True, "Gamepad B must also pause.");
                Assert.That(returnToTitle.GetComponentInChildren<Text>().text, Is.EqualTo("Return to title..."));
                resume.onClick.Invoke();
                yield return null;
                Assert.That(entry.MemorialSquareOpen, Is.True);

                Assert.That(memorial.Phase, Is.Zero);
                Assert.That(memorial.CanInspectStatue, Is.False,
                    "The player must walk to the memorial before reading it.");
                input.Press(keys.eKey);
                yield return null;
                input.Release(keys.eKey);
                yield return null;
                Assert.That(memorial.Phase, Is.Zero,
                    "An out-of-range interaction cannot reveal the epitaph.");

                input.Press(keys.dKey);
                float statueDeadline = Time.realtimeSinceStartup + 5f;
                while (!memorial.CanInspectStatue &&
                       Time.realtimeSinceStartup < statueDeadline)
                    yield return null;
                input.Release(keys.dKey);
                yield return null;
                Assert.That(memorial.CanInspectStatue, Is.True);
                input.Press(keys.eKey);
                yield return null;
                input.Release(keys.eKey);
                yield return null;
                Assert.That(memorial.Phase, Is.EqualTo(1));
                Assert.That(memorial.CurrentNarration, Does.Contain("Third Brigade"));
                string epitaph = memorial.CurrentNarration;
                Button rememberedChoice = memorial.GetComponentsInChildren<Button>(true)
                    .Single(button => button.name == "M00 choice 1");
                EventSystem.current.SetSelectedGameObject(rememberedChoice.gameObject);
                input.Press(gamepad.buttonEast);
                yield return null;
                input.Release(gamepad.buttonEast);
                yield return null;
                Assert.That(resume.gameObject.activeInHierarchy, Is.True,
                    "Back should also pause while the epitaph answers are visible.");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(resume.gameObject));
                rememberedChoice.onClick.Invoke();
                Assert.That(memorial.Phase, Is.EqualTo(1),
                    "A background answer cannot run behind the pause menu.");
                resume.onClick.Invoke();
                yield return null;
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject,
                    Is.SameAs(rememberedChoice.gameObject));
                Assert.That(memorial.CurrentNarration, Is.EqualTo(epitaph));

                memorial.GetComponentsInChildren<Button>(true)
                    .Single(button => button.gameObject.name == "M00 choice 0")
                    .onClick.Invoke();
                yield return null;
                Assert.That(memorial.Phase, Is.EqualTo(2));
                Assert.That(memorial.StatueReaction, Is.Zero);

                input.Press(keys.dKey);
                float womanDeadline = Time.realtimeSinceStartup + 4f;
                while (!memorial.CanInspectOldWoman &&
                       Time.realtimeSinceStartup < womanDeadline)
                    yield return null;
                input.Release(keys.dKey);
                yield return null;
                Assert.That(memorial.CanInspectOldWoman, Is.True);
                input.Press(keys.eKey);
                yield return null;
                input.Release(keys.eKey);
                yield return null;
                Assert.That(memorial.OldWomanStoneObserved, Is.True,
                    "The memorial fact is earned only by inspecting the woman.");
                Assert.That(memorial.CurrentNarration, Does.Contain("3rd Squad"),
                    "M00's English roster must match the authored third squad of twelve in RC-05, never a platoon.");
                Assert.That(memorial.CurrentNarration, Does.Not.Contain("3rd Platoon"));
                Assert.That(memorial.Phase, Is.EqualTo(3));
                AssertStageDialogueDoesNotOverlapNarration(memorial);

                float forgottenDeadline = Time.realtimeSinceStartup + 3f;
                while (!memorial.ChildLineText.Contains("...the bridge") &&
                       Time.realtimeSinceStartup < forgottenDeadline)
                    yield return null;
                Assert.That(memorial.ChildLineText, Does.Contain("...the bridge"));
                Assert.That(StoryName(memorial), Does.Contain("old woman"),
                    "The nameplate stays with the beat the box tells (the old woman), not the stage strip.");
                AssertStageDialogueDoesNotOverlapNarration(memorial);
                RpgFrameCapture.CaptureStoryCanvas(squareCanvas, "m00-memorial-square-stage-dialogue");

                input.Press(keys.aKey);
                float stageDeadline = Time.realtimeSinceStartup + 5f;
                while (!memorial.CanPromptChild &&
                       Time.realtimeSinceStartup < stageDeadline)
                    yield return null;
                input.Release(keys.aKey);
                yield return null;
                Assert.That(memorial.CanPromptChild, Is.True,
                    "Xiaodou can only be prompted after the child actually forgets the line.");
                var emote = RpgCharacterEmotionEmoteDirector.Instance;
                Assert.That(emote, Is.Not.Null);
                Assert.That(emote.IsEmoteVisible, Is.False,
                    "Approaching the stage does not show the child's reaction until the interaction.");
                input.Press(keys.eKey);
                yield return null;
                input.Release(keys.eKey);
                yield return null;
                Assert.That(memorial.Phase, Is.EqualTo(4));
                Assert.That(StoryName(memorial), Does.Contain("Xiaodou"),
                    "At the stage the box turns to Xiaodou.");
                Assert.That(memorial.CurrentInstructions, Does.Contain("Choose how to answer"),
                    "With the answers up the prompt asks for one, not for another interact.");
                Assert.That(emote.IsEmoteVisible, Is.True);
                Assert.That(emote.CurrentKind, Is.EqualTo(CharacterEmoteKind.Sweatdrop));
                var stageActor = memorial.TownWorld.XiaodouStageActor;
                Assert.That(stageActor, Is.Not.Null);
                emote.StepEmote(0.25f, Screen.width, Screen.height);
                Vector3 head = stageActor.transform.position;
                head.y = stageActor.bounds.max.y + 0.18f;
                Vector3 headViewport = memorial.TownWorld.WorldCamera.WorldToViewportPoint(head);
                Vector2 expected = RpgCharacterEmotionEmoteDirector.ClampBubbleScreenPosition(
                    headViewport, Screen.width, Screen.height);
                Assert.That(emote.BubbleRect.anchoredPosition.x, Is.EqualTo(expected.x).Within(1f),
                    "The marker follows the live Xiaodou sprite, not the screen center.");
                Assert.That(emote.BubbleRect.anchoredPosition.y, Is.EqualTo(expected.y).Within(3f));
                Assert.That(emote.EmoteCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
                Assert.That(emote.CurrentAlpha, Is.GreaterThan(0.5f));
                // A small icon by itself is not a whole scene evidence frame.
                CaptureXiaodouStageReaction(memorial, squareCanvas, emote, stageActor);
                AssertStageDialogueDoesNotOverlapNarration(memorial);
                AssertChoicePanelDoesNotCoverPlayableWorld(memorial, "M00 Xiaodou in oversized uniform");
                RpgFrameCapture.CaptureStoryCanvas(squareCanvas, "m00-memorial-square-choices");
                foreach (var shape in RpgFrameCapture.ScreenShapes)
                {
                    memorial.LayoutForViewportAspect((float)shape.Width / shape.Height);
                    RpgFrameCapture.CaptureStoryCanvasAt(squareCanvas,
                        "m00-memorial-square-choices-" + shape.Name, shape.Width, shape.Height);
                }
                // The same answers on a phone held upright, in 30pt type.
                AssertPhoneHud(memorial, 320f / 800f);
                RpgFrameCapture.CaptureStoryCanvasAt(squareCanvas, "m00-memorial-square-choices-phone", 960, 2400);
                memorial.LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));

                memorial.GetComponentsInChildren<Button>(true)
                    .Single(button => button.gameObject.name == "M00 choice 0")
                    .onClick.Invoke();
                yield return null;
                Assert.That(memorial.XiaodouPrompted, Is.True);
                Assert.That(emote.IsEmoteVisible, Is.False, "The reaction does not leak into the next beat.");
                AssertAuthoredImage(memorial, "M00 Xiaodou in oversized uniform", "xiaodou_prompted");
                Assert.That(memorial.Phase, Is.EqualTo(5));
                AssertStageDialogueHidden(memorial);
                AssertChoicePanelDoesNotCoverPlayableWorld(memorial, null);
                Assert.That(memorial.CurrentNarration, Does.Contain("Who has spare rope?"),
                    "M00 must echo the exact P0 rope call instead of using an altered English paraphrase.");
                Assert.That(memorial.CurrentNarration, Does.Not.Contain("Who brought the spare rope?"));
                var variables = Maki.Game.Variables;
                Assert.That(variables.GetInt(M00MemorialSquare.XiaodouPromptedKey), Is.EqualTo(1));
                variables.Set(M00RollCallFacts.IdentityRevealKey, 0);
                variables.Set(M00HanRansomFacts.CountKey, 0);
                variables.Set(M01HomecomingResponse.PensionChoiceKey, 0);

                Assert.That(EventSystem.current.currentSelectedGameObject.name,
                    Is.EqualTo("M00 begin roll call"));
                Assert.That(memorial.CurrentInstructions, Does.Contain("the last page of names"));
                input.Press(keys.tabKey);
                yield return null;
                input.Release(keys.tabKey);
                yield return null;
                Assert.That(resume.gameObject.activeInHierarchy, Is.True,
                    "Tab must also pause before the roll-call handoff.");
                Assert.That(memorial.Phase, Is.EqualTo(5));
                resume.onClick.Invoke();
                yield return null;
                Assert.That(EventSystem.current.currentSelectedGameObject.name,
                    Is.EqualTo("M00 begin roll call"));
                AssertMemorialFitsViewport(memorial);
                RpgFrameCapture.CaptureStoryCanvas(squareCanvas, "m00-memorial-square-roll-call");
                input.Press(gamepad.buttonSouth);
                yield return null;
                input.Release(gamepad.buttonSouth);
                yield return null;

                var rollCall = memorial.GetComponent<M00RollCallSession>();
                Assert.That(rollCall, Is.Not.Null);
                Assert.That(rollCall.Sequence.CallsMade, Is.EqualTo(1));
                Assert.That(rollCall.Sequence.Outcome, Is.EqualTo(M00RollCallOutcome.Pending),
                    "The Submit that opens the ritual cannot also answer the first call.");
                Assert.That(EventSystem.current.currentSelectedGameObject,
                    Is.EqualTo(rollCall.View.GetChoiceButton(0).gameObject));

                rollCall.View.GetChoiceButton(1).onClick.Invoke();
                float nextCallDeadline = Time.realtimeSinceStartup + 4f;
                while (rollCall.Sequence.CallsMade == 1 && Time.realtimeSinceStartup < nextCallDeadline)
                    yield return null;
                Assert.That(rollCall.Sequence.CallsMade, Is.EqualTo(2));
                rollCall.View.GetChoiceButton(0).onClick.Invoke();
                Assert.That(rollCall.Sequence.CallsMade, Is.EqualTo(2));
                rollCall.View.ContinueButton.onClick.Invoke();
                Assert.That(M00RollCallFacts.TryRead(out M00RollCallOutcome outcome), Is.True);
                Assert.That(outcome, Is.EqualTo(M00RollCallOutcome.AnsweredSecond));
                Assert.That(variables.GetInt(M00HanRansomFacts.CountKey), Is.Zero);

                Button meetingChoice = NamedButton(memorial, "M00 Han Qiao choice 0");
                Assert.That(EventSystem.current.currentSelectedGameObject,
                    Is.EqualTo(meetingChoice.gameObject));
                Assert.That(meetingChoice.GetComponentInChildren<Text>().text,
                    Is.EqualTo("The battle report says I died."));
                meetingChoice.onClick.Invoke();
                Assert.That(variables.GetInt(M00HanRansomFacts.CountKey), Is.EqualTo(41));
                NamedButton(memorial, "M00 Han Qiao continue").onClick.Invoke();
                NamedButton(memorial, "M00 Han Qiao choice 1").onClick.Invoke();
                NamedButton(memorial, "M00 Han Qiao continue").onClick.Invoke();
                yield return WalkThroughLinchaoAndKnock(memorial, input, keys, "m01-walk-to-west-lane");

                Button westLaneProgress = NamedButton(memorial, "M01 West Lane continue");
                Assert.That(EventSystem.current.currentSelectedGameObject,
                    Is.EqualTo(westLaneProgress.gameObject));
                AssertSceneOnLocation(memorial, "M01 West Lane canvas", "m01-west-lane-on-location");
                AssertDoorCast(memorial, LinchaoDoorCast.JiangAuntKey);
                westLaneProgress.onClick.Invoke();
                Assert.That(westLaneProgress.GetComponentInParent<Canvas>()
                    .GetComponentsInChildren<Text>().Any(label =>
                        label.text.Contains("answered the roll call in the square today")), Is.True,
                    "Xiaodou recognizes the recorded public answer before the separate stage prompt.");
                westLaneProgress.onClick.Invoke();
                RpgFrameCapture.CaptureStoryCanvas(NamedCanvas(memorial, "M01 West Lane canvas"),
                    "m01-west-lane-on-location-choices");
                NamedButton(memorial, "M01 pension choice 2").onClick.Invoke();
                Assert.That(variables.GetInt(M01HomecomingResponse.PensionChoiceKey), Is.Zero);
                westLaneProgress.onClick.Invoke();
                yield return null;
                yield return WalkThroughLinchaoAndKnock(memorial, input, keys, "m01-walk-to-warehouse-docks");
                Assert.That(variables.GetInt(M01HomecomingResponse.PensionChoiceKey), Is.EqualTo(3),
                    "This records the request for review, while the narrative pension path stays unresolved.");
                Assert.That(M01HomecomingResponse.PensionPathFor(M01PensionChoice.RequestMissingReturnReview),
                    Is.EqualTo("未处理"));
                Assert.That(entry.MemorialSquareOpen, Is.True);
                AssertSceneOnLocation(memorial, "M01 dock briefing canvas", "m01-dock-on-location");
                AssertDoorCast(memorial, LinchaoDoorCast.QiQueKey);

                // Every opening scene shares the story pause: Tab opens it
                // over Qi Que's briefing, Tab closes it and focus returns.
                var opening = memorial.GetComponent<ReturnOpeningContinuation>();
                Assert.That(opening, Is.Not.Null);
                GameObject focusBeforePause = EventSystem.current.currentSelectedGameObject;
                input.Press(keys.tabKey);
                yield return null;
                input.Release(keys.tabKey);
                yield return null;
                Assert.That(opening.IsStoryPaused, Is.True, "Tab pauses the opening's story scenes.");
                Button pausedContinue = NamedButton(memorial, "Story pause continue");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(pausedContinue.gameObject));
                AssertReadablePauseButton(pausedContinue);
                AssertReadablePauseButton(NamedButton(memorial, "Story pause return"));
                RpgFrameCapture.CaptureStoryCanvas(pausedContinue.GetComponentInParent<Canvas>(),
                    "m01-opening-pause-focused-continue");

                Canvas dockBeforeLanguage = NamedCanvas(memorial, "M01 dock briefing canvas");
                Button pauseLanguage = NamedButton(memorial, "Story pause language");
                for (int step = 0; step < 2; step++)
                {
                    input.Press(gamepad.dpad.up);
                    yield return null;
                    input.Release(gamepad.dpad.up);
                    yield return null;
                }
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(pauseLanguage.gameObject));
                input.Press(gamepad.buttonSouth);
                yield return null;
                input.Release(gamepad.buttonSouth);
                yield return null;
                Assert.That(RpgUiLocalization.Language, Is.EqualTo(RpgUiLocalization.Chinese));
                Assert.That(PlayerPrefs.GetString(languageKey), Is.EqualTo(RpgUiLocalization.Chinese));
                Assert.That(pauseLanguage.GetComponentInChildren<Text>().text, Is.EqualTo("语言：简体中文"));
                AssertReadablePauseButton(pauseLanguage);
                Assert.That(opening.IsStoryPaused, Is.True);
                Assert.That(NamedCanvas(memorial, "M01 dock briefing canvas"), Is.SameAs(dockBeforeLanguage));
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(pauseLanguage.gameObject),
                    "Refreshing the underlying dialogue must not steal modal keyboard/gamepad focus.");
                RpgFrameCapture.CaptureStoryCanvas(pauseLanguage.GetComponentInParent<Canvas>(),
                    "m01-opening-pause-language-zh");
                input.Press(gamepad.buttonSouth);
                yield return null;
                input.Release(gamepad.buttonSouth);
                yield return null;
                Assert.That(RpgUiLocalization.Language, Is.EqualTo(RpgUiLocalization.English));
                Assert.That(pauseLanguage.GetComponentInChildren<Text>().text, Is.EqualTo("Language: English"));
                RpgFrameCapture.CaptureStoryCanvas(pauseLanguage.GetComponentInParent<Canvas>(),
                    "m01-opening-pause-language-en");

                Button dialogueLog = NamedButton(memorial, "Story pause dialogue log");
                EventSystem.current.SetSelectedGameObject(dialogueLog.gameObject);
                input.Press(gamepad.buttonSouth);
                yield return null;
                input.Release(gamepad.buttonSouth);
                yield return null;
                Button closeLog = NamedButton(memorial, "Story pause log close");
                Assert.That(opening.IsStoryPaused, Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(closeLog.gameObject));
                AssertReadablePauseButton(closeLog);
                RpgFrameCapture.CaptureStoryCanvas(closeLog.GetComponentInParent<Canvas>(), "m01-opening-pause-dialogue-log");
                Button older = NamedButton(memorial, "Story pause log older");
                Button newer = NamedButton(memorial, "Story pause log newer");
                Assert.That(older.IsInteractable(), Is.True);
                Assert.That(newer.IsInteractable(), Is.False);

                input.Press(gamepad.dpad.left);
                yield return null;
                input.Release(gamepad.dpad.left);
                yield return null;
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(older.gameObject),
                    "Left from Back must skip the unavailable Later button on the newest page.");
                for (int page = 0; older.IsInteractable() && page < RpgDialogueLog.Capacity; page++)
                    older.onClick.Invoke();
                Assert.That(older.IsInteractable(), Is.False);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(newer.gameObject),
                    "Reaching the oldest page must leave the opposite paging action focused.");
                for (int page = 0; newer.IsInteractable() && page < RpgDialogueLog.Capacity; page++)
                    newer.onClick.Invoke();
                Assert.That(newer.IsInteractable(), Is.False);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(older.gameObject),
                    "Reaching the newest page must leave the opposite paging action focused.");
                input.Press(gamepad.buttonEast);
                yield return null;
                input.Release(gamepad.buttonEast);
                yield return null;
                Assert.That(dialogueLog.gameObject.activeInHierarchy, Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(dialogueLog.gameObject));

                // Host-level Tab must dismiss only the nested log first.
                input.Press(gamepad.buttonSouth);
                yield return null;
                input.Release(gamepad.buttonSouth);
                yield return null;
                Assert.That(closeLog.gameObject.activeInHierarchy, Is.True);
                input.Press(keys.tabKey);
                yield return null;
                input.Release(keys.tabKey);
                yield return null;
                Assert.That(opening.IsStoryPaused, Is.True, "Tab closes the dialogue log, not the story pause.");
                Assert.That(dialogueLog.gameObject.activeInHierarchy, Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(dialogueLog.gameObject));
                input.Press(keys.tabKey);
                yield return null;
                input.Release(keys.tabKey);
                yield return null;
                Assert.That(opening.IsStoryPaused, Is.False, "Tab closes the pause it opened.");
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(focusBeforePause),
                    "Focus returns to the scene.");

                yield return VisitHarborThroughTheWarehouse(memorial, input, keys);
                Assert.That(entry.MemorialSquareOpen, Is.True,
                    "The preflight hands off to the working wharf while the opening stays active.");
                input.Press(keys.escapeKey);
                yield return null;
                input.Release(keys.escapeKey);
                yield return null;
                Assert.That(entry.MemorialSquareOpen, Is.True, "Back pauses the wharf instead of leaving.");
                Button returnFromWharf = NamedButton(memorial, "Story pause return");
                returnFromWharf.onClick.Invoke();
                Assert.That(entry.MemorialSquareOpen, Is.True, "The first Return asks for confirmation.");
                yield return null;
                returnFromWharf.onClick.Invoke();
                Assert.That(entry.MemorialSquareOpen, Is.False);
                Assert.That(RpgInputAdapter.IsEntryContextActive, Is.True);
                memorial = null;
            }
            finally
            {
                // ExitPlayMode owns the remaining scene teardown.
                if (RpgAudioBus.IsMuted != originalSoundMuted)
                    RpgAudioBus.ToggleMuted();
                if (!string.IsNullOrEmpty(originalLanguage))
                    RpgUiLocalization.SetLanguage(originalLanguage);
                if (hadSavedLanguage)
                    PlayerPrefs.SetString(languageKey, savedLanguage);
                else
                    PlayerPrefs.DeleteKey(languageKey);
                PlayerPrefs.Save();
                if (inputReady && input != null)
                    input.TearDown();
            }
        }

        private static void AssertReadablePauseButton(Button button)
        {
            float Luminance(Color color)
            {
                Color linear = color.linear;
                return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
            }

            ColorBlock palette = button.colors;
            float ink = Luminance(button.GetComponentInChildren<Text>().color);
            foreach (Color fill in new[] { palette.highlightedColor, palette.selectedColor, palette.pressedColor })
                Assert.That((ink + 0.05f) / (Luminance(fill) + 0.05f), Is.GreaterThanOrEqualTo(4.5f),
                    button.name + " keeps light text readable when interacted with.");
            Assert.That(Luminance(palette.selectedColor) - Luminance(palette.normalColor),
                Is.GreaterThan(0.045f), button.name + " keeps a distinct controller-focus indication.");
        }

        private static void AssertPauseSkin(Canvas canvas)
        {
            var shield = canvas.transform.Find("M00 pause menu")?.GetComponent<Image>();
            Assert.That(shield, Is.Not.Null);
            Assert.That(shield.gameObject.activeInHierarchy, Is.True);
            Assert.That(shield.sprite, Is.Null);
            Assert.That(shield.transform.Find(RpgLiveUiArtSkinOverhaul.PanelFrameName), Is.Null);
            Assert.That(shield.raycastTarget, Is.True);
            Assert.That(shield.rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(shield.rectTransform.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(shield.rectTransform.offsetMin, Is.EqualTo(Vector2.zero));
            Assert.That(shield.rectTransform.offsetMax, Is.EqualTo(Vector2.zero));

            var card = shield.transform.Find("M00 pause card").GetComponent<Image>();
            Assert.That(card.sprite, Is.Not.Null);
            AssertSinglePauseDecoration(card.transform, RpgLiveUiArtSkinOverhaul.PanelFrameName);
            foreach (Button button in card.GetComponentsInChildren<Button>())
            {
                Assert.That(button.image.sprite, Is.Not.Null, button.name);
                AssertSinglePauseDecoration(button.transform, RpgLiveUiArtSkinOverhaul.ButtonRimName);
            }
        }

        private static void AssertSinglePauseDecoration(Transform owner, string decorationName)
        {
            Image[] decorations = owner.Cast<Transform>()
                .Where(child => child.name == decorationName)
                .Select(child => child.GetComponent<Image>())
                .ToArray();
            Assert.That(decorations, Has.Length.EqualTo(1), owner.name);
            Assert.That(decorations[0].sprite, Is.Not.Null, owner.name);
            Assert.That(decorations[0].raycastTarget, Is.False, owner.name);
        }

        private static void AssertAuthoredImage(M00MemorialSquare memorial, string objectName, string spriteName)
        {
            Image image = memorial.GetComponentsInChildren<Image>(true)
                .Single(child => child.name == objectName);
            Assert.That(image.isActiveAndEnabled, Is.True, objectName);
            Assert.That(image.raycastTarget, Is.False, objectName);
            Assert.That(image.sprite, Is.Not.Null, objectName);
            Assert.That(image.sprite.name, Is.EqualTo(spriteName));
            Assert.That(UnityEditor.AssetDatabase.GetAssetPath(image.sprite),
                Does.StartWith("Assets/Game/Art/"));
        }

        // The world camera shows 320x180 pixels at 16 PPU on the authored
        // 960x540 view: 48 authored px per world unit (as in the capture).
        private const float AuthoredPerUnit = RpgUiTheme.ReferenceHeight /
            ((float)RpgCameraRig.ReferenceHeight / RpgCameraRig.PixelsPerUnit);

        private static Rect OwnRect(RectTransform authored, string name)
        {
            var rect = authored.Find(name) as RectTransform;
            Assert.That(rect, Is.Not.Null, name);
            return OwnRect(rect);
        }

        // A direct child's rect in authored units from its own anchored
        // position, size and pivot, whether or not it is showing.
        private static Rect OwnRect(RectTransform rect)
        {
            Vector2 center = rect.anchoredPosition + Vector2.Scale(new Vector2(0.5f, 0.5f) - rect.pivot, rect.sizeDelta);
            return new Rect(center - 0.5f * rect.sizeDelta, rect.sizeDelta);
        }

        private static RectTransform MemorialView(M00MemorialSquare memorial) =>
            memorial.GetComponentsInChildren<RectTransform>(true)
                .Single(rect => rect.gameObject.name == "M00 responsive authored view");

        private static Rect HudRect(RectTransform authored, string name)
        {
            var rect = authored.Find(name) as RectTransform;
            Assert.That(rect, Is.Not.Null, name);
            return HudRect(authored, rect);
        }

        private static Rect HudRect(RectTransform authored, Transform item)
        {
            Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(authored, item);
            return Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
        }

        private static bool Inside(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.5f && inner.xMax <= outer.xMax + 0.5f &&
            inner.yMin >= outer.yMin - 0.5f && inner.yMax <= outer.yMax + 0.5f;

        // Project the world sprites of these stage actors through the world
        // camera exactly as the 16:9 capture frames them (camera snapped to
        // its framing target) and require each on screen and clear of the
        // given HUD rects.
        private static void AssertWorldCastClearOf(M00MemorialSquare memorial, string[] actors,
            params Rect[] hud)
        {
            LinchaoSquareWorld world = memorial.TownWorld;
            Assert.That(world, Is.Not.Null, "M00 plays in the Linchao town.");
            Camera camera = world.WorldCamera;
            camera.aspect = 16f / 9f;
            try
            {
                world.Sync();
                world.SnapCameraToFocus();
                Vector3 eye = camera.transform.position;
                var screen = new Rect(-RpgUiTheme.ReferenceWidth * 0.5f, -RpgUiTheme.ReferenceHeight * 0.5f,
                    RpgUiTheme.ReferenceWidth, RpgUiTheme.ReferenceHeight);
                foreach (string actor in actors)
                {
                    SpriteRenderer sprite = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                        .Single(r => r.gameObject.name == "M00 world " + actor);
                    Assert.That(sprite.gameObject.activeInHierarchy, Is.True, actor);
                    Bounds b = sprite.bounds;
                    Rect seen = Rect.MinMaxRect(
                        (b.min.x - eye.x) * AuthoredPerUnit, (b.min.y - eye.y) * AuthoredPerUnit,
                        (b.max.x - eye.x) * AuthoredPerUnit, (b.max.y - eye.y) * AuthoredPerUnit);
                    Assert.That(Inside(screen, seen), Is.True, actor + " must be on screen: " + seen);
                    foreach (Rect panel in hud)
                        Assert.That(seen.Overlaps(panel), Is.False,
                            actor + " " + seen + " is hidden by the HUD " + panel);
                }
            }
            finally
            {
                camera.ResetAspect();
            }
        }

        // The choice column sits on the right above the story box, holds
        // every answer, and the camera keeps the player and whoever they
        // face clear of it.
        private static void AssertChoicePanelDoesNotCoverPlayableWorld(M00MemorialSquare memorial,
            string subject)
        {
            RectTransform authored = MemorialView(memorial);
            memorial.LayoutForViewportAspect(16f / 9f);
            var panel = (RectTransform)authored.Find("M00 choice panel");
            Assert.That(panel.gameObject.activeSelf, Is.True);
            Assert.That(panel.GetComponent<Image>().raycastTarget, Is.False);
            Rect column = HudRect(authored, panel);
            Rect box = HudRect(authored, "M00 story box");
            Rect objective = HudRect(authored, "M00 objective plate");
            Assert.That(memorial.StoryBoxVisible, Is.True, "The beat behind the choice stays readable.");
            Assert.That(column.Overlaps(box), Is.False, "The choice column sits above the story box.");
            Assert.That(column.Overlaps(objective), Is.False);
            Assert.That(memorial.ChapterCardVisible, Is.False, "The chapter card has gone before any choice.");
            foreach (Button button in memorial.GetComponentsInChildren<Button>(true)
                .Where(button => button.gameObject.activeSelf &&
                    (button.gameObject.name.StartsWith("M00 choice ") ||
                     button.gameObject.name == "M00 begin roll call")))
                Assert.That(Inside(column, HudRect(authored, button.transform)), Is.True,
                    button.gameObject.name + " must remain inside its reserved column.");
            var actors = subject != null ? new[] { "M00 player", subject } : new[] { "M00 player" };
            AssertWorldCastClearOf(memorial, actors, column, box, objective);
            memorial.LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
        }

        // Xiaodou's stage line and the crowd's reaction share an inset strip
        // under the narration inside the story box, each on its own line.
        private static void CaptureXiaodouStageReaction(M00MemorialSquare memorial, Canvas scene,
            RpgCharacterEmotionEmoteDirector emote, SpriteRenderer speaker)
        {
            var world = memorial.TownWorld;
            RenderMode previousMode = scene.renderMode;
            Camera previousCamera = scene.worldCamera;
            float previousDistance = scene.planeDistance;
            try
            {
                scene.renderMode = RenderMode.ScreenSpaceCamera;
                scene.worldCamera = world.WorldCamera;
                scene.planeDistance = 1f;
                RpgFrameCapture.CaptureWorldWithCanvas(
                    world, emote.EmoteCanvas, "m00-xiaodou-stage-reaction", 960, 540,
                    (width, height) =>
                    {
                        // The capture reframes the camera and sets a new target size.
                        // Reproject the icon without advancing its animation rather
                        // than reusing the position from the editor Game view.
                        emote.StepEmote(0f, width, height);
                        Vector3 speakerHead = speaker.transform.position;
                        speakerHead.y = speaker.bounds.max.y + 0.18f;
                        Vector3 target = world.WorldCamera.WorldToViewportPoint(speakerHead);
                        Assert.That(target.z, Is.Positive, "The speaker is in front of the evidence camera.");
                        Vector2 expected = new Vector2(target.x * width, target.y * height);
                        Assert.That(emote.BubbleRect.anchoredPosition.x,
                            Is.EqualTo(expected.x).Within(1f), "The icon must not clamp to a side edge.");
                        Assert.That(emote.BubbleRect.anchoredPosition.y,
                            Is.EqualTo(expected.y).Within(6f), "Only the small idle bob may offset the icon.");
                    });
            }
            finally
            {
                scene.renderMode = previousMode;
                scene.worldCamera = previousCamera;
                scene.planeDistance = previousDistance;
            }
        }

        private static void AssertStageDialogueDoesNotOverlapNarration(M00MemorialSquare memorial)
        {
            RectTransform authored = MemorialView(memorial);
            Image stagePanel = authored.Find("M00 stage dialogue panel").GetComponent<Image>();
            Image stageBacking = stagePanel.transform.Find("M00 stage dialogue backing").GetComponent<Image>();
            Text narration = authored.Find("M00 scene narration").GetComponent<Text>();
            Text childLine = authored.Find("M00 Xiaodou stage line").GetComponent<Text>();
            Text crowdLine = authored.Find("M00 crowd reaction").GetComponent<Text>();
            Assert.That(memorial.StoryBoxVisible, Is.True, "The stage plays in the story box.");
            Assert.That(stagePanel.gameObject.activeSelf, Is.True);
            Assert.That(narration.gameObject.activeSelf, Is.True);
            Assert.That(childLine.gameObject.activeSelf, Is.True);
            Assert.That(stagePanel.raycastTarget || stageBacking.raycastTarget, Is.False);
            Rect box = HudRect(authored, "M00 story box");
            Rect strip = HudRect(authored, stagePanel.transform);
            Rect story = HudRect(authored, narration.transform);
            Rect child = HudRect(authored, childLine.transform);
            Assert.That(Inside(box, strip) && Inside(box, story), Is.True,
                "Narration and the stage line stay inside the story box.");
            Assert.That(Inside(strip, child), Is.True, "The stage line must remain inside its dark strip.");
            Assert.That(child.Overlaps(story), Is.False,
                "The stage line must have its own readable lane below scene narration.");
            Assert.That(child.yMax, Is.LessThanOrEqualTo(story.yMin + 0.5f));
            Assert.That(childLine.color.grayscale - stageBacking.color.grayscale, Is.GreaterThan(0.5f),
                "Xiaodou's dialogue must be high contrast against its dark backing.");
            Assert.That(crowdLine.color.grayscale - stageBacking.color.grayscale, Is.GreaterThan(0.4f),
                "The crowd reaction must be readable against its dark backing.");
            if (crowdLine.gameObject.activeSelf)
            {
                Rect crowd = HudRect(authored, crowdLine.transform);
                Assert.That(Inside(strip, crowd), Is.True, "The crowd reaction must remain inside its dark strip.");
                Assert.That(crowd.Overlaps(child) || crowd.Overlaps(story), Is.False,
                    "The crowd reaction must occupy a separate line below Xiaodou's dialogue.");
                Assert.That(crowd.yMax, Is.LessThanOrEqualTo(child.yMin + 0.5f));
            }
            memorial.LayoutForViewportAspect(16f / 9f);
            // At the stage (the prompt) Xiaodou is in frame too.
            AssertWorldCastClearOf(memorial,
                memorial.Phase == 4
                    ? new[] { "M00 player", "M00 Xiaodou in oversized uniform" }
                    : new[] { "M00 player" },
                HudRect(authored, "M00 story box"), HudRect(authored, "M00 story nameplate"),
                HudRect(authored, "M00 objective plate"));
            memorial.LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
        }

        private static string StoryName(M00MemorialSquare memorial) =>
            MemorialView(memorial).Find("M00 story name").GetComponent<Text>().text;

        private static void AssertStageDialogueHidden(M00MemorialSquare memorial)
        {
            RectTransform authored = MemorialView(memorial);
            Assert.That(authored.Find("M00 stage dialogue panel").gameObject.activeSelf, Is.False);
            Assert.That(authored.Find("M00 Xiaodou stage line").gameObject.activeSelf, Is.False);
            Assert.That(authored.Find("M00 crowd reaction").gameObject.activeSelf, Is.False);
        }

        // Every HUD panel stays in its reserved edge of the view on every
        // screen shape, the panels never overlap one another, and the
        // objective plate is readable.
        private static void AssertMemorialFitsViewport(M00MemorialSquare memorial)
        {
            RectTransform authored = MemorialView(memorial);
            Text instructions = authored.Find("M00 objective").GetComponent<Text>();
            Text controls = authored.Find("M00 objective controls").GetComponent<Text>();
            Image plateFill = authored.Find("M00 objective plate/M00 objective plate fill").GetComponent<Image>();
            Assert.That(instructions.text, Is.EqualTo(memorial.CurrentInstructions));
            Assert.That(instructions.isActiveAndEnabled && controls.isActiveAndEnabled, Is.True);
            Assert.That(controls.text, Is.Not.Empty, "The controls stay on screen while the player roams.");
            Assert.That(instructions.raycastTarget || controls.raycastTarget || plateFill.raycastTarget, Is.False,
                "The objective plate cannot intercept navigation or Submit.");
            Assert.That(instructions.color.grayscale - plateFill.color.grayscale, Is.GreaterThan(0.5f));

            memorial.LayoutForViewportAspect(16f / 9f);
            Rect plate = HudRect(authored, "M00 objective plate");
            Assert.That(Inside(plate, HudRect(authored, instructions.transform)) &&
                Inside(plate, HudRect(authored, controls.transform)), Is.True);
            Rect box = HudRect(authored, "M00 story box");
            Rect nameplate = HudRect(authored, "M00 story nameplate");
            Rect title = HudRect(authored, "M00 title backing");
            Rect column = HudRect(authored, "M00 choice panel");
            Assert.That(plate.Overlaps(box) || plate.Overlaps(title) || plate.Overlaps(column), Is.False,
                "The objective plate keeps to the top-right corner.");
            Assert.That(title.Overlaps(box) || title.Overlaps(nameplate), Is.False);
            Assert.That(column.Overlaps(box), Is.False, "The choice column sits above the story box.");

            string[] hud =
            {
                "M00 objective plate", "M00 title backing", "M00 story box", "M00 story nameplate",
                "M00 story portrait frame", "M00 choice panel", "M00 stage dialogue panel",
            };
            var rects = hud.Select(name => (RectTransform)authored.Find(name))
                .Concat(memorial.GetComponentsInChildren<Button>(true)
                    .Where(button => button.gameObject.name.StartsWith("M00 choice ") ||
                        button.gameObject.name == "M00 begin roll call")
                    .Select(button => (RectTransform)button.transform))
                .ToArray();
            foreach (float aspect in new[] { 9f / 16f, 32f / 9f, 5f, 16f / 9f })
            {
                memorial.LayoutForViewportAspect(aspect);
                float scale = authored.localScale.x;
                float halfWidth = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).x;
                float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y;
                Assert.That(scale, Is.GreaterThan(0f));
                Assert.That(authored.localScale.y, Is.EqualTo(scale).Within(0.0001f));
                foreach (RectTransform rect in rects)
                {
                    Assert.That((Mathf.Abs(rect.anchoredPosition.x) +
                            rect.sizeDelta.x * 0.5f) * scale,
                        Is.LessThanOrEqualTo(halfWidth - 6f),
                        rect.name + " clipped horizontally at " + aspect);
                    Assert.That((Mathf.Abs(rect.anchoredPosition.y) +
                            rect.sizeDelta.y * 0.5f) * scale,
                        Is.LessThanOrEqualTo(halfHeight - 6f),
                        rect.name + " clipped vertically at " + aspect);
                }
            }
            // The objective plate is HUD: on every shape it keeps to the real
            // top-right corner of the screen, with its two lines on it, and
            // stays clear of the chapter card and the choice column.
            foreach (float aspect in new[] { 320f / 800f, 9f / 16f, 4f / 3f, 16f / 10f, 16f / 9f,
                         1280f / 540f, 21f / 9f, 32f / 9f })
            {
                memorial.LayoutForViewportAspect(aspect);
                float scale = authored.localScale.x;
                Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect) / scale;
                Rect edgePlate = HudRect(authored, "M00 objective plate");
                Assert.That(half.x - edgePlate.xMax, Is.InRange(6f, 16f),
                    "The objective plate keeps to the right edge of the screen at " + aspect);
                Assert.That(half.y - edgePlate.yMax, Is.InRange(6f, 16f),
                    "The objective plate keeps to the top edge of the screen at " + aspect);
                Assert.That(Inside(edgePlate, HudRect(authored, instructions.transform)) &&
                    Inside(edgePlate, HudRect(authored, controls.transform)), Is.True,
                    "The objective and the controls move with their plate at " + aspect);
                Assert.That(edgePlate.Overlaps(HudRect(authored, "M00 title backing")) ||
                    edgePlate.Overlaps(HudRect(authored, "M00 choice panel")) ||
                    edgePlate.Overlaps(HudRect(authored, "M00 story box")), Is.False,
                    "The objective plate stays clear of the other panels at " + aspect);
            }
            foreach (float aspect in new[] { 320f / 800f, 9f / 16f })
                AssertPhoneHud(memorial, aspect);
            memorial.LayoutForViewportAspect(
                (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
        }

        // On a phone (320x800 or 9:16) the authored view is drawn at full
        // canvas scale, so M00 reads in 30pt type: the story box on the
        // bottom edge of the screen, its nameplate on the box's top edge,
        // the answers in a full-width column right above it and the
        // objective plate in the top-right corner, none covering another.
        private static void AssertPhoneHud(M00MemorialSquare memorial, float aspect)
        {
            RectTransform authored = MemorialView(memorial);
            Assert.That(M00MemorialSquare.NarrowPortrait(aspect), Is.True, aspect.ToString());
            memorial.LayoutForViewportAspect(aspect);
            Assert.That(authored.localScale.x, Is.EqualTo(1f).Within(0.0001f),
                "On a phone authored units are canvas units.");
            // Measured from each control's own rect, so a hidden panel
            // (the answers or the stage strip between beats) is checked too.
            Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
            var screen = new Rect(-half, 2f * half);
            Rect box = OwnRect(authored, "M00 story box");
            Rect nameplate = OwnRect(authored, "M00 story nameplate");
            Rect portrait = OwnRect(authored, "M00 story portrait frame");
            Rect column = OwnRect(authored, "M00 choice panel");
            Rect plate = OwnRect(authored, "M00 objective plate");
            Rect title = OwnRect(authored, "M00 title backing");
            Rect strip = OwnRect(authored, "M00 stage dialogue panel");
            Rect story = OwnRect(authored, "M00 scene narration");
            Rect child = OwnRect(authored, "M00 Xiaodou stage line");
            Rect crowd = OwnRect(authored, "M00 crowd reaction");
            foreach (Rect r in new[] { box, nameplate, portrait, column, plate, title })
                Assert.That(Inside(screen, r), Is.True, "On screen at " + aspect + ": " + r);
            Assert.That(box.yMin + half.y, Is.InRange(16f, 48f),
                "The story box keeps to the foot of the screen at " + aspect);
            Assert.That(Inside(box, story) && Inside(box, strip) && Inside(box, portrait), Is.True);
            Assert.That(Inside(strip, child) && Inside(strip, crowd), Is.True);
            Assert.That(story.Overlaps(strip) || story.Overlaps(portrait) || story.Overlaps(nameplate) ||
                child.Overlaps(crowd), Is.False, "The story box parts keep apart at " + aspect);
            Assert.That(nameplate.yMin, Is.LessThan(box.yMax));
            Assert.That(nameplate.yMax, Is.GreaterThan(box.yMax));
            Assert.That(column.Overlaps(box) || column.Overlaps(nameplate) || column.Overlaps(plate) ||
                column.Overlaps(title), Is.False, "The answers stand above the story box at " + aspect);
            Assert.That(plate.Overlaps(title) || plate.Overlaps(box), Is.False);
            Assert.That(title.Overlaps(box) || title.Overlaps(nameplate), Is.False);
            foreach (Button button in memorial.GetComponentsInChildren<Button>(true)
                .Where(b => b.gameObject.activeSelf &&
                    (b.gameObject.name.StartsWith("M00 choice ") || b.gameObject.name == "M00 begin roll call")))
            {
                Assert.That(Inside(column, OwnRect((RectTransform)button.transform)), Is.True,
                    button.gameObject.name + " stays in its column at " + aspect);
                Assert.That(button.GetComponentInChildren<Text>(true).fontSize,
                    Is.EqualTo(M00MemorialSquare.NarrowPortraitTextSize), button.gameObject.name);
            }
            int text = M00MemorialSquare.NarrowPortraitTextSize;
            foreach (string label in new[] { "M00 scene narration", "M00 memorial inscription", "M00 story name",
                         "M00 Xiaodou stage line", "M00 crowd reaction", "M00 objective", "M00 chapter subtitle" })
                Assert.That(authored.Find(label).GetComponent<Text>().fontSize, Is.EqualTo(text), label);
            Assert.That(authored.Find("M00 objective controls").GetComponent<Text>().fontSize,
                Is.EqualTo(M00MemorialSquare.NarrowPortraitControlsSize));
            Assert.That(story.height, Is.GreaterThanOrEqualTo(5f * text + 30f),
                "Five 30pt lines of narration fit at " + aspect);
        }

        // ------------------------------------------------ pause on a phone
        private const float PhoneAspect = 320f / 800f;

        // At 320x800 (canvas 960x2400) 132 units are 44 real pixels.
        [Test]
        public void PhonePauseRowsAreThumbHeightAndApart()
        {
            Assert.That(132f * 320f / RpgUiTheme.LogicalCanvasSize(PhoneAspect).x, Is.GreaterThanOrEqualTo(44f));
            foreach (float aspect in new[] { PhoneAspect, 9f / 16f })
            foreach (bool confirming in new[] { false, true })
            {
                string at = aspect + (confirming ? " confirming" : "");
                M00MemorialSquare.PauseLayout layout = M00MemorialSquare.NarrowPortraitPause(aspect, confirming);
                Assert.That(layout.Phone, Is.True, at);
                Assert.That(layout.Rows, Has.Length.EqualTo(confirming ? 2 : 4), at);
                Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
                Rect card = layout.Card;
                Assert.That(Mathf.Min(card.xMin + half.x, half.x - card.xMax, card.yMin + half.y, half.y - card.yMax),
                    Is.GreaterThanOrEqualTo(24f), "The card keeps 24 units from every screen edge at " + at);
                for (int i = 0; i < layout.Rows.Length; i++)
                {
                    Assert.That(layout.Rows[i].height, Is.GreaterThanOrEqualTo(132f), "Row " + i + " at " + at);
                    if (i > 0)
                        Assert.That(layout.Rows[i - 1].yMin - layout.Rows[i].yMax, Is.GreaterThanOrEqualTo(12f),
                            "Rows " + (i - 1) + " and " + i + " keep apart at " + at);
                }
                Rect[] parts = new[] { layout.Heading, layout.Message }.Concat(layout.Rows).ToArray();
                for (int i = 0; i < parts.Length; i++)
                {
                    Assert.That(Inside(card, parts[i]), Is.True, "Part " + i + " inside the card at " + at);
                    for (int j = i + 1; j < parts.Length; j++)
                        Assert.That(parts[i].Overlaps(parts[j]), Is.False, "Parts " + i + "/" + j + " at " + at);
                }
                Assert.That(layout.Heading.yMin, Is.GreaterThanOrEqualTo(layout.Message.yMax));
                Assert.That(layout.Message.yMin, Is.GreaterThanOrEqualTo(layout.Rows[0].yMax));
                Assert.That(layout.HeadingSize, Is.EqualTo(M00MemorialSquare.NarrowPortraitTitleSize));
                Assert.That(Mathf.Min(layout.MessageSize, layout.RowTextSize),
                    Is.GreaterThanOrEqualTo(M00MemorialSquare.NarrowPortraitTextSize));
            }
            // 16:9 (and every shape from square to wider) keeps today's card.
            foreach (float aspect in new[] { 16f / 9f, 4f / 3f, 1f })
            {
                M00MemorialSquare.PauseLayout landscape = M00MemorialSquare.NarrowPortraitPause(aspect);
                Assert.That(landscape.Phone, Is.False);
                Assert.That(landscape.Card.size, Is.EqualTo(new Vector2(480f, 388f)), aspect.ToString());
            }
        }

        // An upright tablet (768x1024) or tall window: the canvas is 960
        // units wide, so a unit is 0.8 px; the 16:9 card a quarter larger
        // gives rows of 44 px or more, inside the screen, nothing overlapping.
        [Test]
        public void TabletPauseIsTheLandscapeCardAQuarterLarger()
        {
            Assert.That(57.5f * 768f / RpgUiTheme.LogicalCanvasSize(768f / 1024f).x, Is.GreaterThanOrEqualTo(44f));
            foreach (float aspect in new[] { 0.61f, 768f / 1024f, 834f / 1194f, 0.95f })
            foreach (bool confirming in new[] { false, true })
            {
                string at = aspect + (confirming ? " confirming" : "");
                Assert.That(M00MemorialSquare.TabletPortrait(aspect), Is.True, at);
                M00MemorialSquare.PauseLayout layout = M00MemorialSquare.NarrowPortraitPause(aspect, confirming);
                Assert.That(layout.Phone, Is.False, at);
                Assert.That(layout.Card.size, Is.EqualTo(new Vector2(600f, 485f)), at);
                Assert.That(layout.HeadingSize, Is.EqualTo(36), at);
                Assert.That(layout.MessageSize, Is.EqualTo(24), at);
                Assert.That(layout.RowTextSize, Is.EqualTo(26), at);
                Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
                Rect card = layout.Card;
                Assert.That(Mathf.Min(card.xMin + half.x, half.x - card.xMax, card.yMin + half.y, half.y - card.yMax),
                    Is.GreaterThanOrEqualTo(24f), at);
                Rect[] parts = new[] { layout.Heading, layout.Message }.Concat(layout.Rows).ToArray();
                for (int i = 0; i < parts.Length; i++)
                {
                    Assert.That(Inside(card, parts[i]), Is.True, "Part " + i + " inside the card at " + at);
                    for (int j = i + 1; j < parts.Length; j++)
                        Assert.That(parts[i].Overlaps(parts[j]), Is.False, "Parts " + i + "/" + j + " at " + at);
                }
                foreach (Rect row in layout.Rows)
                    Assert.That(row.height, Is.EqualTo(57.5f).Within(0.01f), at);
            }
            Assert.That(M00MemorialSquare.TabletPortrait(PhoneAspect), Is.False);
            Assert.That(M00MemorialSquare.TabletPortrait(1f), Is.False);
        }

        private static RectTransform PauseShield(M00MemorialSquare memorial)
        {
            var canvas = memorial.GetComponentsInChildren<Canvas>(true)
                .Single(candidate => candidate.gameObject.name == "M00 memorial square canvas");
            var shield = canvas.transform.Find("M00 pause menu") as RectTransform;
            Assert.That(shield, Is.Not.Null, "The pause is open.");
            Assert.That(shield.gameObject.activeInHierarchy, Is.True);
            return shield;
        }

        private static Button PauseRow(RectTransform card, string name) =>
            card.GetComponentsInChildren<Button>(true).Single(button => button.gameObject.name == name);

        // The pause card at 16:9 is exactly the card shipped before phones
        // got their own: 480x388, 326x46 rows, 29/19/21pt.
        private static void AssertLandscapePauseUnchanged(M00MemorialSquare memorial)
        {
            memorial.LayoutForViewportAspect(16f / 9f);
            var card = (RectTransform)PauseShield(memorial).Find("M00 pause card");
            Assert.That(card.sizeDelta, Is.EqualTo(new Vector2(480f, 388f)));
            Assert.That(card.anchoredPosition, Is.EqualTo(Vector2.zero));
            Text[] copy = card.Cast<Transform>().Select(child => child.GetComponent<Text>())
                .Where(text => text != null).ToArray();
            Assert.That(copy, Has.Length.EqualTo(2), "A heading and a message.");
            Assert.That(copy[0].fontSize, Is.EqualTo(29));
            Assert.That(copy[0].rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 124f)));
            Assert.That(copy[0].rectTransform.sizeDelta, Is.EqualTo(new Vector2(426f, 42f)));
            Assert.That(copy[1].fontSize, Is.EqualTo(19));
            Assert.That(copy[1].rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 70f)));
            Assert.That(copy[1].rectTransform.sizeDelta, Is.EqualTo(new Vector2(426f, 46f)));
            Button exit = PauseRow(card, "M00 pause return");
            bool confirming = !PauseRow(card, "M00 pause audio").gameObject.activeSelf;
            var rows = new[]
            {
                (Name: "M00 pause resume", Y: 3f), (Name: "M00 pause audio", Y: -52f),
                (Name: "M00 pause text speed", Y: -107f), (Name: "M00 pause return", Y: confirming ? -57f : -162f),
            };
            foreach (var row in rows)
            {
                Button button = PauseRow(card, row.Name);
                var rect = (RectTransform)button.transform;
                Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(326f, 46f)), row.Name);
                Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(0f, row.Y)), row.Name);
                Assert.That(button.GetComponentInChildren<Text>(true).fontSize, Is.EqualTo(21), row.Name);
            }
            Assert.That(exit.gameObject.activeSelf, Is.True);
        }

        // The open pause card on a phone held upright, as laid out now
        // (the caller lays it out; the first open must not need a turn).
        private static void AssertPhonePause(M00MemorialSquare memorial, float aspect)
        {
            Assert.That(M00MemorialSquare.NarrowPortrait(aspect), Is.True, aspect.ToString());
            RectTransform shield = PauseShield(memorial);
            Assert.That(shield.childCount, Is.EqualTo(1), "Only the card stands on the shield.");
            var card = (RectTransform)shield.Find("M00 pause card");
            bool confirming = !PauseRow(card, "M00 pause audio").gameObject.activeSelf;
            Assert.That(PauseRow(card, "M00 pause text speed").gameObject.activeSelf, Is.EqualTo(!confirming));
            M00MemorialSquare.PauseLayout layout = M00MemorialSquare.NarrowPortraitPause(aspect, confirming);
            Assert.That(card.sizeDelta, Is.EqualTo(layout.Card.size), "The card has its phone size.");
            Assert.That(card.anchoredPosition, Is.EqualTo(layout.Card.center));
            Rect cardRect = new Rect(-0.5f * card.sizeDelta, card.sizeDelta);

            // Rows: thumb height, apart, in order, inside the card.
            string[] names = confirming
                ? new[] { "M00 pause resume", "M00 pause return" }
                : new[] { "M00 pause resume", "M00 pause audio", "M00 pause text speed", "M00 pause return" };
            Rect[] rows = names.Select(name => OwnRect((RectTransform)PauseRow(card, name).transform)).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                Assert.That(rows[i].height, Is.GreaterThanOrEqualTo(132f), names[i]);
                if (i > 0)
                    Assert.That(rows[i - 1].yMin - rows[i].yMax, Is.GreaterThanOrEqualTo(12f), names[i]);
            }

            Text[] copy = card.Cast<Transform>().Select(child => child.GetComponent<Text>())
                .Where(text => text != null).ToArray();
            Assert.That(copy, Has.Length.EqualTo(2), "A heading and a message.");
            Text heading = copy[0], message = copy[1];
            Rect[] parts = new[] { OwnRect(heading.rectTransform), OwnRect(message.rectTransform) }
                .Concat(rows).ToArray();
            for (int i = 0; i < parts.Length; i++)
            for (int j = i + 1; j < parts.Length; j++)
                Assert.That(parts[i].Overlaps(parts[j]), Is.False, "Pause parts " + i + "/" + j + " overlap.");

            // Nothing but the shield reaches outside the card.
            foreach (RectTransform child in card.GetComponentsInChildren<RectTransform>())
            {
                if (child == card)
                    continue;
                Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(card, child);
                Assert.That(Inside(cardRect, Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y)), Is.True,
                    child.name + " stays inside the pause card.");
            }
            Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
            Rect onScreen = new Rect(cardRect.position + card.anchoredPosition, cardRect.size);
            Assert.That(Mathf.Min(onScreen.xMin + half.x, half.x - onScreen.xMax,
                onScreen.yMin + half.y, half.y - onScreen.yMax), Is.GreaterThanOrEqualTo(24f));

            // M00's phone type, fully shown.
            Canvas.ForceUpdateCanvases();
            Text[] texts = card.GetComponentsInChildren<Text>().ToArray();
            Assert.That(heading.fontSize, Is.EqualTo(M00MemorialSquare.NarrowPortraitTitleSize));
            Assert.That(texts.Count(text => text.fontSize == M00MemorialSquare.NarrowPortraitTitleSize),
                Is.EqualTo(1), "One heading.");
            Assert.That(heading.text, Is.Not.Empty);
            Assert.That(heading.text, Is.Not.EqualTo(message.text), "The heading does not repeat the message.");
            foreach (Text text in texts)
            {
                Assert.That(text.text, Is.Not.Empty, text.transform.parent.name);
                Assert.That(text.text, Does.Not.Contain("m00.memorial."), "Raw key: " + text.text);
                if (text != heading)
                    Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(M00MemorialSquare.NarrowPortraitTextSize),
                        text.text);
                Assert.That(text.resizeTextForBestFit ? text.resizeTextMinSize : text.fontSize,
                    Is.GreaterThanOrEqualTo(24), "Best fit keeps phone type: " + text.text);
                TextGenerator actual = text.cachedTextGenerator;
                TextGenerationSettings settings = text.GetGenerationSettings(text.rectTransform.rect.size);
                float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
                int used = text.resizeTextForBestFit ? actual.fontSizeUsedForBestFit : Mathf.RoundToInt(text.fontSize * scale);
                Assert.That(used / scale, Is.GreaterThanOrEqualTo(text.resizeTextMinSize - 1f),
                    "Drawn at phone size: " + text.text);
                settings.resizeTextForBestFit = false;
                settings.fontSize = text.resizeTextForBestFit ? Mathf.RoundToInt(used / scale) : text.fontSize;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                var unclipped = new TextGenerator();
                Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(text), settings), Is.True, text.text);
                Assert.That(actual.characterCountVisible, Is.GreaterThan(0), text.text);
                Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                    "Every character shows: " + text.text);
            }
        }

        // 16:9 -> phone -> 16:9 -> phone while paused: the card follows each
        // turn, the selected row stays selected and confirming keeps Sound
        // and Text speed hidden.
        private static void AssertPauseSurvivesTurns(M00MemorialSquare memorial, GameObject selected, bool confirming)
        {
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(selected));
            AssertLandscapePauseUnchanged(memorial);
            foreach (float aspect in new[] { 16f / 9f, PhoneAspect, 3f / 4f, 16f / 9f, PhoneAspect })
            {
                memorial.LayoutForViewportAspect(aspect);
                if (M00MemorialSquare.NarrowPortrait(aspect))
                    AssertPhonePause(memorial, aspect);
                else if (M00MemorialSquare.TabletPortrait(aspect))
                {
                    var tablet = (RectTransform)PauseShield(memorial).Find("M00 pause card");
                    Assert.That(tablet.sizeDelta, Is.EqualTo(new Vector2(600f, 485f)), "The card follows a tablet turn.");
                    Assert.That(((RectTransform)PauseRow(tablet, "M00 pause resume").transform).sizeDelta.y,
                        Is.EqualTo(57.5f).Within(0.01f));
                }
                else
                    AssertLandscapePauseUnchanged(memorial);
                var card = (RectTransform)PauseShield(memorial).Find("M00 pause card");
                Assert.That(PauseRow(card, "M00 pause audio").gameObject.activeSelf, Is.EqualTo(!confirming));
                Assert.That(PauseRow(card, "M00 pause text speed").gameObject.activeSelf, Is.EqualTo(!confirming));
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(selected),
                    "A turn keeps the selected row at " + aspect);
            }
            memorial.LayoutForViewportAspect(9f / 16f);
            AssertPhonePause(memorial, 9f / 16f);
            AssertLandscapePauseUnchanged(memorial);
            memorial.LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
        }

        // The first pause in a freshly opened M00 on a phone held upright:
        // the lazily built card is laid out at once, Continue (Esc, B, a tap)
        // resumes and gives focus back, navigation is unchanged, and Return
        // only confirms on a later frame. The editor screen keeps its own
        // shape, so the phone layout is applied again before each check.
        private static IEnumerator ExercisePhonePause(M00MemorialSquare memorial, RpgTitleEntrance entrance,
            InputTestFixture input, Keyboard keys, Gamepad gamepad, string language, bool leaveByReturn)
        {
            var canvas = memorial.GetComponentsInChildren<Canvas>(true)
                .Single(candidate => candidate.gameObject.name == "M00 memorial square canvas");
            Assert.That(canvas.transform.Find("M00 pause menu"), Is.Null, "The pause card is built on first open.");
            GameObject focus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            MethodInfo openPause = typeof(M00MemorialSquare).GetMethod("OpenPause",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(openPause, Is.Not.Null);
            memorial.LayoutForViewportAspect(PhoneAspect);
            openPause.Invoke(memorial, null);
            AssertPhonePause(memorial, PhoneAspect);
            RectTransform card = (RectTransform)PauseShield(memorial).Find("M00 pause card");
            Button resume = PauseRow(card, "M00 pause resume");
            Button audio = PauseRow(card, "M00 pause audio");
            Button textSpeed = PauseRow(card, "M00 pause text speed");
            Button exit = PauseRow(card, "M00 pause return");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(resume.gameObject));
            Text heading = card.Cast<Transform>().Select(child => child.GetComponent<Text>()).First(text => text != null);
            if (language == "zh")
                Assert.That(heading.text, Does.Match("[\\u4e00-\\u9fff]"), "The Chinese capture shows Chinese.");
            RpgFrameCapture.CaptureStoryCanvasAt(canvas, "m00-pause-phone-" + language, 960, 2400);
            AssertLandscapePauseUnchanged(memorial);
            memorial.LayoutForViewportAspect(PhoneAspect);
            AssertPhonePause(memorial, PhoneAspect);

            Assert.That(resume.navigation.selectOnDown, Is.SameAs(audio));
            Assert.That(audio.navigation.selectOnDown, Is.SameAs(textSpeed));
            Assert.That(textSpeed.navigation.selectOnDown, Is.SameAs(exit));
            Assert.That(exit.navigation.selectOnDown, Is.SameAs(resume));
            Assert.That(resume.navigation.selectOnUp, Is.SameAs(exit));

            // Continue by Esc, by B and by a tap: each resumes and gives
            // focus back to what had it before the pause.
            GameObject expectedFocus = focus != null && focus.activeInHierarchy ? focus : null;
            for (int way = 0; way < 3; way++)
            {
                yield return null;
                memorial.LayoutForViewportAspect(PhoneAspect);
                AssertPhonePause(memorial, PhoneAspect);
                if (way == 0)
                {
                    input.Press(keys.escapeKey);
                    yield return null;
                    input.Release(keys.escapeKey);
                }
                else if (way == 1)
                {
                    input.Press(gamepad.buttonEast);
                    yield return null;
                    input.Release(gamepad.buttonEast);
                }
                else
                {
                    resume.onClick.Invoke();
                }
                yield return null;
                Assert.That(resume.gameObject.activeInHierarchy, Is.False, "Continue resumes (" + way + ").");
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(expectedFocus),
                    "Continue gives focus back (" + way + ").");
                input.Press(keys.escapeKey);
                yield return null;
                input.Release(keys.escapeKey);
                yield return null;
                Assert.That(resume.gameObject.activeInHierarchy, Is.True, "Esc pauses again (" + way + ").");
            }
            memorial.LayoutForViewportAspect(PhoneAspect);
            AssertPhonePause(memorial, PhoneAspect);
            if (!leaveByReturn)
                yield break;

            exit.onClick.Invoke();
            Assert.That(entrance.MemorialSquareOpen, Is.True, "The first Return only asks for confirmation.");
            Assert.That(audio.gameObject.activeInHierarchy || textSpeed.gameObject.activeInHierarchy, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(resume.gameObject));
            Assert.That(resume.navigation.selectOnDown, Is.SameAs(exit));
            AssertPhonePause(memorial, PhoneAspect);
            exit.onClick.Invoke();
            Assert.That(entrance.MemorialSquareOpen, Is.True, "Same-frame Submit must not also confirm.");
            yield return null;
            memorial.LayoutForViewportAspect(PhoneAspect);
            AssertPhonePause(memorial, PhoneAspect);
            exit.onClick.Invoke();
            Assert.That(entrance.MemorialSquareOpen, Is.False, "Return confirms on a later frame.");
        }

        // Between M00 and M01, and between M01 and the dock, the player walks
        // through the real town. Knocking works only at the target door.
        private static IEnumerator WalkThroughLinchaoAndKnock(M00MemorialSquare memorial,
            InputTestFixture input, Keyboard keys, string capture)
        {
            var continuation = memorial.GetComponent<ReturnOpeningContinuation>();
            Assert.That(continuation, Is.Not.Null);
            LinchaoTownWalk walk = continuation.ActiveTownWalk;
            Assert.That(walk, Is.Not.Null, "The next scene is reached on foot through Linchao.");
            Assert.That(walk.CanArrive, Is.False, "The walk starts away from the next door.");
            input.Press(keys.eKey);
            yield return null;
            input.Release(keys.eKey);
            yield return null;
            Assert.That(walk.HasArrived, Is.False, "Knocking does nothing away from the door.");

            Vector2 before = walk.WalkerPosition;
            input.Press(keys.aKey);
            for (int i = 0; i < 8; i++)
                yield return null;
            input.Release(keys.aKey);
            yield return null;
            Assert.That(walk.WalkerPosition, Is.Not.EqualTo(before), "Real input walks the player through town.");

            walk.PlaceAtTarget();
            yield return null;
            Assert.That(walk.CanArrive, Is.True);
            Assert.That(walk.ObjectiveText, Is.Not.Empty);
            Canvas walkCanvas = walk.GetComponentInChildren<Canvas>();
            RpgFrameCapture.CaptureStoryCanvas(walkCanvas, capture);
            input.Press(keys.eKey);
            yield return null;
            input.Release(keys.eKey);
            yield return null;
            Assert.That(continuation.ActiveTownWalk, Is.Null, "Knocking at the door opens the next scene.");
        }

        // M02 walks on through the same held town between its places: the
        // scene steps aside, the player walks, and the next scene opens on
        // location on arrival in that place's light.
        private static IEnumerator WalkOnThroughLinchao(M00MemorialSquare memorial, string canvasName,
            LinchaoTimeOfDay light, string capture, bool throughWarehouseFight = false)
        {
            var continuation = memorial.GetComponent<ReturnOpeningContinuation>();
            LinchaoTownWalk walk = continuation.ActiveSceneBackdrop;
            Assert.That(walk, Is.Not.Null, "M02 walks on through the same town.");
            Assert.That(walk.IsHolding, Is.False, "The player walks to the next place.");
            Assert.That(walk.CanArrive, Is.False, "The next place is a walk away.");
            Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
            Assert.That(walk.World.TimeOfDay, Is.EqualTo(light));
            Assert.That(memorial.GetComponentsInChildren<Canvas>().Any(canvas =>
                canvas.gameObject.name == canvasName), Is.False, canvasName + " opens on arrival.");
            walk.PlaceAtTarget();
            yield return null;
            Assert.That(walk.CanArrive, Is.True);
            Assert.That(walk.ObjectiveText, Is.Not.Empty);
            RpgFrameCapture.CaptureStoryCanvas(walk.GetComponentInChildren<Canvas>(), capture);
            Assert.That(walk.TryArrive(), Is.True);
            if (throughWarehouseFight)
            {
                // Three thieves are at Qi Que's crates first (FUN-001): fight them off.
                float arrival = Time.realtimeSinceStartup + 4f;
                while (continuation.ActiveWarehouseFight == null && Time.realtimeSinceStartup < arrival)
                    yield return null;
                M02WarehouseFight fight = continuation.ActiveWarehouseFight;
                Assert.That(fight, Is.Not.Null, "The night thieves are at the warehouse door.");
                yield return M02WarehouseFightTests.FightThrough(fight, M02WarehouseFightTests.ClearFirst, viaUi: false);
                Assert.That(fight.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won), fight.Runner.Describe());
                RpgSkirmishView view = fight.View;
                yield return RC05MountainSkirmishTests.WaitFor(() => view.Commands[0].gameObject.activeSelf, 5,
                    "the go-on button", fight.Runner);
                RC05MountainSkirmishTests.SubmitBattleButton(view.Commands[0]);
                Assert.That(continuation.ActiveWarehouseFight, Is.Null);
            }
            float deadline = Time.realtimeSinceStartup + 4f;
            while ((!walk.IsHolding || !memorial.GetComponentsInChildren<Canvas>().Any(canvas =>
                       canvas.gameObject.name == canvasName)) && Time.realtimeSinceStartup < deadline)
                yield return null;
            AssertSceneOnLocation(memorial, canvasName, capture + "-on-location");
        }

        // M03 is reached on foot: down the camp road to Lu Jun's roll table,
        // where the conversation plays on location over the old guard camp.
        private static IEnumerator WalkIntoLuJunsCamp(M00MemorialSquare memorial, string capture)
        {
            var continuation = memorial.GetComponent<ReturnOpeningContinuation>();
            OldGuardCampWalk walk = continuation.ActiveCampWalk;
            Assert.That(walk, Is.Not.Null, "Lu Jun's camp is reached on foot.");
            Assert.That(walk.CanArrive, Is.False, "The walk starts on the camp road.");
            Assert.That(continuation.ActiveLuJun, Is.Null);
            walk.PlaceAtTarget();
            yield return null;
            Assert.That(walk.CanArrive, Is.True);
            Assert.That(walk.ObjectiveText, Is.Not.Empty);
            RpgFrameCapture.CaptureStoryCanvas(walk.GetComponentInChildren<Canvas>(), capture);
            Assert.That(walk.TryArrive(), Is.True);
            float deadline = Time.realtimeSinceStartup + 4f;
            while (continuation.ActiveLuJun == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(continuation.ActiveLuJun, Is.Not.Null, "Arriving at the table opens M03.");
            Assert.That(continuation.ActiveLuJun.OnLocation, Is.True);
            Assert.That(walk.IsHolding, Is.True);
            Assert.That(walk.World.HostsScene, Is.True);
            Canvas canvas = NamedCanvas(memorial, "M03 Lu Jun camp canvas");
            Image backdropImage = canvas.transform.Find("M03 Lu Jun camp canvas backdrop").GetComponent<Image>();
            Assert.That(backdropImage.color.a, Is.EqualTo(0f), "The camp shows through the M03 canvas.");
            RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-lu-jun-on-location-live");
        }

        private static void AssertAndCaptureHarborWarrant(Canvas canvas)
        {
            string priorLanguage = RpgUiLocalization.Language;
            var pager = canvas.GetComponentsInChildren<RpgDialoguePager>().Single();
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertRenderedWarrantPages(canvas, pager, "m02-harbor-warrant-en", 0,
                    "ransom warrant from Jingwan", "bonded laborers", "inspection ship", "Yi Lei");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertRenderedWarrantPages(canvas, pager, "m02-harbor-warrant-zh", 4,
                    "镜湾赎人文书", "债工", "监察船", "伊蕾");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(priorLanguage);
            }

            // Restore the player's language and finish the reading path before
            // the caller invokes the office choice. Footer space can add pages.
            pager.Sync();
            int pressBudget = 2 * pager.PageCount + 1;
            while (pager.IsReading && pressBudget-- > 0)
            {
                Assert.That(pager.NextButton.IsActive() && pager.NextButton.IsInteractable(), Is.True);
                pager.NextButton.onClick.Invoke();
            }
            Assert.That(pager.IsReading, Is.False, "Office choices must follow completed reading.");
        }

        private static void AssertRenderedWarrantPages(Canvas canvas, RpgDialoguePager pager,
            string capture, int minimumLines, params string[] terms)
        {
            Canvas.ForceUpdateCanvases();
            pager.Sync();
            Assert.That(pager.PageIndex, Is.Zero, "A language change starts the translated dialogue.");
            string rendered = string.Empty;
            int lines = 0;
            int budget = pager.PageCount;
            while (budget-- > 0)
            {
                pager.RevealPage();
                Canvas.ForceUpdateCanvases();
                Text warrant = pager.PageText;
                Assert.That(warrant.isActiveAndEnabled && !warrant.canvasRenderer.cull, Is.True);
                Assert.That(warrant.text, Is.Not.Empty);
                rendered += warrant.text + "\n";
                lines += warrant.cachedTextGenerator.lineCount;
                RpgFrameCapture.CaptureStoryCanvas(canvas,
                    pager.PageIndex == 0 ? capture : capture + "-page-" + (pager.PageIndex + 1));

                if (terms.All(term => rendered.Contains(term)))
                    break;
                if (!pager.HasMorePages)
                    break;
                int previous = pager.PageIndex;
                Assert.That(pager.NextButton.IsActive() && pager.NextButton.IsInteractable(), Is.True);
                pager.NextButton.onClick.Invoke();
                Assert.That(pager.PageIndex, Is.EqualTo(previous + 1),
                    "The visible reading control must reach the next page.");
            }
            foreach (string term in terms)
                Assert.That(rendered, Does.Contain(term), "All warrant facts must appear on drawn pages.");
            Assert.That(lines, Is.GreaterThanOrEqualTo(minimumLines),
                "Long Chinese warrant copy must wrap into readable clauses rather than shrink.");
        }

        private static void ReadDockDialogue(M00MemorialSquare memorial)
        {
            var canvas = NamedCanvas(memorial, "M01 dock briefing canvas");
            var pager = canvas.GetComponentInChildren<RpgDialoguePager>();
            Assert.That(pager, Is.Not.Null);
            pager.Sync();
            int pressBudget = 2 * pager.PageCount + 1;
            while (pager.IsReading && pressBudget-- > 0)
            {
                Assert.That(pager.NextButton.IsActive() && pager.NextButton.IsInteractable(), Is.True,
                    "Only the reading control should advance Qi Que's pending dialogue.");
                Assert.That(EventSystem.current.currentSelectedGameObject,
                    Is.SameAs(pager.NextButton.gameObject), "Focus stays on reading until the choices are available.");
                pager.NextButton.onClick.Invoke();
            }
            Assert.That(pager.IsReading, Is.False, "Every page must finish before the route choice or departure.");
        }

        private static IEnumerator VisitHarborThroughTheWarehouse(M00MemorialSquare memorial,
            InputTestFixture input, Keyboard keys)
        {
            var variables = Maki.Game.Variables;
            var continuation = memorial.GetComponent<ReturnOpeningContinuation>();
            variables.Set(M02OfficialDockFacts.LivingRegistrationStampedKey, 1);
            variables.Set(M02MissingReturnFacts.ApprovalKey, 1);
            variables.Set(M02BridgeEvidenceFacts.EvidenceKey, (int)M02BridgeEvidence.ThirdBellSignal);

            ReadDockDialogue(memorial);
            NamedButton(memorial, "M01 dock option 2").onClick.Invoke();
            ReadDockDialogue(memorial);
            NamedButton(memorial, "M01 dock continue").onClick.Invoke();
            ReadDockDialogue(memorial);
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.EqualTo(NamedButton(memorial, "M01 dock option 0").gameObject));
            for (int route = 0; route < 3; route++)
            {
                var lead = NamedButton(memorial, "M01 dock option " + route);
                Assert.That(lead.IsInteractable(), Is.True);
                lead.onClick.Invoke();
                ReadDockDialogue(memorial);
            }
            Assert.That(variables.GetInt(M01HomecomingResponse.PensionChoiceKey), Is.EqualTo(3));

            var leave = NamedButton(memorial, "M01 dock continue");
            Assert.That(leave.IsInteractable(), Is.True);
            leave.onClick.Invoke();
            yield return null;
            // M02 plays in town: up from the warehouse to the harbor office.
            yield return WalkThroughLinchaoAndKnock(memorial, input, keys, "m02-walk-to-harbor-office");
            AssertSceneOnLocation(memorial, "M02 harbor desk canvas", "m02-harbor-office-on-location-live");
            Assert.That(continuation.ActiveSceneBackdrop.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
            Assert.That(M02OfficialDockFacts.TryReadEffective(out bool official), Is.True);
            Assert.That(official, Is.False, "An earlier replay stamp cannot approve this visit.");
            Assert.That(M02BridgeEvidenceFacts.TryRead(out M02BridgeEvidence observed), Is.True);
            Assert.That(observed, Is.EqualTo(M02BridgeEvidence.None));
            Assert.That(memorial.GetComponentsInChildren<Button>().Any(button =>
                button.gameObject.name == "M02 office action 0"), Is.False,
                "Asking for missing-return review does not enable living registration.");
            AssertAndCaptureHarborWarrant(NamedCanvas(memorial, "M02 harbor desk canvas"));
            NamedButton(memorial, "M02 office action 1").onClick.Invoke();
            NamedButton(memorial, "M02 harbor leave").onClick.Invoke();
            yield return null;
            Assert.That(M02QiQueDebtFacts.TryRead(out bool debtKnown), Is.True);
            Assert.That(debtKnown, Is.True);

            // Down to the old bridge keeper at the ferry warehouse.
            yield return WalkOnThroughLinchao(memorial, "M02 bridge evidence canvas",
                LinchaoTimeOfDay.Day, "m02-walk-to-ferry-warehouse");
            NamedButton(memorial, "M02 evidence 0").onClick.Invoke();
            M02BridgeEvidenceFacts.TryRead(out observed);
            Assert.That(observed, Is.EqualTo(M02BridgeEvidence.CleanCableCut),
                "An inspected clue must reach the story store before leaving the warehouse.");
            NamedButton(memorial, "M02 continue").onClick.Invoke();
            // To the archive behind the office at dusk.
            yield return WalkOnThroughLinchao(memorial, "M02 bridge evidence canvas",
                LinchaoTimeOfDay.Dusk, "m02-walk-to-archive");
            NamedButton(memorial, "M02 evidence 0").onClick.Invoke();
            NamedButton(memorial, "M02 continue").onClick.Invoke();
            yield return null;
            // Round to Han Qiao's lit door in the front hall.
            yield return WalkOnThroughLinchao(memorial, "M02 missing-return canvas",
                LinchaoTimeOfDay.Dusk, "m02-walk-to-front-hall");

            Assert.That(memorial.GetComponentsInChildren<Button>().Any(button =>
                button.gameObject.name == "M02 stamp approved review"), Is.False);
            NamedButton(memorial, "M02 ask for review").onClick.Invoke();
            M02OfficialDockFacts.TryReadEffective(out official);
            Assert.That(official, Is.False, "Requesting review never unlocks an official ship.");
            NamedButton(memorial, "M02 stamp approved review").onClick.Invoke();
            NamedButton(memorial, "M02 return to harbor").onClick.Invoke();
            yield return null;

            Assert.That(M02OfficialDockFacts.TryReadEffective(out official), Is.True);
            Assert.That(official, Is.True);
            Assert.That(M02MissingReturnFacts.TryReadApproved(out bool approved), Is.True);
            Assert.That(approved, Is.True);
            Assert.That(variables.GetInt(M02OfficialDockFacts.LivingRegistrationStampedKey), Is.Zero);
            Assert.That(variables.GetInt(M01HomecomingResponse.PensionChoiceKey),
                Is.EqualTo(3), "M02 must retain the actual choice made in West Lane.");
            M02BridgeEvidenceFacts.TryRead(out observed);
            Assert.That(observed, Is.EqualTo(M02BridgeEvidence.CleanCableCut |
                M02BridgeEvidence.WarReportDraft));

            // Night falls on the walk back to Qi Que's dock warehouse.
            yield return WalkOnThroughLinchao(memorial, "M02 Qi Que warehouse canvas",
                LinchaoTimeOfDay.Night, "m02-walk-to-qi-que-at-night", throughWarehouseFight: true);

            // M02 now continues to the night warehouse before returning to Entry.
            // Asking Han Qiao about the loan must be the only reason Qi Que
            // discloses it; the office result has already been persisted.
            Button nightContinue = NamedButton(memorial, "M02 Qi Que continue");
            Assert.That(nightContinue.gameObject.activeInHierarchy, Is.True);
            Assert.That(memorial.GetComponentsInChildren<Text>().Any(text =>
                text.text.Contains("Qi Que is about to offer another osmanthus cake")), Is.True);
            nightContinue.onClick.Invoke();
            Assert.That(memorial.GetComponentsInChildren<Text>().Any(text =>
                text.text.Contains("mortgaged")), Is.True);
            Assert.That(memorial.GetComponentsInChildren<Button>().Any(button =>
                button.gameObject.name == "M02 office action 1"), Is.False,
                "The earlier office choices cannot remain actionable at night.");
            nightContinue.onClick.Invoke();
            nightContinue.onClick.Invoke();
            Assert.That(memorial.GetComponentsInChildren<Text>().Any(text =>
                text.text.Contains("made up your mind")), Is.True,
                "Reading Qi Que's chart must not silently select the route.");
            nightContinue.onClick.Invoke();
            M03LiveCoastHandoffTests.SkipThePlaybill(continuation);
            yield return null;
            Assert.That(continuation.ActiveSceneBackdrop, Is.Null, "Leaving Qi Que leaves Linchao.");
            yield return WalkIntoLuJunsCamp(memorial, "m03-walk-into-camp");

            // The current opening now leads to Lu Jun's camp instead of
            // returning to Entry as soon as Qi Que's night conversation ends.
            // Finish the real UGUI handoff and assert the chosen voyage is
            // persisted, rather than weakening the old Entry assertion.
            Button campRoll = NamedButton(memorial, "M03 Lu Jun advance");
            Assert.That(campRoll.gameObject.activeInHierarchy, Is.True);
            for (int beat = 0; beat < 6 && campRoll.gameObject.activeInHierarchy; beat++)
                campRoll.onClick.Invoke();
            Assert.That(campRoll.gameObject.activeInHierarchy, Is.False,
                "The shore roll must finish before Lu Jun offers dialogue choices.");
            NamedButton(memorial, "M03 Lu Jun option 2").onClick.Invoke();
            Button officialRoute = NamedButton(memorial, "M03 Lu Jun option 2");
            Assert.That(officialRoute.gameObject.activeInHierarchy, Is.True,
                "The stamped M02 approval must unlock Han Qiao's official route.");
            officialRoute.onClick.Invoke();
            yield return null;
            Assert.That(M03LuJunFacts.TryRead(out M03LuConfession confession,
                out M03SecrecyAnswer secrecy, out M03VoyageChoice? voyage), Is.True);
            Assert.That(confession, Is.EqualTo(M03LuConfession.NotAsked));
            Assert.That(secrecy, Is.EqualTo(M03SecrecyAnswer.NotTriggered));
            Assert.That(voyage, Is.EqualTo(M03VoyageChoice.HanQiaoOfficial));

            // M03 has now handed off to the real M04 dockside farewell.
            // The opening must remain active until the player actually
            // takes Xiaodou's sweet, chooses a reply, and says goodbye.
            Button farewellAdvance = NamedButton(memorial, "M04 Xiaodou advance");
            Assert.That(farewellAdvance.gameObject.activeInHierarchy, Is.True);
            Assert.That(variables.GetInt(M04XiaodouFarewellFacts.RealLineKey), Is.Zero,
                "A new voyage must not inherit the prior departure's answer.");

            farewellAdvance.onClick.Invoke();
            Assert.That(farewellAdvance.gameObject.activeInHierarchy, Is.False,
                "Taking the sweet is not the same as choosing what to teach.");
            Assert.That(variables.GetInt(M04XiaodouFarewellFacts.RealLineKey), Is.Zero);
            Button teachRealLine = NamedButton(memorial, "M04 Xiaodou choice 0");
            Assert.That(teachRealLine.gameObject.activeInHierarchy, Is.True);
            teachRealLine.onClick.Invoke();
            Assert.That(variables.GetInt(M04XiaodouFarewellFacts.RealLineKey), Is.Zero,
                "An unfinished farewell must not persist its answer.");
            Assert.That(farewellAdvance.gameObject.activeInHierarchy, Is.True);
            farewellAdvance.onClick.Invoke();
            yield return null;
            Assert.That(variables.GetInt(M04XiaodouFarewellFacts.RealLineKey), Is.EqualTo(1),
                "The true line must be recorded before the cup farewell.");

            Button cupAdvance = NamedButton(memorial, "M04 Qi cup continue");
            Assert.That(cupAdvance.gameObject.activeInHierarchy, Is.True);
            Assert.That(variables.GetInt(M04QiQueCupFacts.CupCarriedKey), Is.Zero,
                "The new voyage must not keep an old carried-cup flag.");
            cupAdvance.onClick.Invoke();
            Assert.That(cupAdvance.gameObject.activeInHierarchy, Is.False,
                "Inspecting the cup is not the same as accepting it.");
            NamedButton(memorial, "M04 Qi cup choice 1").onClick.Invoke();
            Assert.That(variables.GetInt(M04QiQueCupFacts.CupCarriedKey), Is.Zero);
            cupAdvance.onClick.Invoke();
            yield return null;
            Assert.That(variables.GetInt(M04QiQueCupFacts.CupCarriedKey), Is.EqualTo(1),
                "Only the completed physical handover writes the cup fact.");

            // The new live M04 opening continues to a route-specific dock
            // preflight. It may not return to Entry until the player has
            // actually heard all three checks; preflight itself cannot sail.
            Button preflight = NamedButton(memorial, "M04 dock preflight advance");
            Assert.That(preflight.gameObject.activeInHierarchy, Is.True);
            Assert.That(variables.GetInt(M04DepartureFacts.ConfirmedKey), Is.Zero);
            Assert.That(variables.GetInt(M04DepartureFacts.SailedKey), Is.Zero);
            preflight.onClick.Invoke();
            Assert.That(preflight.gameObject.activeInHierarchy, Is.True);
            preflight.onClick.Invoke();
            Assert.That(preflight.gameObject.activeInHierarchy, Is.True);
            preflight.onClick.Invoke();
            yield return null;
            Assert.That(continuation.ActiveDockVerification, Is.Not.Null,
                "Reading the preflight must open the official route's physical verification.");
            Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
            Assert.That(variables.GetInt(M04DepartureFacts.ConfirmedKey), Is.Zero);
            Assert.That(variables.GetInt(M04DepartureFacts.SailedKey), Is.Zero,
                "Reading the preflight cannot create a cast-off fact.");
        }

        private static Canvas NamedCanvas(M00MemorialSquare memorial, string name)
        {
            return memorial.GetComponentsInChildren<Canvas>()
                .Single(canvas => canvas.gameObject.name == name);
        }

        // The door scene plays where the player stands: the walk's town stays
        // on screen behind a transparent scene canvas, framed for the box.
        private static void AssertSceneOnLocation(M00MemorialSquare memorial, string canvasName, string capture)
        {
            var continuation = memorial.GetComponent<ReturnOpeningContinuation>();
            LinchaoTownWalk backdrop = continuation.ActiveSceneBackdrop;
            Assert.That(backdrop, Is.Not.Null, canvasName + " plays on location in Linchao.");
            Assert.That(backdrop.IsHolding, Is.True);
            Assert.That(backdrop.World, Is.Not.Null);
            Assert.That(backdrop.World.HostsScene, Is.True);
            Canvas canvas = NamedCanvas(memorial, canvasName);
            Image backdropImage = canvas.transform.Find(canvasName + " backdrop").GetComponent<Image>();
            Assert.That(backdropImage.color.a, Is.EqualTo(0f), "The town shows through the scene canvas.");
            RpgFrameCapture.CaptureStoryCanvas(canvas, capture);
        }

        // Whoever the door scene is with waits beside the player, who turns
        // to them (LinchaoDoorCast).
        private static void AssertDoorCast(M00MemorialSquare memorial, string key)
        {
            LinchaoTownWalk backdrop = memorial.GetComponent<ReturnOpeningContinuation>().ActiveSceneBackdrop;
            Assert.That(backdrop, Is.Not.Null);
            SpriteRenderer speaker = backdrop.World.ResidentAt(key);
            Assert.That(speaker, Is.Not.Null, key + " waits at the door.");
            Assert.That(speaker.gameObject.activeInHierarchy && speaker.enabled, Is.True, key);
            Assert.That(backdrop.PlayerFacing, Is.EqualTo(RpgHeroFacing.Side), "The player turns to " + key + ".");
        }

        private static Button NamedButton(M00MemorialSquare memorial, string name)
        {
            return memorial.GetComponentsInChildren<Button>()
                .Single(button => button.gameObject.name == name);
        }

        // The objective plate is HUD and keeps to the real top-right corner
        // of the screen: 16:9, 21:9, 4:3 and a 320x800 phone held upright.
        private static void CaptureObjectivePlateAtScreenCorner(M00MemorialSquare memorial, string language)
        {
            var canvas = memorial.GetComponentsInChildren<Canvas>(true)
                .Single(candidate => candidate.gameObject.name == "M00 memorial square canvas");
            RectTransform authored = MemorialView(memorial);
            var plate = (RectTransform)authored.Find("M00 objective plate");
            Text objective = authored.Find("M00 objective").GetComponent<Text>();
            Assert.That(plate.gameObject.activeInHierarchy, Is.True);
            Assert.That(objective.text, Is.Not.Empty);
            if (language == "zh")
                Assert.That(objective.text, Does.Match("[\\u4e00-\\u9fff]"),
                    "The Chinese capture must show the Chinese objective.");
            foreach (var shape in new[]
            {
                (Width: 960, Height: 540, Name: "16x9"), (Width: 1280, Height: 540, Name: "21x9"),
                (Width: 960, Height: 720, Name: "4x3"), (Width: 960, Height: 2400, Name: "portrait"),
            })
            {
                float aspect = (float)shape.Width / shape.Height;
                memorial.LayoutForViewportAspect(aspect);
                Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect) / authored.localScale.x;
                Rect rect = HudRect(authored, plate);
                Assert.That(half.x - rect.xMax, Is.InRange(6f, 16f), shape.Name);
                Assert.That(half.y - rect.yMax, Is.InRange(6f, 16f), shape.Name);
                Assert.That(objective.fontSize, Is.EqualTo(M00MemorialSquare.NarrowPortrait(aspect)
                    ? M00MemorialSquare.NarrowPortraitTextSize : 14), shape.Name);
                RpgFrameCapture.CaptureStoryCanvasAt(canvas,
                    "m00-objective-screen-corner-" + language + "-" + shape.Name, shape.Width, shape.Height);
            }
            memorial.LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
        }

        [UnityTest]
        public IEnumerator MemorialOpeningIsChainedOnlyAfterTheEarnedThirdBell()
        {
            // Do not keep an InputTestFixture across EnterPlayMode's domain
            // reload; a pre-reload object can turn into a null test runtime.
            InputTestFixture input = null;
            bool inputReady = false;
            string originalLanguage = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                yield return new EnterPlayMode(expectDomainReload: true);
                yield return null;
                originalLanguage = RpgUiLocalization.Language;
                input = new InputTestFixture();
                input.Setup();
                inputReady = true;
                Keyboard keys = InputSystem.AddDevice<Keyboard>();
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                float entranceDeadline = Time.realtimeSinceStartup + 8f;
                RpgTitleEntrance entrance = null;
                while (entrance == null && Time.realtimeSinceStartup < entranceDeadline)
                {
                    yield return null;
                    entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
                }
                Assert.That(entrance, Is.Not.Null);

                var currentPrelude = typeof(RpgTitleEntrance).GetField("currentPrelude",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                var thirdBell = typeof(WhitewaterPrelude).GetField("thirdBellStarted",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(currentPrelude, Is.Not.Null);
                Assert.That(thirdBell, Is.Not.Null);

                var languageButton = GameObject.Find("EchoWell entry Language button")
                    ?.GetComponent<UnityEngine.UI.Button>();
                Assert.That(languageButton, Is.Not.Null);
                Assert.That(languageButton.IsActive(), Is.True);
                entrance.OpenPrelude();
                yield return null;
                Assert.That(languageButton.IsActive(), Is.False,
                    "Opening Whitewater must disable invisible entry controls.");
                var prelude = (WhitewaterPrelude)currentPrelude.GetValue(entrance);
                Assert.That(prelude, Is.Not.Null);
                thirdBell.SetValue(prelude, false);
                prelude.Close();
                yield return null;
                Assert.That(entrance.MemorialSquareOpen, Is.False,
                    "Leaving S00 before the earned third bell must not jump to M00.");
                Assert.That(languageButton.IsActive(), Is.True,
                    "Returning to Bootstrap must restore its controls.");

                // Open the earned M00 once per language: the objective plate
                // is captured at the screen corner on every shape in both.
                M00MemorialSquare memorial = null;
                string[] languages = { RpgUiLocalization.English, RpgUiLocalization.Chinese };
                for (int i = 0; i < languages.Length; i++)
                {
                    RpgUiLocalization.SetLanguage(languages[i]);
                    entrance.OpenPrelude();
                    yield return null;
                    prelude = (WhitewaterPrelude)currentPrelude.GetValue(entrance);
                    Assert.That(prelude, Is.Not.Null);
                    thirdBell.SetValue(prelude, true);
                    prelude.Close();
                    yield return null;
                    Assert.That(entrance.MemorialSquareOpen, Is.True);
                    Assert.That(languageButton.IsActive(), Is.False,
                        "The memorial must keep the entry controls inactive.");
                    memorial = entrance.CurrentMemorialSquare;
                    Assert.That(memorial, Is.Not.Null);
                    yield return null;
                    CaptureObjectivePlateAtScreenCorner(memorial,
                        languages[i] == RpgUiLocalization.Chinese ? "zh" : "en");
                    // The first pause on a phone held upright, in this
                    // language; the English pass leaves M00 by its Return.
                    bool leaveByReturn = i < languages.Length - 1;
                    yield return ExercisePhonePause(memorial, entrance, input, keys, gamepad,
                        languages[i] == RpgUiLocalization.Chinese ? "zh" : "en", leaveByReturn);
                    if (i == languages.Length - 1)
                        break;
                    Assert.That(entrance.MemorialSquareOpen, Is.False, "Confirmed Return leaves M00.");
                    yield return null;
                    yield return null;
                    Assert.That(entrance.MemorialSquareOpen, Is.False);
                }
                memorial.Close();
                Assert.That(languageButton.IsActive(), Is.True);
                Assert.That(entrance.OpenTrial(), Is.Null,
                    "A callback in the same frame as leaving M00 must not launch the trial.");
                entrance.OpenPrelude();
                Assert.That(currentPrelude.GetValue(entrance), Is.Null,
                    "Leaving M00 must not reopen the prologue on the same frame.");
                yield return null;
                Assert.That(entrance.MemorialSquareOpen, Is.False);
                Assert.That(RpgInputAdapter.IsEntryContextActive, Is.True);
            }
            finally
            {
                if (originalLanguage != null)
                    RpgUiLocalization.SetLanguage(originalLanguage);
                var memorial = Object.FindFirstObjectByType<M00MemorialSquare>();
                if (memorial != null)
                    memorial.Close();
                var prelude = Object.FindFirstObjectByType<WhitewaterPrelude>();
                if (prelude != null)
                    prelude.Close();
                if (inputReady && input != null)
                    input.TearDown();
            }
            yield return new ExitPlayMode();
        }
    }
}
