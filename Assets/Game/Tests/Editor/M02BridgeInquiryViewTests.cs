using System.Collections;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02BridgeInquiryViewTests
    {
        private GameObject root;
        private M02BridgeInquiryView view;
        private string priorLanguage;

        [SetUp]
        public void SetUp()
        {
            priorLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M02 bridge investigation test");
        }

        [TearDown]
        public void TearDown()
        {
            view?.Dispose();
            if (root != null)
                Object.DestroyImmediate(root);
            RpgUiLocalization.SetLanguage(priorLanguage);
        }

        [Test]
        public void ActualButtonsRevealDistinctCluesAndFinishOnlyOnce()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            int completed = 0;
            M02BridgeEvidence received = M02BridgeEvidence.None;
            view = new M02BridgeInquiryView(root.transform, inquiry, clues =>
            {
                completed++;
                received = clues;
            });

            view.GetEvidenceButton(0).onClick.Invoke();
            view.GetEvidenceButton(2).onClick.Invoke();
            Assert.That(view.Narrative.text, Does.Contain("third bell"));
            view.ContinueButton.onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            Assert.That(view.GetEvidenceButton(1).gameObject.activeSelf, Is.False);
            Assert.That(view.GetEvidenceButton(0).GetComponentInChildren<UnityEngine.UI.Text>().text,
                Does.Not.Contain("(seen)"));
            view.GetEvidenceButton(0).onClick.Invoke();
            Assert.That(view.Narrative.text, Does.Contain("Han Qiao"));
            Assert.That(view.GetEvidenceButton(0).GetComponentInChildren<UnityEngine.UI.Text>().text,
                Does.Contain("(seen)"));
            view.ContinueButton.onClick.Invoke();
            view.ContinueButton.onClick.Invoke();

            Assert.That(completed, Is.EqualTo(1));
            Assert.That(received, Is.EqualTo(M02BridgeEvidence.CleanCableCut |
                M02BridgeEvidence.ThirdBellSignal | M02BridgeEvidence.WarReportDraft));
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.Finished));
        }

        [Test]
        public void EvidenceLabelsRemainReadableDuringControllerFocusAndPress()
        {
            foreach (bool onLocation in new[] { false, true })
            {
                var inquiry = new M02BridgeInquiry();
                inquiry.Begin();
                view = new M02BridgeInquiryView(root.transform, inquiry, _ => { }, onLocation: onLocation);
                var buttons = new[] { view.GetEvidenceButton(0), view.GetEvidenceButton(1),
                    view.GetEvidenceButton(2), view.ContinueButton };
                foreach (var button in buttons)
                {
                    var palette = button.colors;
                    var label = button.GetComponentInChildren<UnityEngine.UI.Text>().color;
                    float ink = RelativeLuminance(label);
                    string description = button.name + " onLocation=" + onLocation;
                    foreach (var fill in new[] { palette.normalColor, palette.highlightedColor,
                        palette.selectedColor, palette.pressedColor })
                    {
                        Assert.That((ink + 0.05f) / (RelativeLuminance(fill) + 0.05f),
                            Is.GreaterThanOrEqualTo(4.5f), description + " should keep the label readable.");
                    }
                    Assert.That(RelativeLuminance(palette.selectedColor) -
                        RelativeLuminance(palette.normalColor), Is.GreaterThan(0.045f),
                        description + " still needs a visible controller-focus cue.");
                }
                view.Dispose();
                view = null;
            }
        }

        private static float RelativeLuminance(Color color)
        {
            Color linear = color.linear;
            return linear.r * 0.2126f + linear.g * 0.7152f + linear.b * 0.0722f;
        }

        [Test]
        public void GamepadFocusPrefersUnreadCluesThenContinueWithoutRevealingAnyForFree()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            view = new M02BridgeInquiryView(root.transform, inquiry, _ => { });

            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.GetEvidenceButton(0)));
            Assert.That(inquiry.Found, Is.EqualTo(M02BridgeEvidence.None));
            view.GetEvidenceButton(0).onClick.Invoke();
            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.GetEvidenceButton(1)));
            view.GetEvidenceButton(1).onClick.Invoke();
            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.GetEvidenceButton(2)));
            view.GetEvidenceButton(2).onClick.Invoke();
            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.ContinueButton));
            view.ContinueButton.onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            Assert.That(view.GetEvidenceButton(1).gameObject.activeSelf, Is.False);
            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.GetEvidenceButton(0)));
            view.GetEvidenceButton(0).onClick.Invoke();
            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.ContinueButton));
            view.ContinueButton.onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.Finished));
            Assert.That(view.PreferredFocusTarget, Is.Null);
            Assert.That(inquiry.Found, Is.EqualTo(
                M02BridgeEvidence.CleanCableCut |
                M02BridgeEvidence.FerrymanLog |
                M02BridgeEvidence.ThirdBellSignal |
                M02BridgeEvidence.WarReportDraft));
        }

        [Test]
        public void SkippingWarehouseKeepsArchiveFocusOnUnseenDraft()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            view = new M02BridgeInquiryView(root.transform, inquiry, _ => { });
            view.ContinueButton.onClick.Invoke();
            Assert.That(view.PreferredFocusTarget, Is.SameAs(view.GetEvidenceButton(0)));
            Assert.That(inquiry.Found, Is.EqualTo(M02BridgeEvidence.None));
            view.ContinueButton.onClick.Invoke();
            Assert.That(view.PreferredFocusTarget, Is.Null);
            Assert.That(inquiry.Found, Is.EqualTo(M02BridgeEvidence.None));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator GamepadEnteringArchiveFocusesUnreadDraftBeforeFinish()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;

            var input = new InputTestFixture();
            input.Setup();
            var owner = new GameObject("M02 live archive focus");
            M02BridgeInquiryView runtimeView = null;
            try
            {
                Gamepad pad = InputSystem.AddDevice<Gamepad>();
                EventSystem events = RpgInputAdapter.EnsureEventSystem(owner.transform);
                RpgInputAdapter.SetUiContext();
                var inquiry = new M02BridgeInquiry();
                inquiry.Begin();
                int completions = 0;
                runtimeView = new M02BridgeInquiryView(owner.transform, inquiry,
                    _ => completions++);

                // A new EventSystem activates its Input System UI module on
                // the next frames. Sending Submit earlier never reaches UGUI.
                yield return null;
                yield return null;
                Assert.That(events.currentInputModule,
                    Is.TypeOf<InputSystemUIInputModule>());
                events.SetSelectedGameObject(runtimeView.ContinueButton.gameObject);
                input.Press(pad.buttonSouth);
                yield return null;
                yield return null;
                input.Release(pad.buttonSouth);
                yield return null;

                Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
                Assert.That(inquiry.Found, Is.EqualTo(M02BridgeEvidence.None));
                Assert.That(events.currentSelectedGameObject,
                    Is.SameAs(runtimeView.GetEvidenceButton(0).gameObject),
                    "Entering the archive must not leave Submit on Finish.");
                Assert.That(completions, Is.Zero);

                input.Press(pad.buttonSouth);
                yield return null;
                yield return null;
                input.Release(pad.buttonSouth);
                yield return null;
                Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
                Assert.That(inquiry.Found, Is.EqualTo(M02BridgeEvidence.WarReportDraft));
                Assert.That(completions, Is.Zero);
            }
            finally
            {
                runtimeView?.Dispose();
                Object.Destroy(owner);
                input.TearDown();
            }
            yield return LiveHarborClueConfirmsItsRecordedFactOnce();
            yield return new ExitPlayMode();
        }

        private static IEnumerator LiveHarborClueConfirmsItsRecordedFactOnce()
        {
            yield return SceneManager.LoadSceneAsync(RpgTitleEntrance.BootstrapSceneName);
            float deadline = Time.realtimeSinceStartup + 45f;
            while ((!Maki.Initialized || Maki.Game?.Variables == null ||
                RpgItemPickupToastDirector.Instance == null) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Game?.Variables, Is.Not.Null);
            var toast = RpgItemPickupToastDirector.Instance;
            Assert.That(toast, Is.Not.Null);
            string language = RpgUiLocalization.Language;
            var liveRoot = new GameObject("Live M02 clue proof");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var live = new M02HarborVisit(liveRoot.transform,
                    M01PensionChoice.LeaveWithoutDecision, () => { }, onLocation: true);
                live.Tick(16f / 9f);
                Assert.That(M02BridgeEvidenceFacts.TryRead(out var before), Is.True);
                Assert.That(before, Is.EqualTo(M02BridgeEvidence.None));
                Assert.That(toast.IsToastVisible, Is.False);
                GameObject.Find("M02 harbor leave").GetComponent<Button>().onClick.Invoke();
                live.Tick(16f / 9f);
                var clue = GameObject.Find("M02 evidence 0").GetComponent<Button>();
                Assert.That(clue.gameObject.activeInHierarchy, Is.True);
                clue.onClick.Invoke();
                Assert.That(M02BridgeEvidenceFacts.TryRead(out var after), Is.True);
                Assert.That(after, Is.EqualTo(M02BridgeEvidence.CleanCableCut));
                Assert.That(toast.IsToastVisible, Is.True);
                Assert.That(toast.ItemNameLabelText, Is.EqualTo("断缆切口"));
                Assert.That(toast.ToastRect.anchorMin, Is.EqualTo(new Vector2(0f, 1f)),
                    "The notice belongs above the scene, not above the bottom evidence controls.");
                toast.StepToast(0.2f, Screen.width);
                Canvas.ForceUpdateCanvases();
                Assert.That(toast.CurrentAlpha, Is.GreaterThan(0.95f));
                Rect noticeBounds = ScreenBounds(toast.ToastRect);
                foreach (string panelName in new[] { "M02 bridge inquiry dialogue box", "M02 bridge inquiry choice panel" })
                {
                    RectTransform panel = null;
                    foreach (RectTransform candidatePanel in liveRoot.GetComponentsInChildren<RectTransform>(true))
                    {
                        if (candidatePanel.name == panelName)
                        {
                            panel = candidatePanel;
                            break;
                        }
                    }
                    Assert.That(panel, Is.Not.Null, panelName);
                    Assert.That(noticeBounds.Overlaps(ScreenBounds(panel)), Is.False,
                        "The live notice must not cover " + panelName);
                }
                RpgFrameCapture.CaptureStoryCanvas(toast.ToastCanvas, "m02-real-recorded-clue-toast");
                toast.DismissToast();
                clue.onClick.Invoke();
                Assert.That(toast.IsToastVisible, Is.False, "Reading the same clue again must stay quiet.");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.Destroy(liveRoot);
            }
        }

        private static Rect ScreenBounds(RectTransform element)
        {
            var corners = new Vector3[4];
            element.GetWorldCorners(corners);
            Vector2 lower = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 upper = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(lower.x, lower.y, upper.x, upper.y);
        }

        [Test]
        public void PlayerMaySkipEveryClueAndSwitchLocaleWithoutChangingFacts()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            M02BridgeEvidence received = (M02BridgeEvidence)(-1);
            view = new M02BridgeInquiryView(root.transform, inquiry, clues => received = clues);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(view.Narrative.text, Does.Contain("守桥老人"));
            view.LayoutForViewportAspect(9f / 16f);
            view.LayoutForViewportAspect(32f / 9f);
            view.ContinueButton.onClick.Invoke();
            view.ContinueButton.onClick.Invoke();
            Assert.That(received, Is.EqualTo(M02BridgeEvidence.None));
        }

        [Test]
        public void NewCluesNotifyHostImmediatelyAndRevisitingDoesNotDuplicateThem()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            M02BridgeEvidence saved = M02BridgeEvidence.None;
            int observations = 0;
            int completed = 0;
            view = new M02BridgeInquiryView(root.transform, inquiry,
                clues =>
                {
                    completed++;
                    Assert.That(clues, Is.EqualTo(saved));
                },
                clue =>
                {
                    observations++;
                    saved = M02BridgeEvidenceFacts.MergeObserved(saved, clue);
                });

            view.GetEvidenceButton(0).onClick.Invoke();
            view.GetEvidenceButton(0).onClick.Invoke();
            Assert.That(observations, Is.EqualTo(1));
            Assert.That(saved, Is.EqualTo(M02BridgeEvidence.CleanCableCut));
            view.ContinueButton.onClick.Invoke();
            view.GetEvidenceButton(0).onClick.Invoke();
            Assert.That(saved, Is.EqualTo(M02BridgeEvidence.CleanCableCut |
                M02BridgeEvidence.WarReportDraft));
            Assert.That(observations, Is.EqualTo(2));
            view.ContinueButton.onClick.Invoke();
            Assert.That(completed, Is.EqualTo(1));
        }

        [Test]
        public void FailedHostCallbackKeepsArchiveCompletionRetryableAndBlocksReentrancy()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            int attempts = 0;
            M02BridgeEvidence delivered = M02BridgeEvidence.None;
            view = new M02BridgeInquiryView(root.transform, inquiry, clues =>
            {
                attempts++;
                if (attempts == 1)
                {
                    view.ContinueButton.onClick.Invoke();
                    throw new System.InvalidOperationException("Simulated Makinom save failure");
                }
                delivered = clues;
            });

            view.GetEvidenceButton(0).onClick.Invoke();
            view.ContinueButton.onClick.Invoke();
            view.GetEvidenceButton(0).onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            Assert.That(inquiry.LastExamined, Is.EqualTo(M02BridgeEvidence.WarReportDraft));

            Assert.Throws<System.InvalidOperationException>(() => view.ContinueButton.onClick.Invoke());
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            Assert.That(inquiry.LastExamined, Is.EqualTo(M02BridgeEvidence.WarReportDraft));
            Assert.That(view.ContinueButton.gameObject.activeSelf, Is.True);

            view.ContinueButton.onClick.Invoke();
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.Finished));
            Assert.That(delivered, Is.EqualTo(
                M02BridgeEvidence.CleanCableCut | M02BridgeEvidence.WarReportDraft));
            Assert.That(view.ContinueButton.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void DestroyingTheViewDoesNotEraseAnAlreadyObservedClue()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            M02BridgeEvidence saved = M02BridgeEvidence.None;
            int completed = 0;
            view = new M02BridgeInquiryView(root.transform, inquiry,
                _ => completed++, clue => saved = M02BridgeEvidenceFacts.MergeObserved(saved, clue));
            view.GetEvidenceButton(1).onClick.Invoke();
            view.Dispose();
            view.GetEvidenceButton(2).onClick.Invoke();
            Assert.That(saved, Is.EqualTo(M02BridgeEvidence.FerrymanLog));
            Assert.That(completed, Is.Zero);
        }

        [Test]
        public void SceneTeardownUnsubscribesLocaleAndDisposesSafely()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            view = new M02BridgeInquiryView(root.transform, inquiry, _ => { });
            view.Dispose();
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(inquiry.Found, Is.EqualTo(M02BridgeEvidence.None));
        }

        [Test]
        public void DestroyedViewSafelyHandlesLayoutFocusAndLocaleChanges()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            view = new M02BridgeInquiryView(root.transform, inquiry, _ => { });

            Object.DestroyImmediate(root);
            root = null;

            Assert.That(view.PreferredFocusTarget, Is.Null);
            Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
            Assert.DoesNotThrow(() =>
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            Assert.DoesNotThrow(() => view.Dispose());
        }

        [Test]
        public void OnLocationFinishedChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var inquiry = new M02BridgeInquiry();
            inquiry.Begin();
            view = new M02BridgeInquiryView(root.transform, inquiry, _ => { }, onLocation: true);
            var panel = System.Array.Find(root.GetComponentsInChildren<Image>(true),
                image => image.gameObject.name == "M02 bridge inquiry choice panel");
            Assert.That(panel, Is.Not.Null);
            Assert.That(view.Pager, Is.Not.Null);

            view.Pager.FinishAll();
            AssertWarehouseControlsVisible(panel);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            AssertWarehouseControlsVisible(panel);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            AssertWarehouseControlsVisible(panel);

            // Examining a clue changes LastExamined and resets paging to page 1.
            view.GetEvidenceButton(0).onClick.Invoke();
            Assert.That(inquiry.LastExamined, Is.EqualTo(M02BridgeEvidence.CleanCableCut));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            AssertWarehouseControlsVisible(panel);

            // Entering HarborArchive changes Location and resets paging to page 1.
            view.ContinueButton.onClick.Invoke();
            Assert.That(inquiry.Location, Is.EqualTo(M02EvidenceLocation.HarborArchive));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.IsReading, Is.False);
            Assert.That(panel.gameObject.activeSelf, Is.True);
            AssertControlVisible(view.GetEvidenceButton(0));
            AssertControlVisible(view.ContinueButton);
        }

        private void AssertWarehouseControlsVisible(Image panel)
        {
            Assert.That(view.Pager.IsReading, Is.False);
            Assert.That(panel.gameObject.activeSelf, Is.True);
            for (int i = 0; i < 3; i++)
                AssertControlVisible(view.GetEvidenceButton(i));
            AssertControlVisible(view.ContinueButton);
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
