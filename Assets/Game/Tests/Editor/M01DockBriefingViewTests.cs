using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M01DockBriefingViewTests
    {
        private GameObject root;
        private M01DockBriefingView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M01 dock view test root");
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
        public void ActualButtonsRequireOpeningReplyAndCakeBeforeRouteComparison()
        {
            int calls = 0;
            view = new M01DockBriefingView(root.transform, () => calls++);
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.AwaitingOpeningReply));
            Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.AwaitingOpeningReply));
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.OfferingCake));
            Assert.That(view.Dialogue.text, Does.Contain("osmanthus cake"));
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
            Assert.That(view.InspectedLead, Is.Null);
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Dialogue.text, Does.Contain("living registration"));
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.Dialogue.text, Does.Contain("Third Brigade flag"));
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Dialogue.text, Does.Contain("small ship"));
            view.AdvanceButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.Complete));
        }

        [Test]
        public void WarehouseStaysVisibleUntilThePagerCanShowAChoice()
        {
            int completed = 0;
            view = new M01DockBriefingView(root.transform, () => completed++, onLocation: true);
            var panel = System.Array.Find(root.GetComponentsInChildren<UnityEngine.UI.Image>(true),
                image => image.gameObject.name == "M01 dock choice panel");
            Assert.That(panel, Is.Not.Null);
            Assert.That(view.Pager.HasMorePages, Is.True, "The authored opening has a page before the replies.");
            Assert.That(panel.gameObject.activeSelf, Is.False, "No blank plate over the warehouse during reading.");

            view.Pager.NextButton.onClick.Invoke();
            view.Pager.FinishAll();
            Assert.That(panel.gameObject.activeSelf, Is.True, "Show the plate when the replies are available.");
            Assert.That(view.GetChoiceButton(0).IsInteractable(), Is.True);
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.OfferingCake));
            Assert.That(panel.gameObject.activeSelf, Is.False, "The continue-only cake beat needs no choice plate.");
            Assert.That(completed, Is.Zero);
        }

        [Test]
        public void RouteChartFocusStartsAtFirstLeadWithoutBookingPassage()
        {
            int completed = 0;
            view = new M01DockBriefingView(root.transform, () => completed++);
            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.GetChoiceButton(0)));
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.OfferingCake));
            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.AdvanceButton));

            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.GetChoiceButton(0)),
                "The first route should be available to keyboard/gamepad after accepting cake.");
            Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.True,
                "Skipping optional route inspection remains a deliberate choice.");
            Assert.That(view.InspectedLead, Is.Null);
            Assert.That(completed, Is.Zero);

            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.Complete));
            Assert.That(view.PreferredFocusTarget, Is.Null);
            Assert.That(completed, Is.EqualTo(1));
        }

        [Test]
        public void ChineseCopyAndScreenAspectChangesDoNotChoosePassage()
        {
            view = new M01DockBriefingView(root.transform, () => { });
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(view.Dialogue.text, Does.Contain("祁雀"));
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Dialogue.text, Does.Contain("桂花糕"));
            view.AdvanceButton.onClick.Invoke();
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Dialogue.text, Does.Contain("十几个人"));
            view.LayoutForViewportAspect(9f / 16f);
            view.LayoutForViewportAspect(32f / 9f);
            Assert.That(view.InspectedLead, Is.EqualTo(M01VoyageLead.QiQueMerchantRoute));
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
        }

        [Test]
        public void FailedHostCallbackKeepsBriefingCompletionRetryableAndBlocksReentrancy()
        {
            int attempts = 0;
            view = new M01DockBriefingView(root.transform, () =>
            {
                attempts++;
                if (attempts == 1)
                {
                    view.AdvanceButton.onClick.Invoke();
                    throw new InvalidOperationException("Simulated host handoff failure");
                }
            });
            view.GetChoiceButton(2).onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
            Assert.That(view.InspectedLead, Is.EqualTo(M01VoyageLead.LuJunOldGuard));

            Assert.Throws<InvalidOperationException>(() => view.AdvanceButton.onClick.Invoke());
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
            Assert.That(view.InspectedLead, Is.EqualTo(M01VoyageLead.LuJunOldGuard));
            Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.True);

            view.AdvanceButton.onClick.Invoke();
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.Complete));
            Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void DestroyedDockCanvasCannotRetainFocusOrCompletePassageAfterSceneUnload()
        {
            foreach (bool layoutFirst in new[] { true, false })
            {
                var scene = new GameObject("Destroyed M01 dock briefing");
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    int completed = 0;
                    view = new M01DockBriefingView(scene.transform, () => completed++);
                    Assert.That(view.Stage, Is.EqualTo(M01DockStage.AwaitingOpeningReply));

                    UnityEngine.Object.DestroyImmediate(scene);
                    scene = null;

                    // A host focus query can arrive before its resize callback.
                    Assert.That(view.PreferredFocusTarget, Is.Null);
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

                    Assert.That(view.PreferredFocusTarget, Is.Null);
                    Assert.That(view.Stage, Is.EqualTo(M01DockStage.AwaitingOpeningReply));
                    Assert.That(view.InspectedLead, Is.Null,
                        "Unloading dock briefing must not inspect or book a route.");
                    Assert.That(completed, Is.Zero);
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
        public void DisposingViewDoesNotFinishStoryOrRetainListener()
        {
            int calls = 0;
            view = new M01DockBriefingView(root.transform, () => calls++);
            view.GetChoiceButton(1).onClick.Invoke();
            view.Dispose();
            view.AdvanceButton.onClick.Invoke();
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void DestroyedViewSafelyHandlesLayoutFocusAndLocaleChanges()
        {
            int completed = 0;
            view = new M01DockBriefingView(root.transform, () => completed++);
            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.That(view.PreferredFocusTarget, Is.Null);
            Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
            Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(completed, Is.Zero);
        }

        [Test]
        public void OnLocationFinishedChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            view = new M01DockBriefingView(root.transform, () => { }, onLocation: true);
            var panel = Array.Find(root.GetComponentsInChildren<UnityEngine.UI.Image>(true),
                image => image.gameObject.name == "M01 dock choice panel");
            Assert.That(panel, Is.Not.Null);
            Assert.That(view.Pager, Is.Not.Null);

            view.Pager.FinishAll();
            Assert.That(view.Pager.IsReading, Is.False);
            Assert.That(panel.gameObject.activeSelf, Is.True);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            AssertFinishedOpeningChoicesVisible(panel);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            AssertFinishedOpeningChoicesVisible(panel);

            // Advancing to the next stage changes the passage key and resets paging.
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.OfferingCake));
            view.Pager.FinishAll();
            Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.True);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.IsReading, Is.False);
            AssertControlVisible(view.AdvanceButton);

            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
            view.Pager.FinishAll();

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            AssertFinishedOpeningChoicesVisible(panel);
            AssertControlVisible(view.AdvanceButton);

            // Inspecting a route changes the passage key so its terms start on page 1.
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.InspectedLead, Is.EqualTo(M01VoyageLead.HanQiaoOfficialDock));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            Assert.That(view.Pager.PageCount, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void OnLocationFinishedChoiceControlsStayVisibleAcrossAspectChangesWithTypewriterSpeed()
        {
            float previousRate = RpgDialoguePager.CharactersPerSecond;
            RpgTextSpeedLevel previousSpeed = RpgTextSpeed.Current;
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0.01f;
                RpgTextSpeed.Set(RpgTextSpeedLevel.Normal);
                view = new M01DockBriefingView(root.transform, () => { }, onLocation: true);
                var panel = Array.Find(root.GetComponentsInChildren<UnityEngine.UI.Image>(true),
                    image => image.gameObject.name == "M01 dock choice panel");
                Assert.That(panel, Is.Not.Null);
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                Canvas.ForceUpdateCanvases();
                view.Pager.FinishAll();
                AssertFinishedOpeningChoicesVisible(panel);

                // Switching to narrow portrait enlarges body text and reserves the
                // next-control footer (calling pager.Sync() inside the setter).
                // Finished choices must remain visible instead of restarting typing.
                view.LayoutForViewportAspect(320f / 800f);
                Canvas.ForceUpdateCanvases();
                AssertFinishedOpeningChoicesVisible(panel);

                view.LayoutForViewportAspect(16f / 9f);
                Canvas.ForceUpdateCanvases();
                AssertFinishedOpeningChoicesVisible(panel);

                // Move to ReviewingRoutes and inspect a multi-line route terms passage.
                view.GetChoiceButton(0).onClick.Invoke();
                view.Pager.FinishAll();
                view.AdvanceButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.GetChoiceButton(0).onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
                Assert.That(view.InspectedLead, Is.EqualTo(M01VoyageLead.HanQiaoOfficialDock));
                view.Pager.FinishAll();
                Canvas.ForceUpdateCanvases();
                AssertFinishedOpeningChoicesVisible(panel);
                AssertControlVisible(view.AdvanceButton);

                view.LayoutForViewportAspect(320f / 800f);
                Canvas.ForceUpdateCanvases();
                AssertFinishedOpeningChoicesVisible(panel);
                AssertControlVisible(view.AdvanceButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(16f / 9f);
                Canvas.ForceUpdateCanvases();
                AssertFinishedOpeningChoicesVisible(panel);
                AssertControlVisible(view.AdvanceButton);

                // Inspecting a different route starts a fresh passage on page 0.
                view.GetChoiceButton(1).onClick.Invoke();
                Assert.That(view.InspectedLead, Is.EqualTo(M01VoyageLead.LuJunOldGuard));
                Assert.That(view.Pager.PageIndex, Is.Zero);
                Assert.That(view.Pager.IsReading, Is.True);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = previousRate;
                RpgTextSpeed.Set(previousSpeed);
            }
        }

        private void AssertFinishedOpeningChoicesVisible(UnityEngine.UI.Image panel)
        {
            Assert.That(view.Pager.IsReading, Is.False);
            Assert.That(panel.gameObject.activeSelf, Is.True);
            for (int i = 0; i < 3; i++)
                AssertControlVisible(view.GetChoiceButton(i));
        }

        private static void AssertControlVisible(UnityEngine.UI.Button button)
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
