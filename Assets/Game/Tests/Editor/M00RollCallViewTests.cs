using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M00RollCallViewTests
    {
        private GameObject root;
        private M00RollCallView view;

        [TearDown]
        public void TearDown()
        {
            if (view != null)
                view.Dispose();
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
        }

        [Test]
        public void AnsweringFirstCallHidesFurtherChoicesAndContinuesWithFirstCallFact()
        {
            M00RollCallSequence sequence = Begin();
            M00RollCallOutcome? continued = null;
            view = new M00RollCallView(root.transform, sequence, outcome => continued = outcome);

            Assert.That(view.CurrentBeat.CallNumber, Is.EqualTo(1));
            Assert.That(view.CurrentBeat.CanRespond, Is.True);
            Assert.That(ActiveChoices(), Is.EqualTo(3));
            Assert.That(Label(view.GetChoiceButton(0)), Is.EqualTo(view.CurrentBeat.Choices[0]));

            view.GetChoiceButton(0).onClick.Invoke();

            Assert.That(sequence.IsComplete, Is.True);
            Assert.That(sequence.CallsMade, Is.EqualTo(1));
            Assert.That(view.CurrentBeat.IdentityRevealValue, Is.EqualTo("应声第1遍"));
            Assert.That(ActiveChoices(), Is.Zero);
            Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);

            view.ContinueButton.onClick.Invoke();
            Assert.That(continued, Is.EqualTo(M00RollCallOutcome.AnsweredFirst));
        }

        [Test]
        public void SilenceRequiresAnExplicitPauseAdvanceBeforeSecondResponseWindow()
        {
            M00RollCallSequence sequence = Begin();
            view = new M00RollCallView(root.transform, sequence, null);

            view.GetChoiceButton(1).onClick.Invoke();

            Assert.That(view.IsWaitingForNextCall, Is.True);
            Assert.That(ActiveChoices(), Is.Zero);
            Assert.That(view.CurrentBeat.Finished, Is.False);
            Assert.That(view.AdvanceAfterUnansweredCall(), Is.True);
            Assert.That(view.CallsMade, Is.EqualTo(2));
            Assert.That(view.CurrentBeat.SpeakerLine,
                Does.Contain(RpgUiLocalization.Language == RpgUiLocalization.Chinese
                    ? "第二遍" : "call 2"));
            Assert.That(ActiveChoices(), Is.EqualTo(3));

            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(sequence.Outcome, Is.EqualTo(M00RollCallOutcome.AnsweredSecond));
            Assert.That(view.CurrentBeat.IdentityRevealValue, Is.EqualTo("应声第2遍"));
        }

        [Test]
        public void LeavingCrowdKeepsThreeSpokenCallsWithoutFurtherChoiceWindows()
        {
            M00RollCallSequence sequence = Begin();
            view = new M00RollCallView(root.transform, sequence, null);

            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.IsWaitingForNextCall, Is.True);
            Assert.That(view.AdvanceAfterUnansweredCall(), Is.False);
            Assert.That(view.CallsMade, Is.EqualTo(2));
            Assert.That(ActiveChoices(), Is.Zero);
            Assert.That(view.CurrentBeat.SpeakerLine, Does.Contain("call 2"));

            Assert.That(view.AdvanceAfterUnansweredCall(), Is.False);
            Assert.That(view.CallsMade, Is.EqualTo(3));
            Assert.That(view.CurrentBeat.Finished, Is.True);
            Assert.That(view.CurrentBeat.IdentityRevealValue, Is.EqualTo("离开人群"));
            Assert.That(view.CurrentBeat.SpeakerLine,
                Does.Contain(RpgUiLocalization.Language == RpgUiLocalization.Chinese
                    ? "离开的方向" : "where you left"));
            Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void ThreeSilentCallsFindThePlayerStillInTheCrowd()
        {
            M00RollCallSequence sequence = Begin();
            view = new M00RollCallView(root.transform, sequence, null);

            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.AdvanceAfterUnansweredCall(), Is.True);
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.AdvanceAfterUnansweredCall(), Is.True);
            view.GetChoiceButton(1).onClick.Invoke();

            Assert.That(sequence.Outcome, Is.EqualTo(M00RollCallOutcome.Silent));
            Assert.That(view.CurrentBeat.IdentityRevealValue, Is.EqualTo("沉默"));
            Assert.That(view.CurrentBeat.SpeakerLine,
                Does.Contain(RpgUiLocalization.Language == RpgUiLocalization.Chinese
                    ? "人群里找到你" : "finds you in the crowd"));
            Assert.That(ActiveChoices(), Is.Zero);
        }

        [Test]
        public void LiveLocaleChangeUpdatesEveryRollCallLabelWithoutResettingTheResponse()
        {
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                M00RollCallSequence sequence = Begin();
                view = new M00RollCallView(root.transform, sequence, null);
                Text heading = Array.Find(root.GetComponentsInChildren<Text>(true),
                    label => label.text == "THE TWELFTH-YEAR ROLL CALL");
                Assert.That(heading, Is.Not.Null);
                Font englishFont = heading.font;
                Assert.That(Label(view.ContinueButton), Is.EqualTo("Continue"));

                view.GetChoiceButton(1).onClick.Invoke();
                Assert.That(view.IsWaitingForNextCall, Is.True);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                // No explicit Refresh call: the real locale-change event must
                // update labels even while the name is between attempts.
                Assert.That(heading.text, Is.EqualTo("第十二年的点名"));
                Assert.That(Label(view.ContinueButton), Is.EqualTo("继续"));
                Assert.That(view.SpeakerText.text, Is.EqualTo(view.CurrentBeat.SpeakerLine));
                Assert.That(view.GuidanceText.text, Is.EqualTo(view.CurrentBeat.Guidance));
                Assert.That(heading.font, Is.SameAs(view.SpeakerText.font));
                Assert.That(sequence.CallsMade, Is.EqualTo(1));
                Assert.That(sequence.Outcome, Is.EqualTo(M00RollCallOutcome.Pending));

                Assert.That(view.AdvanceAfterUnansweredCall(), Is.True);
                Assert.That(Label(view.GetChoiceButton(0)),
                    Is.EqualTo(view.CurrentBeat.Choices[0]));
                Assert.That(view.GetChoiceButton(0).GetComponentInChildren<Text>(true).font,
                    Is.SameAs(view.SpeakerText.font));
                view.GetChoiceButton(0).onClick.Invoke();
                Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(heading.text, Is.EqualTo("THE TWELFTH-YEAR ROLL CALL"));
                Assert.That(Label(view.ContinueButton), Is.EqualTo("Continue"));
                Assert.That(heading.font, Is.SameAs(englishFont),
                    "Switching back to EN must restore the Latin face, not keep the CJK font.");
                Assert.That(sequence.Outcome, Is.EqualTo(M00RollCallOutcome.AnsweredSecond));
                Assert.That(sequence.CallsMade, Is.EqualTo(2));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
        }

        [Test]
        public void ViewFitsPortraitAndUltrawideWithoutChangingRollCallState()
        {
            M00RollCallSequence sequence = Begin();
            view = new M00RollCallView(root.transform, sequence, null);

            view.LayoutForViewportAspect(9f / 16f);
            float portraitScale = view.SpeakerText.rectTransform.parent.localScale.x;
            view.LayoutForViewportAspect(32f / 9f);
            float ultrawideScale = view.SpeakerText.rectTransform.parent.localScale.x;

            Assert.That(portraitScale, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
            Assert.That(ultrawideScale, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
            Assert.That(sequence.CallsMade, Is.EqualTo(1));
            Assert.That(sequence.IsAwaitingResponse, Is.True);
        }

        [Test]
        public void DestroyedViewSafelyHandlesLayoutBeforeLocaleChange()
        {
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                M00RollCallSequence sequence = Begin();
                view = new M00RollCallView(root.transform, sequence, null);

                UnityEngine.Object.DestroyImmediate(root);
                root = null;

                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
                Assert.DoesNotThrow(() =>
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => view.Dispose());
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
        }

        [Test]
        public void HostFailureOnContinueRestoresButtonAndBlocksReentrantSubmit()
        {
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                M00RollCallSequence sequence = Begin();
                int attempts = 0;
                int completed = 0;
                M00RollCallOutcome? deliveredOutcome = null;
                bool failOnce = true;

                view = new M00RollCallView(root.transform, sequence, outcome =>
                {
                    attempts++;
                    Assert.That(outcome, Is.EqualTo(M00RollCallOutcome.AnsweredFirst));
                    Assert.That(sequence.CallsMade, Is.EqualTo(1));
                    Assert.That(view.ContinueButton.gameObject.activeSelf, Is.False);
                    view.ContinueButton.onClick.Invoke();
                    if (failOnce)
                    {
                        failOnce = false;
                        throw new InvalidOperationException("host transition failed");
                    }

                    deliveredOutcome = outcome;
                    completed++;
                });

                view.GetChoiceButton(0).onClick.Invoke();
                Assert.That(sequence.IsComplete, Is.True);
                Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);
                Assert.That(Label(view.ContinueButton), Is.EqualTo("Continue"));

                Assert.Throws<InvalidOperationException>(() =>
                    view.ContinueButton.onClick.Invoke());
                Assert.That(attempts, Is.EqualTo(1));
                Assert.That(completed, Is.EqualTo(0));
                Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(Label(view.ContinueButton), Is.EqualTo("继续"));
                Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);
                Assert.That(sequence.Outcome, Is.EqualTo(M00RollCallOutcome.AnsweredFirst));

                view.ContinueButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(deliveredOutcome, Is.EqualTo(M00RollCallOutcome.AnsweredFirst));
                Assert.That(view.ContinueButton.gameObject.activeSelf, Is.False);

                view.ContinueButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(completed, Is.EqualTo(1));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
        }

        [Test]
        public void SpeakerAndGuidanceFollowPlayerTextSizeAndRestoreStandard()
        {
            bool hadPref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            int savedPref = PlayerPrefs.GetInt(RpgTextSize.PreferenceKey, 0);
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgTextSize.SetLarge(false);
                int grew = 0;
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    if (view != null)
                    {
                        view.Dispose();
                        view = null;
                    }
                    if (root != null)
                    {
                        UnityEngine.Object.DestroyImmediate(root);
                        root = null;
                    }
                    M00RollCallSequence sequence = Begin();
                    view = new M00RollCallView(root.transform, sequence, null);

                    var speaker = (RpgCjkText)view.SpeakerText;
                    var guidance = (RpgCjkText)view.GuidanceText;
                    Assert.That(speaker.FollowsTextSize, Is.True, lang);
                    Assert.That(guidance.FollowsTextSize, Is.True, lang);

                    foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                    {
                        string at = lang + " " + aspect;
                        view.LayoutForViewportAspect(aspect);
                        Canvas.ForceUpdateCanvases();
                        int speakerStandard = DrawnSize(speaker);
                        int guidanceStandard = DrawnSize(guidance);

                        RpgTextSize.SetLarge(true);
                        Canvas.ForceUpdateCanvases();
                        int speakerLarge = DrawnSize(speaker);
                        int guidanceLarge = DrawnSize(guidance);
                        Assert.That(speakerLarge, Is.GreaterThanOrEqualTo(speakerStandard), "speaker " + at);
                        Assert.That(speakerLarge, Is.LessThanOrEqualTo(RpgTextSize.Scale(speakerStandard) + 1), "speaker " + at);
                        Assert.That(guidanceLarge, Is.GreaterThanOrEqualTo(guidanceStandard), "guidance " + at);
                        Assert.That(guidanceLarge, Is.LessThanOrEqualTo(RpgTextSize.Scale(guidanceStandard) + 1), "guidance " + at);
                        if (speakerLarge > speakerStandard || guidanceLarge > guidanceStandard)
                            grew++;
                        Assert.That(speaker.DrawnText.Replace("\n", string.Empty),
                            Is.EqualTo(speaker.text.Replace("\n", string.Empty)), "speaker " + at);
                        Assert.That(guidance.DrawnText.Replace("\n", string.Empty),
                            Is.EqualTo(guidance.text.Replace("\n", string.Empty)), "guidance " + at);

                        RpgTextSize.SetLarge(false);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(DrawnSize(speaker), Is.EqualTo(speakerStandard), "speaker back " + at);
                        Assert.That(DrawnSize(guidance), Is.EqualTo(guidanceStandard), "guidance back " + at);
                    }
                }
                Assert.That(grew, Is.GreaterThan(0), "Large text grows the roll-call reading lines where they have room.");
            }
            finally
            {
                if (hadPref) PlayerPrefs.SetInt(RpgTextSize.PreferenceKey, savedPref);
                else PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
        }

        private static int DrawnSize(Text label)
        {
            if (!label.resizeTextForBestFit)
                return ((RpgCjkText)label).DrawnFontSize;
            label.cachedTextGenerator.Populate(RpgCjkText.DrawnTextOf(label),
                label.GetGenerationSettings(label.rectTransform.rect.size));
            return Mathf.RoundToInt(label.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.0001f, label.pixelsPerUnit));
        }

        private M00RollCallSequence Begin()
        {
            root = new GameObject("M00 roll call view regression root");
            var sequence = new M00RollCallSequence();
            sequence.Begin();
            return sequence;
        }

        private int ActiveChoices()
        {
            int count = 0;
            for (int i = 0; i < 3; i++)
                if (view.GetChoiceButton(i).gameObject.activeSelf)
                    count++;
            return count;
        }

        private static string Label(Button button) =>
            button.GetComponentInChildren<Text>(true).text;
    }
}
