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
    /// TITLE-CONTINUE M04 on the Bootstrap title: a player who chose the M03
    /// route and quit before landing launches the game, sees Continue above
    /// Begin the story with the focus, and Continue loads the AUTO file with
    /// Makinom's own Load and opens Xiaodou's farewell with the route kept.
    /// Begin asks first over that M04-only save; after Start over a new run
    /// quit during S00 never reads back as an M04 point mixing both runs.
    /// </summary>
    public sealed class RpgTitleContinueM04Tests
    {
        private const string BootstrapPath = "Assets/Game/Scenes/Bootstrap.unity";
        private const string StoryName = "S00 Whitewater prologue button";

        [UnityTest, Timeout(240000)]
        public IEnumerator ContinueAtBootResumesM04AndBeginAsks()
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
                var entrance = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(entrance, Is.Not.Null);
                Assert.That(entrance.ContinueButton, Is.Null, "No save file, nothing in memory: no Continue.");

                // The M03 route just chosen at Lu Jun's camp, saved by
                // Makinom/ORK into the AUTO slot as the story autosave does.
                var variables = Maki.Game.Variables;
                var touched = new HashSet<string>();
                Action<string, int> write = (key, value) =>
                {
                    touched.Add(key);
                    variables.Set(key, value);
                };
                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
                ReturnStoryResumeM04Tests.SeedChosenRoute(write);
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell));
                Assert.That(M03LuJunFacts.TryRead(out _, out _, out M03VoyageChoice? chosen), Is.True);
                Assert.That(chosen, Is.EqualTo(M03VoyageChoice.QiQueMerchant));
                Maki.SaveGame.Save(ReturnStoryAutosave.Slot);
                Assert.That(Maki.SaveGame.FileExists(ReturnStoryAutosave.Slot), Is.True);
                int savedAt = 0;
                Assert.That(Maki.SaveGame.LoadFile(ReturnStoryAutosave.Slot)
                    .Get(ReturnStorySavedFile.SaveTimestampKey, ref savedAt), Is.True,
                    "Makinom writes its own save time at the file root.");
                Assert.That(savedAt, Is.GreaterThan(0));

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
                }, "the rebuilt title offers Continue from the M04 file");
                entrance = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell));
                Assert.That(entrance.ContinueFile.Slot, Is.EqualTo(ReturnStoryAutosave.Slot));
                Assert.That(entrance.ContinueFile.SaveTimestamp, Is.EqualTo(savedAt));
                Assert.That(entrance.ContinueFile.HasOutboundFacts, Is.False,
                    "A route-only save has no outbound facts: only the resume point protects it.");

                EventSystem events = EventSystem.current;
                Button resume = entrance.ContinueButton;
                Button story = entrance.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == StoryName);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(resume.gameObject),
                    "Continue has the focus at boot.");
                Canvas titleCanvas = entrance.GetComponentsInChildren<Canvas>(true)
                    .First(c => c.gameObject.name == "EchoWell entry prompt");

                // Continue above Begin, overlapping nothing, at 16:9 and portrait.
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
                    entrance.LayoutForViewportAspect(16f / 9f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas, "entry-title-continue-m04-" + suffix, 960, 540);
                    entrance.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas,
                        "entry-title-continue-m04-portrait-" + suffix, 320, 800);
                }
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                entrance.LayoutForViewportAspect(16f / 9f);
                Canvas.ForceUpdateCanvases();

                // Begin asks over the M04-only save on disk; Back keeps it.
                Submit(events, story);
                Assert.That(entrance.StartOverConfirmationOpen, Is.True, "Begin asks over a saved M04 route.");
                Assert.That(entrance.GetComponentInChildren<WhitewaterPrelude>(true), Is.Null);
                entrance.StartOverBackButton.onClick.Invoke();
                Assert.That(entrance.StartOverConfirmationOpen, Is.False);

                // Continue: Makinom/ORK load the file, then Xiaodou's farewell opens.
                Submit(events, resume);
                yield return Until(() =>
                {
                    var live = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                    return live != null && live.CurrentResume != null;
                }, "the loaded M04 save resumes", 20f);
                entrance = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(Maki.SaveGame.IsLoading, Is.False);
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell),
                    "The file's facts are live again.");
                ReturnOpeningContinuation run = entrance.CurrentResume;
                Assert.That(run.ActiveXiaodouFarewell, Is.Not.Null, "The Xiaodou page shows.");
                Assert.That(run.ActiveXiaodouFarewell.AdvanceButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(run.ActiveLuJun, Is.Null, "Lu Jun's camp is not replayed.");
                Assert.That(run.ActiveCampWalk, Is.Null);
                Assert.That(entrance.IsTitleMenuVisible, Is.False);
                Assert.That(M03LuJunFacts.TryRead(out _, out _, out M03VoyageChoice? kept), Is.True);
                Assert.That(kept, Is.EqualTo(M03VoyageChoice.QiQueMerchant), "The chosen route is kept.");

                // Leave through the story pause: the title offers M04 again.
                Assert.That(run.OpenStoryPause(), Is.True);
                yield return null;
                Button quit = run.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == "Story pause return");
                quit.onClick.Invoke();
                yield return null;
                quit.onClick.Invoke();
                yield return null;
                Assert.That(entrance.CurrentResume, Is.Null);
                Assert.That(entrance.IsTitleMenuVisible, Is.True);
                Assert.That(entrance.LastAutosaveDecision, Is.EqualTo(ReturnStoryAutosaveDecision.Save));
                Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell));
                ReturnStorySavedFile oldRun = entrance.ContinueFile;
                Assert.That(oldRun.Progress.Point, Is.EqualTo(ReturnStoryResumePoint.M04XiaodouFarewell));

                // Begin asks again (memory names M04); Start over opens S00.
                events = EventSystem.current;
                story = entrance.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == StoryName);
                Submit(events, story);
                Assert.That(entrance.StartOverConfirmationOpen, Is.True, "Begin asks over M04 in memory.");
                entrance.StartOverConfirmButton.onClick.Invoke();
                WhitewaterPrelude prelude = entrance.GetComponentInChildren<WhitewaterPrelude>(true);
                Assert.That(prelude, Is.Not.Null);
                // The load may have replaced the store: read it afresh.
                variables = Maki.Game.Variables;
                Assert.That(variables.GetInt(M03LuJunFacts.VoyageKey), Is.Zero,
                    "The old run's route does not reach the new run.");
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.None));
                // The new run's M00 answer must not combine with the old run.
                variables.Set(M00MemorialSquare.XiaodouPromptedKey, 0);
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.None));

                // Quit during S00: nothing mixed is written or offered.
                prelude.Close();
                yield return null;
                yield return null;
                Assert.That(entrance.IsTitleMenuVisible, Is.True);
                Assert.That(entrance.LastAutosaveDecision, Is.EqualTo(ReturnStoryAutosaveDecision.NoResumePoint));
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.None));
                // TITLE-CONTINUE-001 ②: confirming Start over rewrote the AUTO
                // slot without the old run, so nothing is offered after a restart.
                ReturnStorySavedFile offered = entrance.ContinueFile;
                Assert.That(offered.Slot, Is.EqualTo(oldRun.Slot));
                Assert.That(offered.StartsOver, Is.True, "The old run's file was replaced by Start over.");
                Assert.That(offered.CanContinue, Is.False);
                Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.None));
                Assert.That(entrance.ContinueButton == null, Is.True);
            }
            finally
            {
                if (previousLanguage == RpgUiLocalization.Chinese || previousLanguage == RpgUiLocalization.English)
                    RpgUiLocalization.SetLanguage(previousLanguage);
                RpgStorySaveIsolation.ClearTestSaves();
            }
            yield return new ExitPlayMode();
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
