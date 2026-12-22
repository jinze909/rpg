using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M00HanQiaoMeetingTests
    {
        [Test]
        public void OpeningOffersTheThreeAuthoredQuestionsInBothLanguages()
        {
            var sequence = Begin();
            var chinese = M00HanQiaoMeetingDialogue.Describe(sequence, true);
            var english = M00HanQiaoMeetingDialogue.Describe(sequence, false);

            Assert.That(chinese.Stage, Is.EqualTo(M00HanQiaoMeetingStage.AwaitingOpeningChoice));
            Assert.That(chinese.Text, Does.Contain("你没死"));
            Assert.That(chinese.Choices, Is.EqualTo(new[]
            {
                "战报上写我死了。", "你认出我了。", "沈砾呢？"
            }));
            Assert.That(english.Choices, Is.EqualTo(new[]
            {
                "The battle report says I died.", "You recognized me.", "Where is Shen Li?"
            }));
            Assert.That(chinese.CanContinue, Is.False);
        }

        [Test]
        public void EveryOpeningChoiceLeadsToTheFixedFortyOneCount()
        {
            // Keep all three authored choices in one ordinary NUnit case:
            // the exact-SHA evidence manifest intentionally expects [Test]
            // names rather than runtime-generated [TestCase] suffixes.
            foreach (M00HanQiaoOpeningChoice choice in new[]
            {
                M00HanQiaoOpeningChoice.QuestionTheReport,
                M00HanQiaoOpeningChoice.AcknowledgeRecognition,
                M00HanQiaoOpeningChoice.AskAboutShenLi
            })
            {
                var sequence = Begin();
                sequence.ChooseOpening(choice);
                var beat = M00HanQiaoMeetingDialogue.Describe(sequence, true);

                Assert.That(M00HanQiaoMeetingSequence.HanRansomCount, Is.EqualTo(41));
                Assert.That(beat.Stage, Is.EqualTo(M00HanQiaoMeetingStage.RansomCount),
                    "Opening choice: " + choice);
                Assert.That(beat.Text, Does.Contain("四十一个"));
                Assert.That(beat.CanContinue, Is.True);
                Assert.That(beat.Choices, Is.Empty);
            }
        }

        [Test]
        public void AskingAboutShenLiChangesTheFollowUpToTheFortyOneQuestion()
        {
            var sequence = Begin();
            sequence.ChooseOpening(M00HanQiaoOpeningChoice.AskAboutShenLi);
            sequence.Continue();

            var chinese = M00HanQiaoMeetingDialogue.Describe(sequence, true);
            var english = M00HanQiaoMeetingDialogue.Describe(sequence, false);

            Assert.That(sequence.AskedAboutShenLi, Is.True);
            Assert.That(chinese.Text, Does.Contain("那四十一个人里，有她吗？"));
            Assert.That(english.Text, Does.Contain("Was she among those forty-one?"));
            Assert.That(chinese.Text, Does.Contain("矿主鲁斯"));
            Assert.That(chinese.Text, Does.Contain("镜湾会盟"));
            Assert.That(english.Text, Does.Contain("Before the Jingwan summit"));
            Assert.That(english.Text, Does.Not.Contain("Mirror Bay"));
            Assert.That(chinese.Choices, Has.Length.EqualTo(2));
        }

        [Test]
        public void OtherOpeningQuestionsKeepTheDirectShenLiFollowUp()
        {
            foreach (M00HanQiaoOpeningChoice choice in new[]
            {
                M00HanQiaoOpeningChoice.QuestionTheReport,
                M00HanQiaoOpeningChoice.AcknowledgeRecognition
            })
            {
                var sequence = Begin();
                sequence.ChooseOpening(choice);
                sequence.Continue();

                var beat = M00HanQiaoMeetingDialogue.Describe(sequence, true);

                Assert.That(sequence.AskedAboutShenLi, Is.False,
                    "Opening choice: " + choice);
                Assert.That(beat.Text, Does.Contain("你：“沈砾呢？”"));
                Assert.That(beat.Text, Does.Not.Contain("那四十一个人里，有她吗？"));
            }
        }

        [Test]
        public void BothNextStepChoicesLeadToTheSameJiangAuntieAndLedgerClosing()
        {
            foreach (M00HanQiaoNextStepChoice choice in new[]
            {
                M00HanQiaoNextStepChoice.AskAboutTheBrokenBridge,
                M00HanQiaoNextStepChoice.ArrangeBoatToRedSalt
            })
            {
                var sequence = Begin();
                sequence.ChooseOpening(M00HanQiaoOpeningChoice.QuestionTheReport);
                sequence.Continue();
                sequence.ChooseNextStep(choice);

                var beat = M00HanQiaoMeetingDialogue.Describe(sequence, true);
                Assert.That(sequence.NextStepChoice, Is.EqualTo(choice));
                Assert.That(beat.Stage, Is.EqualTo(M00HanQiaoMeetingStage.Closing));
                Assert.That(beat.Text, Does.Contain("姜婶"));
                Assert.That(M00HanQiaoMeetingDialogue.Describe(sequence, false).Text,
                    Does.Contain("death benefits in your name"));
                Assert.That(beat.Text, Does.Contain("赎俘账册"));
                Assert.That(beat.Text, Does.Contain("涂了又写，写了又涂"),
                    "The ledger's inked-out name must follow the authoritative M00 script.");
                Assert.That(beat.CanContinue, Is.True);
            }
        }

        [Test]
        public void MeetingFinishesOnlyAfterTheLedgerClosingHasBeenPresented()
        {
            var sequence = Begin();
            sequence.ChooseOpening(M00HanQiaoOpeningChoice.AcknowledgeRecognition);
            sequence.Continue();
            sequence.ChooseNextStep(M00HanQiaoNextStepChoice.ArrangeBoatToRedSalt);

            Assert.That(sequence.IsComplete, Is.False);
            sequence.Continue();

            var beat = M00HanQiaoMeetingDialogue.Describe(sequence, false);
            Assert.That(sequence.IsComplete, Is.True);
            Assert.That(beat.Finished, Is.True);
            Assert.That(beat.Text, Is.Empty);
        }

        [Test]
        public void InvalidTransitionsAndRepeatedBeginAreRejected()
        {
            var sequence = new M00HanQiaoMeetingSequence();
            Assert.Throws<InvalidOperationException>(() => sequence.Continue());
            Assert.Throws<InvalidOperationException>(
                () => sequence.ChooseOpening(M00HanQiaoOpeningChoice.QuestionTheReport));
            Assert.Throws<InvalidOperationException>(
                () => M00HanQiaoMeetingDialogue.Describe(sequence, true));

            sequence.Begin();
            Assert.Throws<InvalidOperationException>(() => sequence.Begin());
            Assert.Throws<ArgumentOutOfRangeException>(
                () => sequence.ChooseOpening((M00HanQiaoOpeningChoice)99));
            sequence.ChooseOpening(M00HanQiaoOpeningChoice.QuestionTheReport);
            Assert.Throws<InvalidOperationException>(() => sequence.ChooseNextStep(
                M00HanQiaoNextStepChoice.ArrangeBoatToRedSalt));
            sequence.Continue();
            Assert.Throws<ArgumentOutOfRangeException>(
                () => sequence.ChooseNextStep((M00HanQiaoNextStepChoice)99));
        }

        [Test]
        public void FinishedChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            string previousLanguage = RpgUiLocalization.Language;
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("M00 Han Qiao choice persistence test");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                RpgDialoguePager.CharactersPerSecond = 0f;
                var sequence = Begin();
                using var view = new M00HanQiaoMeetingView(root.transform, sequence, _ => { });

                view.Pager.FinishAll();
                view.Pager.RevealPage();

                AssertChoiceControlsAcrossLocaleAndAspect(
                    view,
                    "M00 Han Qiao opening choice",
                    new[] { view.GetChoiceButton(0), view.GetChoiceButton(1), view.GetChoiceButton(2) });

                view.GetChoiceButton(0).onClick.Invoke();
                Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.RansomCount));
                view.Pager.FinishAll();
                view.Pager.RevealPage();
                view.ContinueButton.onClick.Invoke();
                Assert.That(sequence.Stage, Is.EqualTo(M00HanQiaoMeetingStage.AwaitingNextStepChoice));

                view.Pager.FinishAll();
                view.Pager.RevealPage();

                AssertChoiceControlsAcrossLocaleAndAspect(
                    view,
                    "M00 Han Qiao next-step choice",
                    new[] { view.GetChoiceButton(0), view.GetChoiceButton(1) });
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = previousTyping;
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertChoiceControlsAcrossLocaleAndAspect(
            M00HanQiaoMeetingView view, string stageName, Button[] buttons)
        {
            var sizes = new[] { new Vector2Int(960, 540), new Vector2Int(320, 800) };
            foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                RpgUiLocalization.SetLanguage(lang);
                foreach (Vector2Int size in sizes)
                {
                    view.LayoutForViewportAspect((float)size.x / size.y);
                    Canvas.ForceUpdateCanvases();
                    string context = $"{stageName} ({lang}, {size.x}x{size.y})";

                    Assert.That(view.Pager.IsReading, Is.False,
                        context + " must keep finished choices visible after language/aspect changes.");
                    Assert.That(view.Pager.ChoiceAlpha, Is.EqualTo(1f).Within(0.001f),
                        context + " choices must stay at full opacity.");
                    Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.False,
                        context + " next button must stay hidden once choices are shown.");

                    for (int i = 0; i < buttons.Length; i++)
                    {
                        Button button = buttons[i];
                        Assert.That(button.gameObject.activeInHierarchy, Is.True,
                            context + " button " + i + " must be visible.");
                        Assert.That(button.interactable, Is.True,
                            context + " button " + i + " must be interactable.");

                        Text label = button.GetComponentInChildren<Text>();
                        Assert.That(label, Is.Not.Null, context + " label " + i);
                        Assert.That(string.IsNullOrEmpty(label.text), Is.False,
                            context + " label " + i + " must not be empty.");

                        Rect labelRect = label.rectTransform.rect;
                        Assert.That(labelRect.width, Is.GreaterThan(0f), context + " label " + i);
                        Assert.That(labelRect.height, Is.GreaterThan(0f), context + " label " + i);

                        TextGenerationSettings actualSettings = label.GetGenerationSettings(labelRect.size);
                        var actual = new TextGenerator();
                        Assert.That(actual.Populate(RpgCjkText.DrawnTextOf(label), actualSettings), Is.True,
                            context + " label " + i + " failed to populate.");
                        Assert.That(actual.characterCountVisible, Is.GreaterThan(0),
                            context + " label " + i + " must render visible characters.");

                        TextGenerationSettings settings = actualSettings;
                        if (label.resizeTextForBestFit && actual.fontSizeUsedForBestFit > 0)
                        {
                            settings.resizeTextForBestFit = false;
                            settings.fontSize = Mathf.RoundToInt(
                                actual.fontSizeUsedForBestFit / Mathf.Max(0.0001f, settings.scaleFactor));
                        }
                        settings.verticalOverflow = VerticalWrapMode.Overflow;
                        var unclipped = new TextGenerator();
                        Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True,
                            context + " label " + i + " failed to populate unclipped.");
                        Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                            context + " label " + i + " is clipped.");
                    }
                }
            }
        }

        private static M00HanQiaoMeetingSequence Begin()
        {
            var sequence = new M00HanQiaoMeetingSequence();
            sequence.Begin();
            return sequence;
        }
    }
}
