using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// ST-02 ("河面上两盏头灯") in its scripted window (STORY_OUTLINE.md M02
    /// "独立窗口"): after the White Reed playbill and before Lu Jun's camp,
    /// word comes from Luting. Going plays the river tale over Luting's
    /// river at night and reads how the festival ended; not going writes
    /// nothing. The opening's own route through the window is walked by
    /// M03LiveCoastHandoffTests.SkipTheLanternWord and ST01PlaybillDetourTests.
    /// </summary>
    public sealed class ST02LutingLanternDetourTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("ST02 Luting tests");

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        private static Func<string, int> Read(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void NotGoingGoesOnOnceAndWritesNothing()
        {
            var values = new Dictionary<string, int>();
            var written = new List<string>();
            int goneOn = 0;
            var detour = ReturnLutingLanternDetour.TryOffer(root.transform, Read(values),
                (key, value) => { written.Add(key); values[key] = value; }, () => goneOn++);
            Assert.That(detour, Is.Not.Null, "A fresh save can still go to the festival.");
            RpgStoryChoiceCardView card = detour.Card;
            Assert.That(card, Is.Not.Null);
            Assert.That(detour.IsActive, Is.True);
            Assert.That(detour.AtLuting, Is.False);
            Assert.That(detour.River, Is.Not.Null, "The word is read over Luting's river.");

            card.Choice(ReturnLutingLanternDetour.SkipChoice).onClick.Invoke();
            card.Choice(ReturnLutingLanternDetour.SkipChoice).onClick.Invoke();
            Assert.That(goneOn, Is.EqualTo(1), "Not going goes on to Lu Jun exactly once.");
            Assert.That(written, Is.Empty, "Missing the festival is not a saved fact.");
            Assert.That(detour.IsActive, Is.False);
            Assert.That(card.IsDisposed, Is.True);
            Assert.That(detour.River, Is.Null);
        }

        [Test]
        public void ASettledOrHalfSavedFestivalSendsNoWord()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Read(values);
            values[ST02RiverLanternsFacts.PendingSignatureKey] = 77;
            Assert.That(ReturnLutingLanternDetour.TryOffer(root.transform, read,
                (k, v) => values[k] = v, () => { }), Is.Null, "A half-saved festival sends no word.");
            values.Clear();
            Assert.That(ST02RiverLanternsFacts.TryRecord(new ST02RiverLanternsRecord(
                ST02InspectionFlags.All, true, true, ST02TrialDisclosure.PublishToBoth,
                ST02BidMode.JointBidWithWrittenTerms, ST02LockRescueMethod.BraceHullStressPoint),
                read, (k, v) => values[k] = v), Is.True);
            Assert.That(ReturnLutingLanternDetour.TryOffer(root.transform, read,
                (k, v) => values[k] = v, () => { }), Is.Null, "A settled festival sends no word.");
        }

        [Test]
        public void WordCardKeeps44PxTargetsInShortPortrait()
        {
            var values = new Dictionary<string, int>();
            using (ReturnLutingLanternDetour detour = ReturnLutingLanternDetour.TryOffer(
                       root.transform, Read(values), (k, v) => values[k] = v, () => { }))
            {
                Assert.That(detour, Is.Not.Null);
                Assert.That(detour.Card, Is.Not.Null);
                AssertShortPortraitChoices(detour.Card, detour.LayoutForViewportAspect, "st02-luting-word", 2);
            }
        }

        [UnityTest]
        public IEnumerator GoingToLutingPlaysTheFestivalAndReadsItsEnd()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Closures created before the reload would be lost: the festival
            // runs in its own iterator.
            yield return RunFestival();
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunFestival()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("ST02 Luting festival");
            string language = RpgUiLocalization.Language;
            ReturnLutingLanternDetour detour = null;
            input.Setup();
            try
            {
                InputSystem.AddDevice<Gamepad>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var values = new Dictionary<string, int>();
                Func<string, int> read = Read(values);
                var written = new List<string>();
                int goneOn = 0;
                int leftTown = 0;
                detour = ReturnLutingLanternDetour.TryOffer(owner.transform, read,
                    (key, value) => { written.Add(key); values[key] = value; }, () => goneOn++);
                Assert.That(detour, Is.Not.Null);
                detour.LeavingTown = () => leftTown++;

                RpgStoryChoiceCardView word = detour.Card;
                Assert.That(word.Body.text.Replace("\n", ""), Does.Contain("同一批灯骨"));
                Assert.That(word.Choice(ReturnLutingLanternDetour.SkipChoice).GetComponentInChildren<Text>().text,
                    Is.EqualTo("这次不去"));
                word.LayoutForViewportAspect(16f / 9f);
                detour.LayoutForViewportAspect(16f / 9f);
                yield return Frames(detour, 2);
                Assert.That(detour.River.Backing.GetComponentInParent<Canvas>(), Is.SameAs(word.Canvas),
                    "The river goes under the word's card.");
                Assert.That(detour.River.Lanterns.IsActive, Is.True, "Lanterns drift on the water.");
                RpgFrameCapture.CaptureOverlayCanvasAt(word.Canvas, "st02-luting-word-zh-960x540", 960, 540);
                AssertBodyFits(word, "the word from Luting (zh)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertBodyFits(word, "the word from Luting (en)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                word.Choice(ReturnLutingLanternDetour.GoChoice).onClick.Invoke();
                yield return Frames(detour, 2);
                Assert.That(leftTown, Is.EqualTo(1), "Setting off lets Linchao go.");
                Assert.That(detour.AtLuting, Is.True);
                ST02RiverLanternsView view = detour.ActiveView;
                Assert.That(view, Is.Not.Null, "Luting's tale opens.");
                Assert.That(word.IsDisposed, Is.True);
                view.LayoutForViewportAspect(16f / 9f);
                detour.LayoutForViewportAspect(16f / 9f);
                Canvas sceneCanvas = view.Panel.GetComponentInParent<Canvas>();
                Assert.That(detour.River.Backing.GetComponentInParent<Canvas>(), Is.SameAs(sceneCanvas),
                    "The river goes under the scene panel.");
                Assert.That(view.Heading.text, Does.Contain("芦汀镇"), "The first page names the town.");
                RpgFrameCapture.CaptureOverlayCanvasAt(sceneCanvas, "st02-luting-workshops-zh-960x540", 960, 540);

                ReadThenChoose(view, view.InspectXieZhiBoatButton);
                ReadThenChoose(view, view.InspectWenShengBoatButton);
                Assert.That(view.Session.Stage, Is.EqualTo(ST02Stage.DockTrialAndFeedback));
                ReadThenChoose(view, view.RelayOriginalWordsButton);
                ReadThenChoose(view, view.GatherDockFeedbackButton);
                ReadThenChoose(view, view.PublishToBothButton);
                ReadThenChoose(view, view.JointBidButton);
                Assert.That(view.Session.Stage, Is.EqualTo(ST02Stage.OldLockRescue));
                Assert.That(written, Is.Empty, "Nothing is saved before the old lock.");
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(sceneCanvas, "st02-luting-old-lock-zh-960x540", 960, 540);

                ReadThenChoose(view, view.BraceHullStressButton);
                yield return Frames(detour, 2);

                Assert.That(detour.ActiveView, Is.Null, "The saved tale closes its panel.");
                Assert.That(detour.ShowingEnding, Is.True, "The festival's end is read before leaving.");
                RpgStoryChoiceCardView ending = detour.Card;
                Assert.That(ending, Is.Not.Null);
                Assert.That(ending.Body.text.Replace("\n", ""), Does.Contain("得让他来"));
                ending.LayoutForViewportAspect(16f / 9f);
                detour.LayoutForViewportAspect(16f / 9f);
                yield return Frames(detour, 1);
                Assert.That(detour.River.Backing.GetComponentInParent<Canvas>(), Is.SameAs(ending.Canvas));
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "st02-luting-ending-zh-960x540", 960, 540);
                AssertBodyFits(ending, "the ending (zh)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                ending.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "st02-luting-ending-en-960x540", 960, 540);
                AssertBodyFits(ending, "the ending (en)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertShortPortraitChoices(ending, detour.LayoutForViewportAspect, "st02-luting-ending", 1);

                Assert.That(ST02RiverLanternsFacts.TryRead(read, out ST02RiverLanternsRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.BidMode, Is.EqualTo(ST02BidMode.JointBidWithWrittenTerms));
                Assert.That(saved.Value.LockRescue, Is.EqualTo(ST02LockRescueMethod.BraceHullStressPoint));
                Assert.That(written, Is.Not.Empty);
                foreach (string key in written)
                    Assert.That(key, Does.StartWith("rpg.story.st02."), "Only ST-02's own facts are written.");

                Assert.That(goneOn, Is.Zero);
                ending.Choice(0).onClick.Invoke();
                Assert.That(goneOn, Is.EqualTo(1), "Leaving Luting goes on to Lu Jun once.");
                Assert.That(detour.IsActive, Is.False);
                Assert.That(detour.River, Is.Null);
                Assert.That(ReturnLutingLanternDetour.TryOffer(owner.transform, read,
                    (k, v) => values[k] = v, () => { }), Is.Null, "The festival is over: no more word.");
            }
            finally
            {
                detour?.Dispose();
                Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
            }
        }

        private static void AssertShortPortraitChoices(RpgStoryChoiceCardView card,
            Action<float> relayout, string stage, int choiceCount)
        {
            const float portraitAspect = 320f / 568f;
            float pixelsPerUnit = 568f / RpgUiTheme.LogicalCanvasSize(portraitAspect).y;
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    relayout(portraitAspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(card.Body.preferredHeight,
                        Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                        $"{stage} ({lang}) portrait body must fit.");
                    float previousBottom = float.PositiveInfinity;
                    for (int i = 0; i < choiceCount; i++)
                    {
                        Button choice = card.Choice(i);
                        Assert.That(choice.gameObject.activeInHierarchy && choice.IsInteractable(), Is.True,
                            $"{stage} ({lang}) choice {i} must be active and interactable.");
                        var rect = (RectTransform)choice.transform;
                        Assert.That(rect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                            $"{stage} ({lang}) choice {i} must meet the 44px portrait target floor.");
                        float top = rect.anchoredPosition.y + rect.rect.height * 0.5f;
                        Assert.That(top, Is.LessThan(previousBottom),
                            $"{stage} ({lang}) choice targets must not overlap.");
                        previousBottom = rect.anchoredPosition.y - rect.rect.height * 0.5f;
                        Text label = choice.GetComponentInChildren<Text>();
                        Assert.That(label, Is.Not.Null);
                        Assert.That(label.text, Is.Not.Empty);
                        Assert.That(label.preferredHeight,
                            Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                            $"{stage} ({lang}) choice {i} label must fit inside its button.");
                    }
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, $"{stage}-{suffix}-320x568", 320, 568);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                relayout(16f / 9f);
            }
        }

        private static void ReadThenChoose(ST02RiverLanternsView view, Button choice)
        {
            view.Pager.FinishAll();
            Assert.That(choice.isActiveAndEnabled && choice.IsInteractable(), Is.True, choice.name);
            choice.onClick.Invoke();
        }

        private static void AssertBodyFits(RpgStoryChoiceCardView card, string what)
        {
            Canvas.ForceUpdateCanvases();
            Assert.That(card.Body.preferredHeight,
                Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                what + " shows its last line.");
        }

        private static IEnumerator Frames(ReturnLutingLanternDetour detour, int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
                detour?.Tick(Time.unscaledDeltaTime);
            }
        }
    }
}
