using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// TITLE-CONTINUE-001: a fresh launch with the voyage saved on disk and
    /// nothing in memory offers Continue above Begin the story with the
    /// focus; Begin asks before starting over; Continue loads the file with
    /// Makinom/ORK's own Load and picks the voyage up on its first page.
    /// Captures the boot title at 16:9 and 320x800 in both languages.
    /// </summary>
    public sealed class RpgTitleAutosaveTests
    {
        private const string BootstrapPath = "Assets/Game/Scenes/Bootstrap.unity";
        private const string StoryName = "S00 Whitewater prologue button";

        [UnityTest, Timeout(240000)]
        public IEnumerator ContinueAppearsAtBootFromTheSavedFile()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            // Read after the domain reload: locals captured before it are lost.
            string previousLanguage = RpgUiLocalization.Language;
            RpgStorySaveIsolation.Begin();
            RpgStorySaveIsolation.ClearTestSaves();
            try
            {
                EditorSceneManager.LoadSceneInPlayMode(BootstrapPath, new LoadSceneParameters(LoadSceneMode.Single));
                yield return WaitForFrameworkInitialization();
                yield return null;
                yield return null;
                var files = Maki.SaveGameSettings.saveFileSettings as PersistentDataPathSaveGameFileHandler;
                Assert.That(files, Is.Not.Null, "Saves are files under persistentDataPath.");
                Assert.That(files.saveFolder, Is.Empty, "RpgStorySaveIsolation moves files from the root folder.");
                Assert.That(Maki.SaveGameSettings.autoSaveSlots, Is.GreaterThan(0), "Makinom keeps an AUTO slot.");

                var entrance = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(entrance, Is.Not.Null);
                Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.None));
                Assert.That(entrance.ContinueButton, Is.Null, "No save file, nothing in memory: no Continue.");

                // A voyage that committed M07's roll call, saved by Makinom/ORK
                // into the AUTO slot as the story autosave writes it.
                var variables = Maki.Game.Variables;
                var touched = new HashSet<string>();
                Func<string, int> read = key => variables.GetInt(key);
                Action<string, int> write = (key, value) =>
                {
                    touched.Add(key);
                    variables.Set(key, value);
                };
                ReturnStoryResumeTests.SeedVerifiedM06(read, write, M06RescuePlan.OfficialHandover);
                Assert.That(M07ExtractionFacts.TryRecord(ReturnStoryResumeTests.RecordFor(
                    M06RescuePlan.OfficialHandover, M07LiangChoice.StayOnIsland, false, 120),
                    read, write), Is.True);
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.ReturnVoyage));
                Maki.SaveGame.Save(ReturnStoryAutosave.Slot);
                Assert.That(Maki.SaveGame.FileExists(ReturnStoryAutosave.Slot), Is.True);
                Assert.That(Maki.SaveGame.FileExists(ReturnStoryAutosave.CheckpointSlot), Is.False,
                    "The autosave leaves the manual checkpoint slot alone.");

                // A fresh launch: the facts are only on disk.
                foreach (string key in touched)
                    variables.Set(key, 0);
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.None));
                EditorSceneManager.LoadSceneInPlayMode(BootstrapPath, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                yield return WaitForFrameworkInitialization();
                yield return Until(() =>
                {
                    var live = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                    return live != null && live != entrance && live.ContinueButton != null;
                }, "the rebuilt title offers Continue from the file");
                entrance = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.None),
                    "Offering Continue reads the file without loading it.");
                Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.ReturnVoyage));
                Assert.That(entrance.ContinueFile.Slot, Is.EqualTo(ReturnStoryAutosave.Slot));
                EventSystem events = EventSystem.current;
                Button resume = entrance.ContinueButton;
                Button story = entrance.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == StoryName);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(resume.gameObject),
                    "Continue has the focus at boot.");
                Canvas titleCanvas = entrance.GetComponentsInChildren<Canvas>(true)
                    .First(c => c.gameObject.name == "EchoWell entry prompt");
                Button manualLoad = titleCanvas.GetComponentsInChildren<Button>(true)
                    .Single(b => b.gameObject.name == "Load ORK checkpoint button");
                Assert.That(manualLoad.interactable, Is.False, "Continue does not unlock an empty manual slot.");

                foreach (float aspect in new[] { 16f / 9f, 320f / 800f })
                {
                    entrance.LayoutForViewportAspect(aspect);
                    Canvas.ForceUpdateCanvases();
                    Rect continueRect = WorldRect(resume.transform);
                    Rect storyRect = WorldRect(story.transform);
                    Assert.That(continueRect.center.y, Is.GreaterThan(storyRect.center.y), $"aspect {aspect}");
                    foreach (Button other in titleCanvas.GetComponentsInChildren<Button>(true).Where(b => b != resume))
                        Assert.That(continueRect.Overlaps(WorldRect(other.transform)), Is.False,
                            $"{other.name} at aspect {aspect}");
                }

                // GameView evidence: zh and en at 960x540 and 320x800.
                events.SetSelectedGameObject(resume.gameObject);
                yield return new WaitForSecondsRealtime(0.25f);
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    Assert.That(resume.GetComponentInChildren<Text>(true).text,
                        Is.EqualTo(suffix == "zh" ? "继续" : "Continue"));
                    Assert.That(manualLoad.GetComponentInChildren<Text>(true).text,
                        Is.EqualTo(suffix == "zh" ? "读取检查点" : "Load checkpoint"),
                        "An empty manual slot must not imply that the working AUTO file is missing.");
                    Assert.That(manualLoad.interactable, Is.False);
                    entrance.LayoutForViewportAspect(16f / 9f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas, "entry-title-continue-boot-" + suffix, 960, 540);
                    entrance.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas,
                        "entry-title-continue-boot-portrait-" + suffix, 320, 800);
                }
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                entrance.LayoutForViewportAspect(16f / 9f);
                Canvas.ForceUpdateCanvases();

                // Begin the story asks first although memory holds nothing.
                Submit(events, story);
                Assert.That(entrance.StartOverConfirmationOpen, Is.True, "Begin asks over a voyage saved on disk.");
                Assert.That(entrance.GetComponentInChildren<WhitewaterPrelude>(true), Is.Null);
                entrance.StartOverBackButton.onClick.Invoke();
                Assert.That(entrance.StartOverConfirmationOpen, Is.False);
                Assert.That(Maki.SaveGame.FileExists(ReturnStoryAutosave.Slot), Is.True);
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.None));

                // Reproduce the missing callback boundary on this same boot
                // title and real AUTO file. No loader is active: mimic the
                // state after it stopped without notifying the title.
                yield return VerifyInterruptedContinueCanBeRetried(entrance, resume, titleCanvas);

                // Continue: the player retries and the real Makinom/ORK
                // loader opens the voyage home from the same file.
                Submit(events, resume);
                yield return Until(() =>
                {
                    var live = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                    return live != null && live.CurrentResume != null;
                }, "the loaded voyage resumes", 20f);
                entrance = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(Maki.SaveGame.IsLoading, Is.False);
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(RpgTitleEntrance.BootstrapSceneName));
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.ReturnVoyage),
                    "The file's facts are live again.");
                Assert.That(entrance.IsTitleMenuVisible, Is.False);
                M06MineCampSceneHost resumed = entrance.CurrentResume.ActiveMineCamp;
                Assert.That(resumed, Is.Not.Null);
                Assert.That(resumed.Exploration, Is.Null);
                Assert.That(resumed.ActiveExtractionNight.ActiveView.Session.VoyagePage,
                    Is.EqualTo(M07ReturnVoyagePage.CastOff), "The same stage as Continue from memory.");

                // Leaving writes the AUTO slot again (same progress, allowed).
                resumed.Exit();
                Assert.That(entrance.CurrentResume, Is.Null);
                Assert.That(entrance.LastAutosaveDecision, Is.EqualTo(ReturnStoryAutosaveDecision.Save));
                Assert.That(Maki.SaveGame.FileExists(ReturnStoryAutosave.CheckpointSlot), Is.False);
            }
            finally
            {
                if (previousLanguage == RpgUiLocalization.Chinese || previousLanguage == RpgUiLocalization.English)
                    RpgUiLocalization.SetLanguage(previousLanguage);
                RpgStorySaveIsolation.ClearTestSaves();
            }
            yield return new ExitPlayMode();
        }

        private static IEnumerator VerifyInterruptedContinueCanBeRetried(
            RpgTitleEntrance entrance, Button resume, Canvas titleCanvas)
        {
            const System.Reflection.BindingFlags staticFields = System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Static;
            const System.Reflection.BindingFlags instanceFields = System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance;
            var pending = typeof(RpgTitleEntrance).GetField("fileContinuePending", staticFields);
            var loaded = typeof(RpgTitleEntrance).GetField("fileContinueLoaded", staticFields);
            var busy = typeof(RpgTitleEntrance).GetField("checkpointLoading", instanceFields);
            Assert.That(pending, Is.Not.Null);
            Assert.That(loaded, Is.Not.Null);
            Assert.That(busy, Is.Not.Null);
            Assert.That(Maki.SaveGame.IsLoading, Is.False);
            var slot = entrance.ContinueFile.Slot;
            Assert.That(slot, Is.EqualTo(ReturnStoryAutosave.Slot));
            string before = Maki.SaveGame.LoadFile(slot).ToXML("savegame");
            try
            {
                loaded.SetValue(null, false);
                pending.SetValue(null, true);
                busy.SetValue(entrance, true);
                Assert.That(entrance.IsTitleMenuVisible, Is.False);
                yield return null;
                Assert.That(entrance.IsTitleMenuVisible, Is.False, "Do not recover while still inside the idle grace.");
                yield return Until(() => entrance.IsTitleMenuVisible && resume.IsInteractable(),
                    "Continue is available again after the missing completion event");
                Assert.That(entrance.CurrentResume, Is.Null);
                Assert.That(entrance.SceneLoadRequested, Is.False);
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.None),
                    "Recovery must not apply the failed request's facts.");
                Assert.That(Maki.SaveGame.LoadFile(slot).ToXML("savegame")==before, Is.True,
                    "Recovery cannot rewrite the AUTO slot.");
                Assert.That(Maki.SaveGame.FileExists(ReturnStoryAutosave.CheckpointSlot), Is.False);
                EventSystem.current.SetSelectedGameObject(resume.gameObject);
                RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas,
                    "title-continue-missing-event-recovered", 960, 540);
            }
            finally
            {
                pending.SetValue(null, false);
                loaded.SetValue(null, false);
                busy.SetValue(entrance, false);
            }
        }

        private static Rect WorldRect(Transform transform)
        {
            var corners = new Vector3[4];
            ((RectTransform)transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static void Submit(EventSystem events, Button button)
        {
            events.SetSelectedGameObject(button.gameObject);
            Assert.That(ExecuteEvents.Execute(button.gameObject,
                new BaseEventData(events), ExecuteEvents.submitHandler), Is.True);
        }

        private static IEnumerator Until(Func<bool> condition, string what, float seconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(condition(), Is.True, "Timed out waiting until " + what + ".");
        }

        private static IEnumerator WaitForFrameworkInitialization()
        {
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized, Is.True, "Makinom did not finish loading the saved project.");
            Assert.That(ORK.Initialized, Is.True, "ORK did not initialize from the saved Bootstrap scene.");
        }

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
