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
    /// The Bootstrap title with a saved story after M07: Continue appears
    /// above Begin the story with the default focus, Begin asks before
    /// starting over, and Continue picks the story up at the voyage home and
    /// then at the campaign entry. Also captures the GameView evidence.
    /// </summary>
    public sealed class RpgTitleContinueTests
    {
        private const string ContinueName = "Continue story button";
        private const string StoryName = "S00 Whitewater prologue button";

        // Exercise the real Makinom serializer without touching a developer's
        // persistent slot or inheriting files from a preceding Play Mode test.
        private sealed class CheckpointFiles : BaseSaveGameFileHandler
        {
            public string Contents;
            public int Writes;

            public override void SaveFile(int index, string data)
            {
                Assert.That(index, Is.Zero);
                Contents = data;
                Writes++;
            }

            public override string LoadFile(int index) => index == 0 ? Contents : null;
            public override void DeleteFile(int index) { if (index == 0) Contents = null; }
            public override bool FileExists(int index) => index == 0 && Contents != null;
        }

        [Test]
        public void ContinueRecoveryWaitsForIdleAndNeverRacesALateSuccessfulCallback()
        {
            // Keep the production decision internal to Rpg.Runtime.
            var decide = typeof(RpgTitleEntrance).GetMethod("ContinueLoadLostItsCallback",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(decide, Is.Not.Null);
            float idleSince = -1f;
            bool Recover(float now, bool ready = true, bool busy = false, bool completed = false)
            {
                object[] args = { now, true, completed, ready, busy, idleSince };
                bool recover = (bool)decide.Invoke(null, args);
                idleSince = (float)args[5];
                return recover;
            }
            Assert.That(Recover(5f, ready: false), Is.False);
            Assert.That(Recover(15f, busy: true), Is.False, "Don't interrupt a real save load.");
            Assert.That(Recover(20f), Is.False, "Bootstrap may still deliver the callback.");
            Assert.That(Recover(20.5f, busy: true), Is.False, "Native activity restarts the idle grace.");
            Assert.That(Recover(27f), Is.False);
            Assert.That(Recover(27.9f), Is.False);
            Assert.That(Recover(28f, completed: true), Is.False, "The actual completion event wins.");
            Assert.That(Recover(30f), Is.False);
            Assert.That(Recover(31f), Is.True, "Recover only an idle request that never completed.");
            Assert.That(Recover(2f), Is.False, "A clock reset starts a new grace period.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator LeavingOrCancelingCheckpointConfirmationProtectsTheUnloadedFile()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return CheckCheckpointConfirmation();
            yield return new ExitPlayMode();
        }

        private static IEnumerator CheckCheckpointConfirmation()
        {
            EditorSceneManager.LoadSceneInPlayMode("Assets/Game/Scenes/Bootstrap.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return WaitForFrameworkInitialization();
            yield return null;
            var saves = Maki.SaveGame;
            var original = saves.SaveFileHandler;
            string originalLanguage = RpgUiLocalization.Language;
            var files = new CheckpointFiles();
            saves.SetSaveFileHandler(files);
            try
            {
                // Use a real ORK file without loading it into the current game.
                string data = saves.GetSaveData().ToXML("savegame");
                files.Contents = saves.CompressionHandler?.CompressString(data) ?? data;
                string prior = files.Contents;
                Assert.That(saves.LoadFile(0)?.GetFile("ORK")?.GetFile("game"), Is.Not.Null);
                Assert.That(saves.LastIndex, Is.Not.EqualTo(0));
                var title = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                Button save = TitleButton(title, "Save ORK checkpoint button");
                Button load = TitleButton(title, "Load ORK checkpoint button");
                Button language = TitleButton(title, "EchoWell entry Language button");
                yield return Until(() => save.IsInteractable() && load.IsInteractable(),
                    "the unopened checkpoint appears");

                var events = EventSystem.current;
                foreach (string locale in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    foreach (Button button in new[] { save, load })
                    {
                        var label = button.GetComponentInChildren<Text>();
                        string normal = label.text;
                        Submit(events, button);
                        string question = label.text;
                        Assert.That(question, Is.Not.EqualTo(normal));
                        if (button == save)
                            RpgFrameCapture.CaptureOverlayCanvasAt(button.GetComponentInParent<Canvas>(),
                                "entry-title-confirm-overwrite-" + locale, 960, 540);

                        // Even leaving and returning in one frame cancels the question.
                        events.SetSelectedGameObject(language.gameObject);
                        Assert.That(label.text, Is.EqualTo(normal));
                        Submit(events, button);
                        Assert.That(label.text, Is.EqualTo(question), "Returning must ask again.");
                        Assert.That(ExecuteEvents.Execute(button.gameObject,
                            new BaseEventData(events), ExecuteEvents.cancelHandler), Is.True);
                        Assert.That(events.currentSelectedGameObject, Is.SameAs(button.gameObject));
                        Assert.That(label.text, Is.EqualTo(normal));
                        if (button == save)
                            RpgFrameCapture.CaptureOverlayCanvasAt(button.GetComponentInParent<Canvas>(),
                                "entry-title-cancel-overwrite-" + locale, 960, 540);
                        Assert.That(files.Writes, Is.Zero);
                        Assert.That(files.Contents == prior, Is.True);
                        Assert.That(saves.LastIndex, Is.Not.EqualTo(0));
                        Assert.That(saves.IsLoading, Is.False);
                    }
                }

                // Simulate a native load that returned idle but lost its
                // completion callback. This does not call the serializer or
                // risk touching a real slot; the title Update runs normally.
                var busy = typeof(RpgTitleEntrance).GetField("checkpointLoading",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var refresh = typeof(RpgTitleEntrance).GetMethod("RefreshCheckpointControls",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(busy, Is.Not.Null);
                Assert.That(refresh, Is.Not.Null);
                var loadLabel = load.GetComponentInChildren<Text>();
                string normalLoadLabel = loadLabel.text;
                title.LayoutForViewportAspect(16f / 9f);
                events.SetSelectedGameObject(load.gameObject);
                busy.SetValue(title, true);
                refresh.Invoke(title, null);
                Assert.That(load.IsInteractable(), Is.False);
                Assert.That(save.IsInteractable(), Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(language.gameObject),
                    "While the checkpoint is busy, directional focus belongs to an enabled setting.");
                string loadingLabel = loadLabel.text;
                yield return null;
                Assert.That(load.IsInteractable(), Is.False, "Do not unlock on the first idle frame.");
                yield return Until(() => load.IsInteractable(), "a silent manual load re-enables checkpoint controls");
                Assert.That(events.currentSelectedGameObject, Is.SameAs(language.gameObject),
                    "Recovery must not move focus back to a file action without input.");
                Assert.That(loadLabel.text, Is.Not.EqualTo(loadingLabel).And.Not.EqualTo(normalLoadLabel));
                Assert.That(files.Writes, Is.Zero);
                Assert.That(files.Contents, Is.EqualTo(prior));
                Assert.That(saves.LastIndex, Is.Not.EqualTo(0), "Recovery does not retry or apply the file.");
                var titleCanvas = load.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas,
                    "entry-title-manual-load-interrupted-en", 960, 540);
                title.LayoutForViewportAspect(320f / 568f);
                foreach (string locale in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    string suffix = locale == RpgUiLocalization.Chinese ? "zh" : "en";
                    Canvas.ForceUpdateCanvases();
                    Assert.That(loadLabel.text, Is.EqualTo(
                        RpgUiLocalization.Get("ui.title.checkpoint.read_failed", locale)));
                    var slotButtons = new[] { language, save, load };
                    float pixelsPerCanvasUnit = 320f / RpgUiTheme.LogicalCanvasSize(320f / 568f).x;
                    foreach (var button in slotButtons)
                    {
                        var rect = (RectTransform)button.transform;
                        Assert.That(rect.rect.height * rect.localScale.y * pixelsPerCanvasUnit,
                            Is.GreaterThanOrEqualTo(44f), button.name);
                        foreach (var other in slotButtons.Where(other => other != button))
                            Assert.That(WorldRect(button.transform).Overlaps(WorldRect(other.transform)), Is.False);
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas,
                        "entry-title-manual-load-interrupted-320x568-" + suffix, 320, 568);
                }

                // Navigate back to the same file after recovery. The first
                // Submit requests new consent and Cancel never applies it.
                Move(events, language, MoveDirection.Right, load);
                Submit(events, load);
                Assert.That(loadLabel.text, Is.EqualTo(RpgUiLocalization.Get("ui.title.checkpoint.confirm_load")));
                Assert.That(ExecuteEvents.Execute(load.gameObject,
                    new BaseEventData(events), ExecuteEvents.cancelHandler), Is.True);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(load.gameObject));
                Assert.That(loadLabel.text, Is.EqualTo(normalLoadLabel));
                Assert.That(files.Writes, Is.Zero);
                Assert.That(files.Contents, Is.EqualTo(prior));
                Assert.That(saves.LastIndex, Is.Not.EqualTo(0));
                title.LayoutForViewportAspect(16f / 9f);
                Submit(events, save);
                Assert.That(files.Writes, Is.Zero, "Canceled consent must never carry over.");
                Submit(events, save);
                Assert.That(files.Writes, Is.EqualTo(1), "Two deliberate submits still overwrite once.");
                Assert.That(saves.LoadFile(0)?.GetFile("ORK")?.GetFile("game"), Is.Not.Null);
            }
            finally
            {
                saves.SetSaveFileHandler(original);
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ContinueResumesTheSavedVoyageAndBeginAsksBeforeStartingOver()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            // Read after the domain reload: locals captured before it are lost.
            string previousLanguage = RpgUiLocalization.Language;
            // A fresh title must not see another run's or test's save file.
            RpgStorySaveIsolation.Begin();
            RpgStorySaveIsolation.ClearTestSaves();
            try
            {
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                yield return WaitForFrameworkInitialization();
                yield return null;
                yield return null;

                var entrance = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(entrance, Is.Not.Null);
                EventSystem events = EventSystem.current;
                Assert.That(events, Is.Not.Null);
                Button story = TitleButton(entrance, StoryName);
                Button locale = TitleButton(entrance, "EchoWell entry Language button");
                Button sound = TitleButton(entrance, "EchoWell SFX toggle");
                Canvas titleCanvas = entrance.GetComponentsInChildren<Canvas>(true)
                    .First(c => c.gameObject.name == "EchoWell entry prompt");

                // A fresh title offers nothing to continue and no hidden button.
                Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.None));
                Assert.That(entrance.ContinueButton, Is.Null);
                Assert.That(entrance.GetComponentsInChildren<Button>(true).Any(b => b.name == ContinueName),
                    Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(story.gameObject));

                // Torn data alone cannot Continue, but Begin must protect it.
                var orphanStore = Maki.Game.Variables;
                string orphan = M08DockTruthFacts.ShenRelationResponseKey;
                int originalOrphan = orphanStore.GetInt(orphan);
                try
                {
                    orphanStore.Set(orphan, 2);
                    yield return null;
                    Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.None));
                    Assert.That(entrance.ContinueButton, Is.Null);
                    Submit(events, story);
                    Assert.That(entrance.StartOverConfirmationOpen, Is.True);
                    Assert.That(entrance.IsTitleMenuVisible, Is.True);
                    entrance.StartOverBackButton.onClick.Invoke();
                    Assert.That(entrance.StartOverConfirmationOpen, Is.False);
                    Assert.That(orphanStore.GetInt(orphan), Is.EqualTo(2));
                    Assert.That(entrance.GetComponentInChildren<WhitewaterPrelude>(true), Is.Null);
                }
                finally
                {
                    orphanStore.Set(orphan, originalOrphan);
                }
                yield return null;

                // A save that committed M07's dock roll call but never closed
                // the roster of the voyage home.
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
                foreach (string key in new[]
                         {
                             M07ExtractionFacts.ReturnVoyageKey, M08WorkshopDepositFacts.CompletedKey,
                             M04DepartureFacts.ConfirmedKey, M05LandingFacts.ConfirmedKey,
                         })
                    touched.Add(key);

                yield return Until(() => entrance.ContinueButton != null, "Continue appears on the poll");
                Button resume = entrance.ContinueButton;
                Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.ReturnVoyage));
                Assert.That(resume.name, Is.EqualTo(ContinueName));
                Assert.That(resume.gameObject.activeInHierarchy && resume.IsInteractable(), Is.True);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(resume.gameObject),
                    "A newly offered Continue takes the default focus.");
                Assert.That(titleCanvas.GetComponentsInChildren<Button>(true).All(b => b.gameObject.activeInHierarchy),
                    Is.True, "Every title button is visible; nothing hidden is reachable.");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(resume.GetComponentInChildren<Text>(true).text, Is.EqualTo("继续"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(resume.GetComponentInChildren<Text>(true).text, Is.EqualTo("Continue"));

                // Layout and navigation at 16:9, tall portrait and 32:9.
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 32f / 9f })
                {
                    entrance.LayoutForViewportAspect(aspect);
                    Canvas.ForceUpdateCanvases();
                    bool ultrawide = aspect >= 2.55f;
                    Rect continueRect = WorldRect(resume.transform);
                    Rect storyRect = WorldRect(story.transform);
                    Assert.That(continueRect.Overlaps(storyRect), Is.False, $"aspect {aspect}");
                    Assert.That(continueRect.center.y, Is.GreaterThan(storyRect.center.y), $"aspect {aspect}");
                    Assert.That(Mathf.Abs(continueRect.center.x - storyRect.center.x), Is.LessThan(1f),
                        $"Both story buttons share one column at aspect {aspect}.");
                    foreach (Button other in titleCanvas.GetComponentsInChildren<Button>(true)
                                 .Where(b => b != resume && b != story))
                    {
                        Assert.That(continueRect.Overlaps(WorldRect(other.transform)), Is.False,
                            $"{other.name} at aspect {aspect}");
                        Assert.That(storyRect.Overlaps(WorldRect(other.transform)), Is.False,
                            $"{other.name} at aspect {aspect}");
                    }
                    foreach (Text label in titleCanvas.GetComponentsInChildren<Text>(true)
                                 .Where(t => t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text) &&
                                     !t.transform.IsChildOf(resume.transform) && !t.transform.IsChildOf(story.transform) &&
                                     t.GetComponentInParent<Button>() == null))
                    {
                        Assert.That(continueRect.Overlaps(WorldRect(label.transform)), Is.False,
                            $"'{label.text}' at aspect {aspect}");
                        Assert.That(storyRect.Overlaps(WorldRect(label.transform)), Is.False,
                            $"'{label.text}' at aspect {aspect}");
                    }
                    // The brass crest over the title never runs under a button.
                    Transform crest = titleCanvas.GetComponentsInChildren<Transform>(true).SingleOrDefault(item =>
                        item.name == RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.TitleCrestName);
                    if (crest != null && crest.gameObject.activeInHierarchy)
                        foreach (Button other in titleCanvas.GetComponentsInChildren<Button>(true))
                            Assert.That(WorldRect(crest).Overlaps(WorldRect(other.transform)), Is.False,
                                $"The title crest runs under {other.name} at aspect {aspect}.");
                    if (aspect <= 0.60f)
                    {
                        // This is the actual localized controls hint, not a synthetic sample.
                        Text footer = titleCanvas.GetComponentsInChildren<Text>(true).Single(label =>
                            label.text == RpgUiLocalization.Get("entry.footer"));
                        Assert.That(footer.resizeTextMinSize, Is.GreaterThanOrEqualTo(18));
                        Assert.That(footer.resizeTextMaxSize, Is.EqualTo(19));
                        Assert.That(footer.rectTransform.rect.width, Is.GreaterThanOrEqualTo(500f));
                        foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                        {
                            RpgUiLocalization.SetLanguage(language);
                            Assert.That(footer.text, Is.EqualTo(RpgUiLocalization.Get("entry.footer")));
                            var settings = footer.GetGenerationSettings(footer.rectTransform.rect.size);
                            settings.fontSize = 19;
                            settings.resizeTextForBestFit = false;
                            var measure = new TextGenerator();
                            Assert.That(measure.Populate(footer.text, settings), Is.True, language);
                            Assert.That(measure.lines.Count, Is.EqualTo(1),
                                "Both input actions should fit one readable line: " + language);
                        }
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Rect hintRect = WorldRect(footer.transform);
                        Assert.That(hintRect.yMax, Is.LessThan(storyRect.yMin));
                        Assert.That(hintRect.width, Is.LessThan(WorldRect(titleCanvas.transform).width));
                    }
                    if (!ultrawide)
                    {
                        Rect panel = WorldRect(titleCanvas.GetComponentsInChildren<Image>(true)
                            .Single(i => i.gameObject.name == "EchoWell entry menu panel").transform);
                        foreach (Rect inside in new[] { continueRect, storyRect })
                            Assert.That(panel.Contains(inside.min) && panel.Contains(inside.max), Is.True,
                                $"The menu panel holds both story buttons at aspect {aspect}.");
                    }

                    Move(events, resume, MoveDirection.Down, story);
                    Move(events, story, MoveDirection.Up, resume);
                    if (ultrawide)
                    {
                        Move(events, resume, MoveDirection.Right, locale);
                        Move(events, locale, MoveDirection.Left, resume);
                        Move(events, story, MoveDirection.Right, sound);
                    }
                    else
                    {
                        Move(events, resume, MoveDirection.Up, locale);
                        Move(events, locale, MoveDirection.Down, resume);
                        Move(events, story, MoveDirection.Down, sound);
                    }
                }

                // GameView evidence: zh and en at 960x540, zh at 320x800 and 32:9,
                // with focus back on Continue and its brass tint settled.
                events.SetSelectedGameObject(resume.gameObject);
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(resume.gameObject));
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    entrance.LayoutForViewportAspect(16f / 9f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas, "entry-title-continue-" + suffix, 960, 540);
                }
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                entrance.LayoutForViewportAspect(320f / 800f);
                RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas, "entry-title-continue-portrait-zh", 320, 800);
                entrance.LayoutForViewportAspect(32f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas, "entry-title-continue-32x9-zh", 1920, 540);
                entrance.LayoutForViewportAspect(16f / 9f);
                Canvas.ForceUpdateCanvases();

                // Begin the story asks first; Back keeps every saved fact.
                Dictionary<string, int> before = touched.ToDictionary(key => key, read);
                Submit(events, story);
                Assert.That(entrance.StartOverConfirmationOpen, Is.True);
                Assert.That(entrance.IsTitleMenuVisible, Is.True, "The question is asked on the title.");
                Assert.That(entrance.CurrentResume, Is.Null);
                Button back = entrance.StartOverBackButton;
                Button startOver = entrance.StartOverConfirmButton;
                Assert.That(events.currentSelectedGameObject, Is.SameAs(back.gameObject));
                Text message = TextUnder(entrance, "Start over confirmation card", t =>
                    t.GetComponentInParent<Button>() == null);
                Assert.That(message.text, Is.EqualTo("旧航次进度会立即清除，已存的检查点保留。仍要从头开始吗？"));
                Assert.That(back.GetComponentInChildren<Text>(true).text, Is.EqualTo("返回"));
                Assert.That(startOver.GetComponentInChildren<Text>(true).text, Is.EqualTo("从头开始"));
                Assert.That(message.text, Does.Not.Match("M\\d\\d"), "No chapter codes for players.");
                Rect card = WorldRect(TransformUnder(entrance, "Start over confirmation card"));
                Text heading = entrance.GetComponentsInChildren<Text>(true)
                    .Single(t => t.gameObject.name == "EchoWell entry title heading");
                Assert.That(card.Overlaps(WorldRect(heading.transform)), Is.False,
                    "The question never covers the game title.");
                Move(events, back, MoveDirection.Left, startOver);
                Move(events, startOver, MoveDirection.Right, back);
                RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas, "entry-title-start-over-zh", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(message.text, Is.EqualTo(
                    "Your previous voyage progress is cleared now; your saved checkpoint is kept. Start over?"));
                Assert.That(back.GetComponentInChildren<Text>(true).text, Is.EqualTo("Back"));
                Assert.That(startOver.GetComponentInChildren<Text>(true).text, Is.EqualTo("Start over"));
                RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas, "entry-title-start-over-en", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                back.onClick.Invoke();
                Assert.That(entrance.StartOverConfirmationOpen, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(story.gameObject));
                Assert.That(touched.ToDictionary(key => key, read), Is.EquivalentTo(before),
                    "Backing out of the question changes no saved fact.");
                yield return null;
                Assert.That(entrance.GetComponentsInChildren<Button>(true).Any(b =>
                    b.name == "Start over back button" || b.name == "Start over confirm button"), Is.False,
                    "The closed question leaves no hidden buttons behind.");
                Assert.That(entrance.IsTitleMenuVisible && entrance.ContinueButton != null, Is.True);

                // Continue: the voyage home on its first page, no title under it.
                Submit(events, resume);
                ReturnOpeningContinuation run = entrance.CurrentResume;
                Assert.That(run, Is.Not.Null);
                Assert.That(entrance.IsTitleMenuVisible, Is.False);
                Assert.That(RpgTitleEntrance.AnyTitleMenuVisible, Is.False);
                Assert.That(titleCanvas.gameObject.activeInHierarchy, Is.False, "No title shows over the voyage.");
                resume.onClick.Invoke();
                Assert.That(entrance.CurrentResume, Is.SameAs(run), "A second press opens nothing more.");
                Assert.That(entrance.GetComponentsInChildren<ReturnOpeningContinuation>(true).Length, Is.EqualTo(1));
                M06MineCampSceneHost resumed = run.ActiveMineCamp;
                Assert.That(resumed, Is.Not.Null);
                Assert.That(resumed.Exploration, Is.Null);
                Assert.That(resumed.CameraRig, Is.Null);
                M07ExtractionNightView voyage = resumed.ActiveExtractionNight.ActiveView;
                Assert.That(voyage.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.CastOff));
                yield return null;

                for (int page = 0; page < 4; page++)
                {
                    ReadThrough(voyage.Pager);
                    voyage.AdvanceButton.onClick.Invoke();
                }
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                    Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi));
                yield return Until(() => resumed.ActiveCampaignEntry != null, "the campaign entry opens");
                Assert.That(resumed.ActiveCampaignEntry.MidgameHub.CurrentStage,
                    Is.EqualTo(ReturnMidgameStage.M08WorkshopOrder));

                // Leaving returns to the title, which now offers the campaign entry.
                resumed.Exit();
                Assert.That(entrance.CurrentResume, Is.Null);
                Assert.That(Maki.SaveGame.FileExists(ReturnStoryAutosave.Slot), Is.True,
                    "Returning from Continue writes the Makinom AUTO slot.");
                Assert.That(Maki.SaveGame.FileExists(ReturnStoryAutosave.CheckpointSlot), Is.False,
                    "The autosave never writes the player's manual checkpoint slot.");
                DataObject automaticCheckpoint = Maki.SaveGame.LoadFile(ReturnStoryAutosave.Slot);
                Assert.That(automaticCheckpoint?.GetFile("game"), Is.Not.Null);
                Assert.That(automaticCheckpoint?.GetFile("ORK")?.GetFile("game"), Is.Not.Null,
                    "The automatic checkpoint must pass the same required-root read-back as manual saves.");
                yield return null;
                Assert.That(entrance.IsTitleMenuVisible, Is.True);
                Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
                Assert.That(entrance.ContinueButton, Is.SameAs(resume));
                Assert.That(events.currentSelectedGameObject, Is.SameAs(resume.gameObject));
                Assert.That(RpgInputAdapter.IsEntryContextActive, Is.True);
                Assert.That(run == null, Is.True, "The finished run is destroyed.");

                // Start over: the question again, then the prologue.
                // TITLE-CONTINUE-001 ②: confirming drops the old voyage at
                // once (memory and the AUTO slot), as the question says.
                Submit(events, story);
                Assert.That(entrance.StartOverConfirmationOpen, Is.True);
                Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.EqualTo(1), "Asking changes nothing.");
                entrance.StartOverConfirmButton.onClick.Invoke();
                Assert.That(entrance.StartOverConfirmationOpen, Is.False);
                Assert.That(entrance.IsTitleMenuVisible, Is.False);
                WhitewaterPrelude prelude = entrance.GetComponentInChildren<WhitewaterPrelude>(true);
                Assert.That(prelude, Is.Not.Null);
                Func<string, int> live = key => Maki.Game.Variables.GetInt(key);
                Assert.That(live(M07ExtractionFacts.ConfirmedKey), Is.Zero);
                Assert.That(live(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
                Assert.That(live(M05LandingFacts.ConfirmedKey), Is.Zero);
                Assert.That(live(M03LuJunFacts.VoyageKey), Is.Zero);
                Assert.That(ReturnOpeningContinuation.HasPreviousOutboundFacts(live), Is.False);
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.None));
                ReturnStorySavedFile rewritten = ReturnStorySavedFile.Describe(ReturnStoryAutosave.Slot,
                    Maki.SaveGame.LoadFile(ReturnStoryAutosave.Slot), true);
                Assert.That(rewritten.StartsOver, Is.True, "The AUTO slot no longer holds the old voyage.");
                Assert.That(Maki.SaveGame.FileExists(ReturnStoryAutosave.CheckpointSlot), Is.False,
                    "Start over never writes the manual checkpoint slot.");
                Assert.That(entrance.ContinueFile.CanContinue, Is.False);

                // Quit during S00: the title offers no Continue, now or after a restart.
                Button saveCheckpoint = TitleButton(entrance, "Save ORK checkpoint button");
                Text saveCheckpointLabel = saveCheckpoint.GetComponentInChildren<Text>(true);
                prelude.Close();
                // Back on the title the checkpoint buttons hold for one frame so
                // the closing Submit cannot press them, but the save label never
                // says saving is unavailable, not even for that frame.
                Assert.That(saveCheckpointLabel.text, Is.Not.EqualTo("存档暂不可用").And.Not.EqualTo("Save unavailable"));
                Assert.That(saveCheckpoint.interactable, Is.False, "The closing frame's Submit cannot save.");
                yield return null;
                Assert.That(saveCheckpointLabel.text, Is.Not.EqualTo("存档暂不可用").And.Not.EqualTo("Save unavailable"));
                Assert.That(saveCheckpoint.interactable, Is.True, "Saving is open again the frame after.");
                yield return null;
                Assert.That(entrance.IsTitleMenuVisible, Is.True);
                Assert.That(entrance.OfferedResumePoint, Is.EqualTo(ReturnStoryResumePoint.None));
                Assert.That(entrance.ContinueButton == null, Is.True);
                Assert.That(entrance.ContinueFile.CanContinue, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(story.gameObject));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                entrance.LayoutForViewportAspect(16f / 9f);
                Canvas.ForceUpdateCanvases();
                RpgFrameCapture.CaptureOverlayCanvasAt(titleCanvas, "entry-title-after-start-over-zh", 960, 540);
                // Begin the story no longer asks: nothing is left to replace.
                Submit(events, story);
                Assert.That(entrance.StartOverConfirmationOpen, Is.False);
                WhitewaterPrelude again = entrance.GetComponentInChildren<WhitewaterPrelude>(true);
                Assert.That(again, Is.Not.Null);
                again.Close();
                yield return null;
            }
            finally
            {
                if (previousLanguage == RpgUiLocalization.Chinese ||
                    previousLanguage == RpgUiLocalization.English)
                    RpgUiLocalization.SetLanguage(previousLanguage);
                RpgStorySaveIsolation.ClearTestSaves();
            }
            yield return new ExitPlayMode();
        }

        private static Button TitleButton(RpgTitleEntrance entrance, string name) =>
            entrance.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == name);

        private static Transform TransformUnder(RpgTitleEntrance entrance, string name) =>
            entrance.GetComponentsInChildren<Transform>(true).Single(t => t.gameObject.name == name);

        private static Text TextUnder(RpgTitleEntrance entrance, string parent, Func<Text, bool> filter) =>
            TransformUnder(entrance, parent).GetComponentsInChildren<Text>(true).Single(t => filter(t));

        private static Rect WorldRect(Transform transform)
        {
            var corners = new Vector3[4];
            ((RectTransform)transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static void Move(EventSystem events, Button from, MoveDirection direction, Button expected)
        {
            events.SetSelectedGameObject(from.gameObject);
            Assert.That(ExecuteEvents.Execute(from.gameObject,
                new AxisEventData(events) { moveDir = direction }, ExecuteEvents.moveHandler), Is.True);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(expected.gameObject),
                $"{from.name} {direction}");
        }

        private static void Submit(EventSystem events, Button button)
        {
            events.SetSelectedGameObject(button.gameObject);
            Assert.That(ExecuteEvents.Execute(button.gameObject,
                new BaseEventData(events), ExecuteEvents.submitHandler), Is.True);
        }

        private static void ReadThrough(RpgDialoguePager pager)
        {
            if (pager == null) return;
            pager.Sync();
            int budget = 2 * pager.PageCount + 2;
            for (int turns = 0; turns < budget && pager.HasMorePages; turns++)
                pager.NextButton.onClick.Invoke();
            Assert.That(pager.HasMorePages, Is.False, "The page must be readable to its end.");
        }

        private static IEnumerator Until(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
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
