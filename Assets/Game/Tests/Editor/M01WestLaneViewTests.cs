using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M01WestLaneViewTests
    {
        private GameObject root;
        private M01WestLaneView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M01 West Lane view tests");
        }

        [TearDown]
        public void TearDown()
        {
            view?.Dispose();
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        [Test]
        public void StageIconTracksDoorIronBoxDecisionAndHidesAfterHandoff()
        {
            RpgPixelArtManifest manifest = RpgPixelArtManifest.LoadDefault();
            Assert.That(manifest, Is.Not.Null);

            view = NewView(M00RollCallOutcome.Silent, false, _ => { });
            AssertStageIcon(view.StageIcon, manifest.FogSignalLanternOn);

            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.AtIronBox));
            AssertStageIcon(view.StageIcon, manifest.M07CargoCoverCrateClosed);

            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));
            AssertStageIcon(view.StageIcon, manifest.M07CargoCoverCrateOpen);

            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
            AssertStageIcon(view.StageIcon, manifest.M07InspectionPendingPass);

            view.ProgressButton.onClick.Invoke();
            Assert.That(view.StageIcon.sprite, Is.Null);
            Assert.That(view.StageIcon.enabled, Is.False);
            Assert.That(view.StageIcon.gameObject.activeSelf, Is.False);
        }

        private static void AssertStageIcon(Image icon, Sprite expected)
        {
            Assert.That(icon, Is.Not.Null);
            Assert.That(expected, Is.Not.Null);
            Assert.That(icon.sprite, Is.EqualTo(expected));
            Assert.That(icon.preserveAspect, Is.True);
            Assert.That(icon.raycastTarget, Is.False);
            Assert.That(icon.enabled, Is.True);
            Assert.That(icon.gameObject.activeSelf, Is.True);
            Assert.That(icon.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(icon.sprite.pixelsPerUnit, Is.EqualTo(RpgWorldMapScale.PixelsPerUnit));
        }

        [Test]
        public void DoorAndIronBoxMustBeOpenedBeforePensionChoices()
        {
            view = NewView(M00RollCallOutcome.Silent, false, _ => { });
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.AtDoor));
            Assert.That(view.GetChoiceButton(0).gameObject.activeSelf, Is.False);
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Decision.HasValue, Is.False);

            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.AtIronBox));
            Assert.That(view.DialogueText.text, Does.Contain("really here"));
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.Decision.HasValue, Is.False);

            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));
            Assert.That(view.DialogueText.text, Does.Contain("twelve years"));
            Assert.That(view.GetChoiceButton(0).gameObject.activeSelf, Is.True);
            Assert.That(view.ProgressButton.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void PublicRollCallAnswerOutweighsPromptAndMakesConcealmentRiskVisible()
        {
            int delivered = 0;
            M01PensionChoice selected = M01PensionChoice.LeaveWithoutDecision;
            view = NewView(M00RollCallOutcome.AnsweredThird, true, x =>
            {
                delivered++;
                selected = x;
            });
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.DialogueText.text, Does.Contain("answered the roll call"));
            Assert.That(view.DialogueText.text, Does.Not.Contain("prompted my lines"));
            view.ProgressButton.onClick.Invoke();
            view.GetChoiceButton(1).onClick.Invoke();

            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
            Assert.That(view.Decision.Value, Is.EqualTo(M01PensionChoice.KeepIdentityUnregistered));
            Assert.That(view.DialogueText.text, Does.Contain("heads turned in the square"));
            Assert.That(M01HomecomingResponse.PensionPathFor(view.Decision.Value),
                Is.EqualTo("隐瞒"));
            Assert.That(delivered, Is.Zero);
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            Assert.That(delivered, Is.EqualTo(1));
            Assert.That(selected, Is.EqualTo(M01PensionChoice.KeepIdentityUnregistered));
        }

        [Test]
        public void MissingReturnReviewRemainsUnapprovedAndPreservesPromptRecognition()
        {
            M01PensionChoice? selected = null;
            view = NewView(M00RollCallOutcome.Silent, true, x => selected = x);
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.DialogueText.text, Does.Contain("prompted my lines"));
            view.ProgressButton.onClick.Invoke();
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.DialogueText.text, Does.Contain("something to bargain with"));
            Assert.That(M01HomecomingResponse.PensionPathFor(view.Decision.Value),
                Is.EqualTo("未处理"));
            view.ProgressButton.onClick.Invoke();
            Assert.That(selected, Is.EqualTo(M01PensionChoice.RequestMissingReturnReview));
        }

        [Test]
        public void LeavingWithoutDecisionIsUnresolved()
        {
            view = NewView(M00RollCallOutcome.LeftCrowd, false, _ => { });
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            view.GetChoiceButton(3).onClick.Invoke();
            Assert.That(view.Decision.Value, Is.EqualTo(M01PensionChoice.LeaveWithoutDecision));
            Assert.That(M01HomecomingResponse.PensionPathFor(view.Decision.Value),
                Is.EqualTo("未处理"));
        }

        [Test]
        public void LocaleAndViewportChangesNeverOverwriteAChosenPath()
        {
            view = NewView(M00RollCallOutcome.AnsweredFirst, true, _ => { });
            view.ProgressButton.onClick.Invoke();
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(view.DialogueText.text, Does.Contain("广场上应声"));
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.GetChoiceButton(2).GetComponentInChildren<UnityEngine.UI.Text>(true).text,
                Does.Contain("失踪归还"));
            view.GetChoiceButton(0).onClick.Invoke();
            view.LayoutForViewportAspect(9f / 16f);
            view.LayoutForViewportAspect(5f);
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            Assert.That(view.Decision.Value, Is.EqualTo(M01PensionChoice.RegisterLivingIdentity));
            Assert.That(view.DialogueText.text, Does.Contain("real name"));
        }

        [Test]
        public void FailedPensionHandoffKeepsChosenPathRetryableWithoutDoubleSubmit()
        {
            int calls = 0;
            int saved = 0;
            view = NewView(M00RollCallOutcome.AnsweredThird, true, choice =>
            {
                calls++;
                Assert.That(choice, Is.EqualTo(M01PensionChoice.KeepIdentityUnregistered));
                Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
                Assert.That(view.ProgressButton.gameObject.activeSelf, Is.False);
                // Reentrant direct UGUI invocations must not submit again.
                view.ProgressButton.onClick.Invoke();
                if (calls == 1)
                    throw new InvalidOperationException("Simulated interrupted pension save");
                saved++;
            });
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.DialogueText.text, Does.Contain("heads turned in the square"));

            Assert.Throws<InvalidOperationException>(() =>
                view.ProgressButton.onClick.Invoke());
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(saved, Is.Zero);
            Assert.That(view.Decision, Is.EqualTo(M01PensionChoice.KeepIdentityUnregistered));
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
            Assert.That(view.ProgressButton.gameObject.activeSelf, Is.True);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(view.DialogueText.text, Does.Contain("那么多人回过头"));
            view.ProgressButton.onClick.Invoke();
            Assert.That(calls, Is.EqualTo(2));
            Assert.That(saved, Is.EqualTo(1));
            Assert.That(view.ProgressButton.gameObject.activeSelf, Is.False);
            view.ProgressButton.onClick.Invoke();
            Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public void DestroyedWestLaneCanvasCannotAdvancePensionOrReceiveLayoutAndLocaleCallbacks()
        {
            // Scene teardown and localization may race the external
            // viewport callback in either order.
            foreach (bool layoutFirst in new[] { true, false })
            {
                var scene = new GameObject("Destroyed M01 West Lane");
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    int saved = 0;
                    view = new M01WestLaneView(scene.transform,
                        M00RollCallOutcome.AnsweredThird, true, _ => saved++);
                    Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.AtDoor));

                    UnityEngine.Object.DestroyImmediate(scene);
                    scene = null;
                    if (layoutFirst)
                        Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(
                        RpgUiLocalization.Chinese));
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(32f / 9f));
                    Assert.DoesNotThrow(() => view.Refresh());
                    Assert.DoesNotThrow(() => view.Dispose());
                    Assert.DoesNotThrow(() => view.Dispose());
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(
                        RpgUiLocalization.English));
                    Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.AtDoor));
                    Assert.That(view.Decision, Is.Null,
                        "Unloading West Lane must not choose a pension path.");
                    Assert.That(saved, Is.Zero);
                }
                finally
                {
                    view?.Dispose();
                    if (scene != null)
                        UnityEngine.Object.DestroyImmediate(scene);
                }
            }
        }

        [Test]
        public void SceneUnloadDetachesLocaleListenerAndRejectsInvalidIdentity()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                NewView((M00RollCallOutcome)88, false, _ => { }));
            Assert.Throws<ArgumentNullException>(() =>
                NewView(M00RollCallOutcome.Silent, false, null));
            view = NewView(M00RollCallOutcome.Silent, false, _ => { });
            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.DoesNotThrow(() =>
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            Assert.DoesNotThrow(() => view.Dispose());
        }

        private M01WestLaneView NewView(
            M00RollCallOutcome identity, bool prompted, Action<M01PensionChoice> done)
        {
            return new M01WestLaneView(root.transform, identity, prompted, done);
        }

        [Test]
        public void OnLocationPortraitNextCaptionStaysReadableWithoutOverlappingBody()
        {
            view = new M01WestLaneView(root.transform, M00RollCallOutcome.AnsweredThird,
                true, _ => { }, onLocation: true);
            Assert.That(view.Pager, Is.Not.Null);
            var nextRect = (RectTransform)view.Pager.NextButton.transform;
            var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
            Assert.That(nextLabel, Is.Not.Null);

            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            Assert.That(nextLabel.fontSize, Is.EqualTo(24));
            Assert.That(nextLabel.resizeTextForBestFit, Is.False);
            Assert.That(nextRect.sizeDelta.x, Is.GreaterThanOrEqualTo(124f));
            Assert.That(nextRect.sizeDelta.y, Is.GreaterThanOrEqualTo(36f));

            var printed = view.Pager.PageText.rectTransform;
            Assert.That(nextRect.anchoredPosition.y + nextRect.rect.height * (1f - nextRect.pivot.y),
                Is.LessThan(printed.anchoredPosition.y - printed.rect.height * printed.pivot.y));

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
            Assert.That(nextLabel.fontSize, Is.EqualTo(14));
            Assert.That(nextLabel.resizeTextForBestFit, Is.True);
            Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
        }

        [Test]
        public void OnLocationFinishedChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            view = new M01WestLaneView(root.transform, M00RollCallOutcome.AnsweredThird,
                true, _ => { }, onLocation: true);
            var panel = Array.Find(root.GetComponentsInChildren<Image>(true),
                image => image.gameObject.name == "M01 West Lane choice panel");
            Assert.That(panel, Is.Not.Null);
            Assert.That(view.Pager, Is.Not.Null);

            view.Pager.FinishAll();
            AssertControlVisible(view.ProgressButton);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.IsReading, Is.False);
            AssertControlVisible(view.ProgressButton);

            // Advancing to AtIronBox changes the passage key and resets paging to page 1.
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.AtIronBox));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();

            // Advance to ChoosingPension and verify all 4 pension choices + choice panel persist.
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();
            AssertFinishedPensionChoicesVisible(panel);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            AssertFinishedPensionChoicesVisible(panel);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            AssertFinishedPensionChoicesVisible(panel);

            // Picking a pension option advances to Concluded and resets paging to page 1.
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.IsReading, Is.False);
            AssertControlVisible(view.ProgressButton);
        }

        [Test]
        public void OnLocationFinishedChoicesViaContinuePersistAcrossPortraitSwitch()
        {
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 40f;
            try
            {
                view = new M01WestLaneView(root.transform, M00RollCallOutcome.AnsweredThird,
                    true, _ => { }, onLocation: true);
                var panel = Array.Find(root.GetComponentsInChildren<Image>(true),
                    image => image.gameObject.name == "M01 West Lane choice panel");
                Assert.That(panel, Is.Not.Null);
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                view.ProgressButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.ProgressButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));

                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                // Complete the 0.2s choice fade-in immediately in EditMode before asserting alpha == 1.
                view.Pager.RevealPage();
                AssertFinishedPensionChoicesVisible(panel);

                // Switching from landscape to portrait re-paginates the last page into more
                // pages before Refresh runs; finished choices must still stay visible.
                view.LayoutForViewportAspect(320f / 800f);
                AssertFinishedPensionChoicesVisible(panel);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertFinishedPensionChoicesVisible(panel);

                view.LayoutForViewportAspect(16f / 9f);
                AssertFinishedPensionChoicesVisible(panel);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = previousTyping;
            }
        }

        private void AssertFinishedPensionChoicesVisible(Image panel)
        {
            Assert.That(view.Pager.IsReading, Is.False);
            Assert.That(panel.gameObject.activeSelf, Is.True);
            for (int i = 0; i < 4; i++)
                AssertControlVisible(view.GetChoiceButton(i));
        }

        private static void AssertControlVisible(Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
