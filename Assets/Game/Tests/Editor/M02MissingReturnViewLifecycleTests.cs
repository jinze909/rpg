using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02MissingReturnViewLifecycleTests
    {
        private GameObject root;
        private M02MissingReturnView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M02 missing-return lifecycle root");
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
        public void IsDisposedTracksExplicitDisposeAndExternalCanvasDestruction()
        {
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, _ => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void DestroyedCanvasBlocksAskStampAndLeaveWithoutMutatingReviewOrThrowing()
        {
            int finishedCalls = 0;
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, _ => finishedCalls++);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.RequestButton.onClick.Invoke());
            Assert.DoesNotThrow(() => view.StampButton.onClick.Invoke());
            Assert.DoesNotThrow(() => view.LeaveButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Review.Requested, Is.False);
            Assert.That(view.Review.Approved, Is.False);
            Assert.That(view.Review.Stage, Is.EqualTo(M02ReviewStage.AtOffice));
            Assert.That(finishedCalls, Is.Zero);
        }

        [Test]
        public void FailedHostCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, _ =>
                {
                    view.Dispose();
                    throw new InvalidOperationException("Host tore down view and failed");
                });

            Assert.Throws<InvalidOperationException>(() => view.LeaveButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Review.Stage, Is.EqualTo(M02ReviewStage.AtOffice));
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, false, _ => { });

            view.LayoutForViewportAspect(16f / 9f);
            Vector3 expectedScale = view.RequestButton.transform.parent.localScale;

            view.LayoutForViewportAspect(0f);
            view.LayoutForViewportAspect(-1f);
            view.LayoutForViewportAspect(float.NaN);
            view.LayoutForViewportAspect(float.PositiveInfinity);
            view.LayoutForViewportAspect(float.NegativeInfinity);

            Assert.That(view.RequestButton.transform.parent.localScale, Is.EqualTo(expectedScale));
            Assert.That(view.IsDisposed, Is.False);
        }

        [Test]
        public void PortraitCardLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutChinese()
        {
            AssertPortraitCardLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void PortraitCardLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutEnglish()
        {
            AssertPortraitCardLayout(RpgUiLocalization.English);
        }

        private void AssertPortraitCardLayout(string language)
        {
            RpgUiLocalization.SetLanguage(language);
            string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
            M02MissingReturnOutcome deliveredOutcome = null;
            int deliveredCount = 0;

            view = new M02MissingReturnView(root.transform,
                M01PensionChoice.RequestMissingReturnReview,
                M02BridgeEvidence.WarReportDraft, true, outcome =>
                {
                    deliveredCount++;
                    deliveredOutcome = outcome;
                });

            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            var requestLabel = view.RequestButton.GetComponentInChildren<Text>();
            var stampLabel = view.StampButton.GetComponentInChildren<Text>();
            var leaveLabel = view.LeaveButton.GetComponentInChildren<Text>();

            // Stage 1: Requesting review in portrait layout.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(32));
            Assert.That(view.Narrative.fontSize, Is.EqualTo(26));
            Assert.That(((RectTransform)view.RequestButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(840f, 104f)));
            Assert.That(((RectTransform)view.LeaveButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(840f, 104f)));
            AssertNativePortraitRender(canvas,
                new[] { view.RequestButton, view.LeaveButton },
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.Narrative, 8, "Narrative"),
                    (requestLabel, 8, "Request"),
                    (leaveLabel, 8, "Leave")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-missing-return-portrait-request" + suffix, 320, 800);

            // Stage 2: Requested -> StampButton active in portrait layout.
            view.RequestButton.onClick.Invoke();
            Assert.That(view.Review.Requested, Is.True);
            Assert.That(view.StampButton.gameObject.activeSelf, Is.True);
            AssertNativePortraitRender(canvas,
                new[] { view.StampButton, view.LeaveButton },
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.Narrative, 8, "Narrative"),
                    (stampLabel, 8, "Stamp"),
                    (leaveLabel, 8, "Leave")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-missing-return-portrait-stamp" + suffix, 320, 800);

            // Restore 16:9 legacy layout and verify exact legacy metrics.
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.DocumentIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 64f)));
            Assert.That(view.DocumentIcon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(112f, 112f)));
            Assert.That(view.HeadingText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 210f)));
            Assert.That(view.HeadingText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(835f, 50f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(25));
            Assert.That(view.HeadingText.resizeTextForBestFit, Is.True);
            Assert.That(view.Narrative.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 52f)));
            Assert.That(view.Narrative.rectTransform.sizeDelta, Is.EqualTo(new Vector2(678f, 225f)));
            Assert.That(view.Narrative.alignment, Is.EqualTo(TextAnchor.MiddleLeft));
            Assert.That(view.Narrative.fontSize, Is.EqualTo(20));
            Assert.That(view.Narrative.resizeTextForBestFit, Is.True);
            Assert.That(((RectTransform)view.RequestButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -90f)));
            Assert.That(((RectTransform)view.RequestButton.transform).sizeDelta, Is.EqualTo(new Vector2(790f, 49f)));
            Assert.That(requestLabel.fontSize, Is.EqualTo(17));
            Assert.That(((RectTransform)view.StampButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -150f)));
            Assert.That(((RectTransform)view.StampButton.transform).sizeDelta, Is.EqualTo(new Vector2(790f, 49f)));
            Assert.That(stampLabel.fontSize, Is.EqualTo(17));
            Assert.That(((RectTransform)view.LeaveButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -211f)));
            Assert.That(((RectTransform)view.LeaveButton.transform).sizeDelta, Is.EqualTo(new Vector2(420f, 49f)));
            Assert.That(leaveLabel.fontSize, Is.EqualTo(17));
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-missing-return-legacy-layout" + suffix, 960, 540);

            // Return to portrait, stamp approval, and leave to deliver outcome.
            view.LayoutForViewportAspect(320f / 800f);
            view.StampButton.onClick.Invoke();
            Assert.That(view.Review.Approved, Is.True);
            view.LeaveButton.onClick.Invoke();
            Assert.That(deliveredCount, Is.EqualTo(1));
            Assert.That(deliveredOutcome, Is.Not.Null);
            Assert.That(deliveredOutcome.Approved, Is.True);
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M02 Missing Return 320x800 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 800, 24);
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(320f / scaler.referenceResolution.x,
                    800f / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 800f &&
                        high.y - low.y >= 23.5f, Is.True, button.name + " must fit the evidence viewport.");
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                    }
                }

                foreach (var (label, minRenderedPx, fieldName) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        fieldName + " rendered font size must reach portrait readability floor.");
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, fieldName);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), fieldName);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        fieldName + " must render unclipped at portrait size.");
                }
            }
            finally
            {
                RenderTexture.active = oldActive;
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                Canvas.ForceUpdateCanvases();
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probeObject);
            }
        }
    }
}
