using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02MissingReturnViewTests
    {
        private GameObject root;
        private M02MissingReturnView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M02 review test root");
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
        public void DocumentIconRemainsUnsealedUntilFormalStampAndEnforcesPixelFidelity()
        {
            RpgPixelArtManifest manifest = RpgPixelArtManifest.LoadDefault();
            Assert.That(manifest, Is.Not.Null);

            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, _ => { });
            AssertDocumentIcon(view.DocumentIcon, manifest.M02IdentityDocumentUnsealed);

            // Requesting alone must never display a sealed/stamped document.
            view.RequestButton.onClick.Invoke();
            AssertDocumentIcon(view.DocumentIcon, manifest.M02IdentityDocumentUnsealed);

            view.StampButton.onClick.Invoke();
            AssertDocumentIcon(view.DocumentIcon, manifest.M02IdentityDocumentSealed);
        }

        private static void AssertDocumentIcon(Image icon, Sprite expected)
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
        public void StampRequiresActualPlayerClicksAndOutcomeIsDeliveredOnce()
        {
            int count = 0;
            M02MissingReturnOutcome delivered = null;
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, outcome =>
                {
                    count++;
                    delivered = outcome;
                });
            Assert.That(view.Review.Approved, Is.False);
            Assert.That(view.StampButton.gameObject.activeSelf, Is.False);
            view.StampButton.onClick.Invoke();
            Assert.That(view.Review.Approved, Is.False);
            view.RequestButton.onClick.Invoke();
            Assert.That(view.StampButton.gameObject.activeSelf, Is.True);
            Assert.That(view.Review.Approved, Is.False);
            view.StampButton.onClick.Invoke();
            Assert.That(view.Review.Approved, Is.True);
            view.LeaveButton.onClick.Invoke();
            view.LeaveButton.onClick.Invoke();
            Assert.That(count, Is.EqualTo(1));
            Assert.That(delivered.Approved, Is.True);
        }

        [Test]
        public void WithoutEvidencePlayerCanRequestButNeverGetStamped()
        {
            M02MissingReturnOutcome received = null;
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.LeaveWithoutDecision,
                M02BridgeEvidence.ThirdBellSignal, false, result => received = result);
            view.RequestButton.onClick.Invoke();
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            // Han Qiao keeps the petition but will not sign it yet.
            Assert.That(view.Narrative.text, Does.Contain("等条件成熟").And.Contain("没有提笔"));
            Assert.That(view.StampButton.gameObject.activeSelf, Is.False);
            view.LayoutForViewportAspect(9f / 16f);
            view.LayoutForViewportAspect(32f / 9f);
            view.LeaveButton.onClick.Invoke();
            Assert.That(received.Requested, Is.True);
            Assert.That(received.Approved, Is.False);
        }

        [Test]
        public void FailedHostCallbackKeepsStampedApprovalRetryableAndBlocksReentrancy()
        {
            int attempts = 0;
            M02MissingReturnOutcome delivered = null;
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, outcome =>
                {
                    attempts++;
                    if (attempts == 1)
                    {
                        view.LeaveButton.onClick.Invoke();
                        throw new InvalidOperationException("Simulated Makinom save failure");
                    }
                    delivered = outcome;
                });
            view.RequestButton.onClick.Invoke();
            view.StampButton.onClick.Invoke();
            Assert.That(view.Review.Approved, Is.True);

            Assert.Throws<InvalidOperationException>(() => view.LeaveButton.onClick.Invoke());
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(view.Review.Stage, Is.EqualTo(M02ReviewStage.AtOffice));
            Assert.That(view.Review.Approved, Is.True);
            Assert.That(view.LeaveButton.gameObject.activeSelf, Is.True);

            view.LeaveButton.onClick.Invoke();
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(view.Review.Stage, Is.EqualTo(M02ReviewStage.Completed));
            Assert.That(delivered, Is.Not.Null);
            Assert.That(delivered.Requested, Is.True);
            Assert.That(delivered.Approved, Is.True);
            Assert.That(view.LeaveButton.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void DisposalDropsUnfinishedReviewAndDetachesLocale()
        {
            int calls = 0;
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.KeepIdentityUnregistered,
                M02BridgeEvidence.WarReportDraft, true, _ => calls++);
            Assert.That(view.RequestButton.gameObject.activeSelf, Is.False);
            view.Dispose();
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void DestroyedViewSafelyHandlesLayoutLocaleChangesAndDispose()
        {
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, _ => { });

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
            Assert.DoesNotThrow(() =>
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            Assert.DoesNotThrow(() => view.Dispose());
        }

        [Test]
        public void OnLocationFinishedMissingReturnControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, _ => { }, onLocation: true);
            Assert.That(view.Pager, Is.Not.Null);

            view.Pager.FinishAll();
            AssertControlVisible(view.RequestButton);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.IsReading, Is.False);
            AssertControlVisible(view.RequestButton);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.IsReading, Is.False);
            AssertControlVisible(view.RequestButton);

            // Requesting advances the passage and resets paging, unlocking StampButton.
            view.RequestButton.onClick.Invoke();
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();
            AssertControlVisible(view.StampButton);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.IsReading, Is.False);
            AssertControlVisible(view.StampButton);
        }

        [Test]
        public void OnLocationFinishedChoicesViaContinuePersistAcrossPortraitSwitch()
        {
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 40f;
            try
            {
                view = new M02MissingReturnView(root.transform,
                    M01PensionChoice.RequestMissingReturnReview,
                    M02BridgeEvidence.WarReportDraft, false, _ => { }, onLocation: true);
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                view.Pager.RevealPage();
                AssertControlVisible(view.RequestButton);

                // Switching from landscape to narrow portrait reflows into more pages;
                // unlocked action controls must stay visible and interactive.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.RequestButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.RequestButton);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.RequestButton);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = previousTyping;
            }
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
