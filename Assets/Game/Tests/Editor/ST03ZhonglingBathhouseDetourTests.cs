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
    /// ST-03 ("第三声钟") in its scripted window (STORY_OUTLINE.md M02
    /// "独立窗口"): after the word from Luting and before Lu Jun's camp,
    /// word comes from Zhongling. Going plays the bathhouse tale at
    /// Zhongling by night and reads how the bathhouse ended; not going
    /// writes nothing. The opening's own route through the window is walked
    /// by M03LiveCoastHandoffTests.SkipTheBathhouseWord.
    /// </summary>
    public sealed class ST03ZhonglingBathhouseDetourTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("ST03 Zhongling tests");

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
            var detour = ReturnZhonglingBathhouseDetour.TryOffer(root.transform, Read(values),
                (key, value) => { written.Add(key); values[key] = value; }, () => goneOn++);
            Assert.That(detour, Is.Not.Null, "A fresh save can still answer the notes.");
            RpgStoryChoiceCardView card = detour.Card;
            Assert.That(card, Is.Not.Null);
            Assert.That(detour.IsActive, Is.True);
            Assert.That(detour.AtZhongling, Is.False);
            Assert.That(detour.Night, Is.Not.Null, "The word is read over Zhongling at night.");

            card.Choice(ReturnZhonglingBathhouseDetour.SkipChoice).onClick.Invoke();
            card.Choice(ReturnZhonglingBathhouseDetour.SkipChoice).onClick.Invoke();
            Assert.That(goneOn, Is.EqualTo(1), "Not going goes on to Lu Jun exactly once.");
            Assert.That(written, Is.Empty, "Leaving the notes unanswered is not a saved fact.");
            Assert.That(detour.IsActive, Is.False);
            Assert.That(card.IsDisposed, Is.True);
            Assert.That(detour.Night, Is.Null);
        }

        [Test]
        public void ASettledOrHalfSavedBathhouseSendsNoWord()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Read(values);
            values[ST03BathhouseFacts.PendingChoiceKey] = 1;
            Assert.That(ReturnZhonglingBathhouseDetour.TryOffer(root.transform, read,
                (k, v) => values[k] = v, () => { }), Is.Null, "A half-saved plan sends no word.");
            values.Clear();
            Assert.That(ST03BathhouseFacts.TryRecord(new ST03BathhouseRecord(
                ST03BathhouseChoice.ElderRunLaundryBackroom, true, true, true, true),
                read, (k, v) => values[k] = v), Is.True);
            Assert.That(ReturnZhonglingBathhouseDetour.TryOffer(root.transform, read,
                (k, v) => values[k] = v, () => { }), Is.Null, "A settled bathhouse sends no word.");
        }

        [UnityTest]
        public IEnumerator GoingToZhonglingPlaysTheBathhouseAndReadsItsEnd()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Closures created before the reload would be lost: the visit
            // runs in its own iterator.
            yield return RunVisit();
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunVisit()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("ST03 Zhongling visit");
            string language = RpgUiLocalization.Language;
            ReturnZhonglingBathhouseDetour detour = null;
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
                detour = ReturnZhonglingBathhouseDetour.TryOffer(owner.transform, read,
                    (key, value) => { written.Add(key); values[key] = value; }, () => goneOn++);
                Assert.That(detour, Is.Not.Null);
                detour.LeavingTown = () => leftTown++;

                RpgStoryChoiceCardView word = detour.Card;
                Assert.That(word.Body.text.Replace("\n", ""), Does.Contain("第三声钟，再开一次门"));
                Assert.That(word.Choice(ReturnZhonglingBathhouseDetour.SkipChoice).GetComponentInChildren<Text>().text,
                    Is.EqualTo("这次不去"));
                word.LayoutForViewportAspect(16f / 9f);
                detour.LayoutForViewportAspect(16f / 9f);
                yield return Frames(detour, 2);
                Assert.That(detour.Night.Backing.GetComponentInParent<Canvas>(), Is.SameAs(word.Canvas),
                    "Zhongling's night goes under the word's card.");
                Assert.That(detour.Night.BathhouseDoor, Is.Not.Null, "The bathhouse door is lit on the street.");
                RpgFrameCapture.CaptureOverlayCanvasAt(word.Canvas, "st03-zhongling-word-zh-960x540", 960, 540);
                AssertBodyFits(word, "the word from Zhongling (zh)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertBodyFits(word, "the word from Zhongling (en)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                word.Choice(ReturnZhonglingBathhouseDetour.GoChoice).onClick.Invoke();
                yield return Frames(detour, 2);
                Assert.That(leftTown, Is.EqualTo(1), "Setting off lets Linchao go.");
                Assert.That(detour.AtZhongling, Is.True);
                ST03BathhouseView view = detour.ActiveView;
                Assert.That(view, Is.Not.Null, "Zhongling's tale opens.");
                Assert.That(word.IsDisposed, Is.True);
                view.LayoutForViewportAspect(16f / 9f);
                detour.LayoutForViewportAspect(16f / 9f);
                yield return Frames(detour, 1);
                Canvas sceneCanvas = view.Panel.GetComponentInParent<Canvas>();
                Assert.That(detour.Night.Backing.GetComponentInParent<Canvas>(), Is.SameAs(sceneCanvas),
                    "Zhongling's night goes under the scene panel.");
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(sceneCanvas, "st03-zhongling-closed-zh-960x540", 960, 540);

                ReadThenChoose(view, view.BoilerClueButton);
                ReadThenChoose(view, view.LockersClueButton);
                ReadThenChoose(view, view.LettersClueButton);
                Assert.That(view.Session.Phase, Is.EqualTo(ST03BathhousePhase.MeetResidentsAtCareHome));
                ReadThenChoose(view, view.InterviewWuSuButton);
                ReadThenChoose(view, view.MakeSafeRouteButton);
                ReadThenChoose(view, view.CompleteTrialNightButton);
                ReadThenChoose(view, view.ReconcileBudgetButton);
                Assert.That(view.Session.Phase, Is.EqualTo(ST03BathhousePhase.CompareOperatingPlans));
                Assert.That(written, Is.Empty, "Nothing is saved before the plan is chosen.");
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(sceneCanvas, "st03-zhongling-plans-zh-960x540", 960, 540);

                ReadThenChoose(view, view.ReopenSubsidizedButton);
                yield return Frames(detour, 2);

                Assert.That(detour.ActiveView, Is.Null, "The saved plan closes its panel.");
                Assert.That(detour.ShowingEnding, Is.True, "How the bathhouse ended is read before leaving.");
                RpgStoryChoiceCardView ending = detour.Card;
                Assert.That(ending, Is.Not.Null);
                Assert.That(ending.Body.text.Replace("\n", ""), Does.Contain("伍肃坐上了柜台"));
                ending.LayoutForViewportAspect(16f / 9f);
                detour.LayoutForViewportAspect(16f / 9f);
                yield return Frames(detour, 1);
                Assert.That(detour.Night.Backing.GetComponentInParent<Canvas>(), Is.SameAs(ending.Canvas));
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "st03-zhongling-ending-zh-960x540", 960, 540);
                AssertBodyFits(ending, "the ending (zh)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                ending.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "st03-zhongling-ending-en-960x540", 960, 540);
                AssertBodyFits(ending, "the ending (en)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                Assert.That(ST03BathhouseFacts.TryRead(read, out ST03BathhouseRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Choice, Is.EqualTo(ST03BathhouseChoice.ReopenWithSubsidizedHours));
                Assert.That(written, Is.Not.Empty);
                foreach (string key in written)
                    Assert.That(key, Does.StartWith("rpg.story.st03."), "Only ST-03's own facts are written.");

                Assert.That(goneOn, Is.Zero);
                ending.Choice(0).onClick.Invoke();
                Assert.That(goneOn, Is.EqualTo(1), "Leaving Zhongling goes on to Lu Jun once.");
                Assert.That(detour.IsActive, Is.False);
                Assert.That(detour.Night, Is.Null);
                Assert.That(ReturnZhonglingBathhouseDetour.TryOffer(owner.transform, read,
                    (k, v) => values[k] = v, () => { }), Is.Null, "The bathhouse is settled: no more word.");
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

        private static void ReadThenChoose(ST03BathhouseView view, Button choice)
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

        private static IEnumerator Frames(ReturnZhonglingBathhouseDetour detour, int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
                detour?.Tick(Time.unscaledDeltaTime);
            }
        }
    }
}
