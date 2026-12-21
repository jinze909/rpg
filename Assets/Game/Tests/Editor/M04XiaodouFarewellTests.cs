using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04XiaodouFarewellTests
    {
        [Test]
        public void M00PromptMemoryOnlyRecognizesCanonicalSavedChoices()
        {
            bool prompted;
            Assert.That(ReturnOpeningContinuation.TryReadXiaodouPrompted(
                (Func<string, int>)null, out prompted), Is.False);
            Assert.That(prompted, Is.False);

            Assert.That(ReturnOpeningContinuation.TryReadXiaodouPrompted(key =>
            {
                Assert.That(key, Is.EqualTo(M00MemorialSquare.XiaodouPromptedKey));
                return 0;
            }, out prompted), Is.True);
            Assert.That(prompted, Is.False, "Choosing not to prompt remains an explicit choice.");

            Assert.That(ReturnOpeningContinuation.TryReadXiaodouPrompted(_ => 1,
                out prompted), Is.True);
            Assert.That(prompted, Is.True, "The actual M00 stage prompt remains remembered.");

            foreach (int value in new[] { -1, 2, int.MaxValue })
            {
                Assert.That(ReturnOpeningContinuation.TryReadXiaodouPrompted(
                    _ => value, out prompted), Is.False,
                    "Malformed M00 prompt code must not be treated as a real choice: " + value);
                Assert.That(prompted, Is.False);
            }
        }

        [Test]
        public void XiaodouReadDistinguishesUnplayedFarewellFromAnExplicitStageLine()
        {
            bool taught;
            Assert.That(M04XiaodouFarewellFacts.TryRead((Func<string, int>)null, out taught),
                Is.False);
            Assert.That(taught, Is.False);
            foreach (int value in new[] { 0, -1, 3, int.MaxValue })
            {
                Assert.That(M04XiaodouFarewellFacts.TryRead(key =>
                {
                    Assert.That(key, Is.EqualTo(M04XiaodouFarewellFacts.RealLineKey));
                    return value;
                }, out taught), Is.False, "Invalid/unset farewell fact: " + value);
                Assert.That(taught, Is.False);
            }

            Assert.That(M04XiaodouFarewellFacts.TryRead(_ => 2, out taught), Is.True);
            Assert.That(taught, Is.False, "Explicitly keeping the play's line is recorded.");
            Assert.That(M04XiaodouFarewellFacts.TryRead(_ => 1, out taught), Is.True);
            Assert.That(taught, Is.True, "The actual bridge line was taught to Xiaodou.");
        }

        [Test]
        public void TeachingTheRealLineUsesActualPriorPromptHistory()
        {
            // Keep both previously learned line histories in one test inventory entry.
            foreach (bool prompted in new[] { true, false })
            {
                var farewell = new M04XiaodouFarewell(prompted);
                Assert.Throws<InvalidOperationException>(() => M04XiaodouFarewellFacts.TryRecord(farewell));
                farewell.Begin();
                farewell.ReceiveCandy();
                farewell.AnswerChild(M04XiaodouAnswer.TeachRealLine);
                string zh = M04XiaodouFarewellCopy.Describe(farewell, true);
                string en = M04XiaodouFarewellCopy.Describe(farewell, false);
                Assert.That(zh, Does.Contain("谁带了多余的绳子"));
                Assert.That(en, Does.Contain("Who has spare rope"));
                Assert.That(zh, Does.Contain("已经过了桥").And.Contain("稳住主缆"));
                Assert.That(en, Does.Contain("were already across").And.Contain("The main cable"));
                Assert.That(zh.Contains("帮我提词"), Is.EqualTo(prompted));
                farewell.SayGoodbye();
                Assert.That(farewell.TaughtRealLine, Is.True);
                Assert.That(M04XiaodouFarewellCopy.Choices(farewell, true), Is.Empty);
            }
        }

        // SCENE_SCRIPT_M04 一·船工聚餐与阿鸢的歌 comes first, then Xiaodou.
        [Test]
        public void TheCrewSupperComesBeforeXiaodouArrives()
        {
            var farewell = new M04XiaodouFarewell(true);
            farewell.Begin();
            string zh = M04XiaodouFarewellCopy.Describe(farewell, true);
            string en = M04XiaodouFarewellCopy.Describe(farewell, false);
            Assert.That(zh, Does.Contain("白沙埋铁锚").And.Contain("白沙埋旧刀").And.Contain("左手护着碗沿"));
            Assert.That(en, Does.Contain("iron anchor").And.Contain("old blade").And.Contain("guarding the rim"));
            Assert.That(zh.IndexOf("拍得一点也不齐", StringComparison.Ordinal),
                Is.LessThan(zh.IndexOf("小豆从街口跑来", StringComparison.Ordinal)),
                "Xiaodou runs up after the supper.");
            Assert.That(zh, Does.Not.Contain("栈桥边飘着杂鱼汤的味道"),
                "The one-line summary of the supper is gone now the supper is played.");
        }

        [Test]
        public void KeepingTheStageLineNeverTeachesTheTruthOrBooksVoyage()
        {
            var farewell = new M04XiaodouFarewell(true);
            farewell.Begin();
            farewell.ReceiveCandy();
            Assert.That(M04XiaodouFarewellCopy.Choices(farewell, true), Has.Length.EqualTo(2));
            farewell.AnswerChild(M04XiaodouAnswer.KeepStageLine);
            Assert.That(farewell.TaughtRealLine, Is.False);
            Assert.That(M04XiaodouFarewellCopy.Describe(farewell, true),
                Does.Contain("替我谢谢姜婶"));
            farewell.SayGoodbye();
            Assert.That(farewell.Stage, Is.EqualTo(M04FarewellStage.Complete));
        }

        [Test]
        public void RejectsSkippedOrRepeatedChoicesAndInvalidCodes()
        {
            var farewell = new M04XiaodouFarewell(false);
            Assert.Throws<InvalidOperationException>(() => farewell.ReceiveCandy());
            farewell.Begin();
            Assert.Throws<InvalidOperationException>(() => farewell.AnswerChild(M04XiaodouAnswer.TeachRealLine));
            farewell.ReceiveCandy();
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                farewell.AnswerChild((M04XiaodouAnswer)42));
            Assert.Throws<InvalidOperationException>(() => farewell.SayGoodbye());
            farewell.AnswerChild(M04XiaodouAnswer.KeepStageLine);
            farewell.SayGoodbye();
            Assert.Throws<InvalidOperationException>(() => farewell.AnswerChild(M04XiaodouAnswer.TeachRealLine));
            Assert.Throws<ArgumentNullException>(() => M04XiaodouFarewellFacts.TryRecord(null));
        }

        [Test]
        public void InterruptedFarewellWritePreservesEachChoiceAndAllowsOneRetry()
        {
            foreach (var answer in new[]
            {
                M04XiaodouAnswer.TeachRealLine,
                M04XiaodouAnswer.KeepStageLine
            })
            {
                var root = new GameObject("M04 Xiaodou retry " + answer);
                M04XiaodouFarewellView view = null;
                try
                {
                    int attempts = 0;
                    int saved = 0;
                    bool interrupt = true;
                    view = new M04XiaodouFarewellView(root.transform, true, farewell =>
                    {
                        attempts++;
                        Assert.That(farewell.Stage, Is.EqualTo(M04FarewellStage.Complete));
                        Assert.That(farewell.Answer, Is.EqualTo(answer));
                        Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);
                        // Reentrant direct submit while host is saving must
                        // not invoke this callback a second time.
                        view.AdvanceButton.onClick.Invoke();
                        view.GetChoiceButton(0).onClick.Invoke();
                        if (interrupt)
                            throw new InvalidOperationException("Interrupted Makinom write");
                        saved++;
                    });

                    view.AdvanceButton.onClick.Invoke();
                    view.GetChoiceButton((int)answer).onClick.Invoke();
                    Assert.Throws<InvalidOperationException>(() =>
                        view.AdvanceButton.onClick.Invoke());
                    Assert.That(attempts, Is.EqualTo(1));
                    Assert.That(saved, Is.Zero);
                    Assert.That(view.Encounter.Stage,
                        Is.EqualTo(M04FarewellStage.HearingResponse));
                    Assert.That(view.Encounter.Answer, Is.EqualTo(answer));
                    Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.True);

                    interrupt = false;
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(attempts, Is.EqualTo(2));
                    Assert.That(saved, Is.EqualTo(1));
                    Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.Complete));
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(saved, Is.EqualTo(1));
                }
                finally
                {
                    view?.Dispose();
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void DestroyedFarewellCanvasIgnoresLanguageAndLayoutWithoutRecordingAChoice()
        {
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                // Exercise both owner layout and localization callback as the
                // first operation after Unity destroys the scene parent.
                foreach (bool layoutFirst in new[] { true, false })
                {
                    var root = new GameObject("Destroyed Xiaodou farewell");
                    M04XiaodouFarewellView view = null;
                    try
                    {
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        int recorded = 0;
                        view = new M04XiaodouFarewellView(
                            root.transform, false, _ => recorded++);
                        Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.Greeting));

                        UnityEngine.Object.DestroyImmediate(root);
                        root = null;
                        if (layoutFirst)
                            Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
                        Assert.DoesNotThrow(() =>
                            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                        Assert.DoesNotThrow(() => view.LayoutForViewportAspect(32f / 9f));
                        Assert.DoesNotThrow(() => view.Refresh());
                        Assert.DoesNotThrow(() => view.Dispose());
                        Assert.DoesNotThrow(() => view.Dispose());
                        Assert.DoesNotThrow(() =>
                            RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                        Assert.That(recorded, Is.Zero,
                            "Destroying the scene must not record a farewell answer.");
                        Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.Greeting));
                    }
                    finally
                    {
                        view?.Dispose();
                        if (root != null)
                            UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
        }

        [Test]
        public void UguiRequiresARealDecisionAndDeliversResultExactlyOnce()
        {
            var root = new GameObject("M04 farewell test root");
            M04XiaodouFarewellView view = null;
            string prior = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                int count = 0;
                M04XiaodouFarewell result = null;
                view = new M04XiaodouFarewellView(root.transform, true,
                    finished => { count++; result = finished; });
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.ChoosingTrueLine));
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);
                view.GetChoiceButton(0).onClick.Invoke();
                Assert.That(view.Dialogue.text, Does.Contain("帮我提词"));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(count, Is.EqualTo(1));
                Assert.That(result.TaughtRealLine, Is.True);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(count, Is.EqualTo(1));
                view.LayoutForViewportAspect(9f / 16f);
                view.LayoutForViewportAspect(32f / 9f);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(prior);
            }
        }

        [Test]
        public void XiaodouTakesTheNameplateAndNarrationRestoresThePlaceInEnglish() =>
            XiaodouTakesTheNameplateAndNarrationRestoresThePlace("en", "Xiaodou", "XIAODOU");
        [Test]
        public void XiaodouTakesTheNameplateAndNarrationRestoresThePlaceInChinese() =>
            XiaodouTakesTheNameplateAndNarrationRestoresThePlace("zh", "小豆", "小豆的糖人");

        private void XiaodouTakesTheNameplateAndNarrationRestoresThePlace(string language,
            string speaker, string place)
        {
            var root = new GameObject("M04 Xiaodou nameplate " + language);
            M04XiaodouFarewellView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language == "zh"
                    ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                view = new M04XiaodouFarewellView(root.transform, false, _ => { });
                RpgDialoguePager pager = view.Pager;
                Color speakerColor = RpgDialoguePager.SpeakerColor(speaker).Value;
                Assert.That(pager.SpeakerPages, Is.True);
                Assert.That(pager.CurrentSpeaker, Is.Null, "The jetty opens on narration.");
                Assert.That(view.Heading.text, Does.Contain(place));

                // The sweet: Xiaodou's line has its own page, under her name.
                M04QiQueCupTests.TurnToSpeaker(pager, speaker);
                Assert.That(view.Heading.text, Is.EqualTo(speaker));
                Assert.That(view.Heading.color, Is.EqualTo(speakerColor));

                // The sugar figure: she recites under her name, then waits for
                // praise in narration, under the place title again.
                pager.FinishAll();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.ChoosingTrueLine));
                Assert.That(pager.CurrentSpeaker, Is.Null);
                Assert.That(view.Heading.text, Does.Contain(place));
                M04QiQueCupTests.TurnToSpeaker(pager, speaker);
                Assert.That(view.Heading.text, Is.EqualTo(speaker));
                M04QiQueCupTests.TurnPastSpeech(pager);
                Assert.That(pager.CurrentSpeaker, Is.Null);
                Assert.That(view.Heading.text, Does.Contain(place), "Narration restores the place title.");
                Assert.That(view.Heading.color, Is.Not.EqualTo(speakerColor));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedChoiceAndAdvanceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M04 Xiaodou finished persistence");
            M04XiaodouFarewellView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M04XiaodouFarewellView(root.transform, true, _ => { });
                view.LayoutForViewportAspect(16f / 9f);

                // Stage 1: Greeting advance button stays visible after reading finishes.
                view.Pager.FinishAll();
                AssertFinishedControlsVisible(view, view.AdvanceButton);
                ExerciseLanguageAndAspectChanges(view, view.AdvanceButton);

                // Stage 2: ChoosingTrueLine two choice buttons stay visible after reading finishes.
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.ChoosingTrueLine));
                view.Pager.FinishAll();
                AssertFinishedControlsVisible(view, view.GetChoiceButton(0), view.GetChoiceButton(1));
                ExerciseLanguageAndAspectChanges(view, view.GetChoiceButton(0), view.GetChoiceButton(1));
                AssertPortraitAnswerTargets(view);
                view.LayoutForViewportAspect(16f / 9f);

                // Stage 3: HearingResponse advance button stays visible after reading finishes.
                view.GetChoiceButton(0).onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.HearingResponse));
                view.Pager.FinishAll();
                AssertFinishedControlsVisible(view, view.AdvanceButton);
                ExerciseLanguageAndAspectChanges(view, view.AdvanceButton);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitAnswerTargets(M04XiaodouFarewellView view)
        {
            view.LayoutForViewportAspect(320f / 568f);
            Canvas.ForceUpdateCanvases();
            var first = (RectTransform)view.GetChoiceButton(0).transform;
            var second = (RectTransform)view.GetChoiceButton(1).transform;
            var paper = (RectTransform)first.parent.Find("M04 Xiaodou farewell canvas paper");
            Assert.That(paper, Is.Not.Null);
            float scale = 320f / RpgUiTheme.ReferenceWidth;
            Assert.That(first.rect.height * scale, Is.GreaterThanOrEqualTo(44f - 0.01f));
            Assert.That(second.rect.height * scale, Is.GreaterThanOrEqualTo(44f - 0.01f));
            Assert.That((first.anchoredPosition.y + first.rect.yMin) -
                        (second.anchoredPosition.y + second.rect.yMax), Is.GreaterThan(0f));
            Assert.That(second.anchoredPosition.y + second.rect.yMin,
                Is.GreaterThan(paper.anchoredPosition.y + paper.rect.yMin));
            AssertFinishedControlsVisible(view, view.GetChoiceButton(0), view.GetChoiceButton(1));
        }

        private static void ExerciseLanguageAndAspectChanges(M04XiaodouFarewellView view,
            params Button[] expectedControls)
        {
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            AssertFinishedControlsVisible(view, expectedControls);

            view.LayoutForViewportAspect(320f / 800f);
            AssertFinishedControlsVisible(view, expectedControls);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            AssertFinishedControlsVisible(view, expectedControls);

            view.LayoutForViewportAspect(16f / 9f);
            AssertFinishedControlsVisible(view, expectedControls);
        }

        private static void AssertFinishedControlsVisible(M04XiaodouFarewellView view,
            params Button[] expectedControls)
        {
            Assert.That(view.Pager.IsReading, Is.False);
            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.False);
            foreach (Button button in expectedControls)
            {
                Assert.That(button.gameObject.activeInHierarchy, Is.True, button.name);
                Assert.That(button.interactable, Is.True, button.name);
                CanvasGroup group = button.GetComponent<CanvasGroup>();
                if (group != null)
                {
                    Assert.That(group.alpha, Is.EqualTo(1f), button.name);
                    Assert.That(group.interactable, Is.True, button.name);
                    Assert.That(group.blocksRaycasts, Is.True, button.name);
                }
            }
        }
    }
}
