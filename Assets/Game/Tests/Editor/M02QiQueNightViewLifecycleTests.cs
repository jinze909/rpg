using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02QiQueNightViewLifecycleTests
    {
        private GameObject root;
        private M02QiQueNightView view;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M02 Qi Que night lifecycle root");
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
            view = new M02QiQueNightView(root.transform, true, () => { });
            Assert.That(view.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Assert.That(view.IsDisposed, Is.True);

            Assert.DoesNotThrow(() => view.Dispose());
            Assert.That(view.IsDisposed, Is.True);
        }

        [Test]
        public void DestroyedCanvasBlocksAdvanceAndLeaveWithoutMutatingNightOrThrowing()
        {
            int finishedCalls = 0;
            view = new M02QiQueNightView(root.transform, true, () => finishedCalls++);
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Night.Stage, Is.EqualTo(M02QiQueNightStage.ReviewingChart));

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.DoesNotThrow(() => view.ProgressButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Night.Stage, Is.EqualTo(M02QiQueNightStage.ReviewingChart));
            Assert.That(finishedCalls, Is.Zero);
        }

        [Test]
        public void FailedHostCallbackThatDisposesViewDoesNotReopenOrThrowSecondaryError()
        {
            view = new M02QiQueNightView(root.transform, false, () =>
            {
                view.Dispose();
                throw new InvalidOperationException("Host tore down view and failed");
            });
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Night.Stage, Is.EqualTo(M02QiQueNightStage.ReviewingChart));

            Assert.Throws<InvalidOperationException>(() => view.ProgressButton.onClick.Invoke());
            Assert.That(view.IsDisposed, Is.True);
            Assert.That(view.Night.Stage, Is.EqualTo(M02QiQueNightStage.ReviewingChart));
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonPositiveAndNonFiniteAspects()
        {
            view = new M02QiQueNightView(root.transform, true, () => { });

            view.LayoutForViewportAspect(16f / 9f);
            Vector3 expectedScale = view.ProgressButton.transform.parent.localScale;

            view.LayoutForViewportAspect(0f);
            view.LayoutForViewportAspect(-1f);
            view.LayoutForViewportAspect(float.NaN);
            view.LayoutForViewportAspect(float.PositiveInfinity);
            view.LayoutForViewportAspect(float.NegativeInfinity);

            Assert.That(view.ProgressButton.transform.parent.localScale, Is.EqualTo(expectedScale));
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

        [Test]
        public void OnLocationPortraitNextCaptionReachesReadableFloorInBothLanguages()
        {
            view = new M02QiQueNightView(root.transform, true, () => { }, onLocation: true);
            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            view.LayoutForViewportAspect(320f / 800f);
            view.Pager.FinishAll();
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Night.Stage, Is.EqualTo(M02QiQueNightStage.ConfrontingDebt));

            var nextRect = (RectTransform)view.Pager.NextButton.transform;
            var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
            foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
            {
                RpgUiLocalization.SetLanguage(language);
                view.Pager.RevealPage();
                Assert.That(view.Pager.HasMorePages, Is.True, language);
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(144f, 76f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[] { (nextLabel, 10, "PagerNextLabel") });
            }

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
            Assert.That(nextLabel.fontSize, Is.EqualTo(14));
            Assert.That(nextLabel.resizeTextForBestFit, Is.True);
        }

        private void AssertPortraitCardLayout(string language)
        {
            RpgUiLocalization.SetLanguage(language);
            string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
            int finishedCount = 0;

            view = new M02QiQueNightView(root.transform, true, () => finishedCount++);

            var canvas = view.AuthoredPanel.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            var progressLabel = view.ProgressButton.GetComponentInChildren<Text>();

            // Stage 1: ConfrontingDebt in portrait layout.
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(32));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(26));
            Assert.That(((RectTransform)view.ProgressButton.transform).sizeDelta,
                Is.EqualTo(new Vector2(840f, 104f)));
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Night.Stage, Is.EqualTo(M02QiQueNightStage.ConfrontingDebt));
            AssertNativePortraitRender(canvas,
                new[] { view.ProgressButton },
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.Dialogue, 8, "Dialogue"),
                    (progressLabel, 8, "ProgressButton")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-qi-que-night-portrait-debt" + suffix, 320, 800);

            // Advance to ReviewingChart in portrait layout.
            view.ProgressButton.onClick.Invoke();
            view.ProgressButton.onClick.Invoke();
            Assert.That(view.Night.Stage, Is.EqualTo(M02QiQueNightStage.ReviewingChart));
            AssertNativePortraitRender(canvas,
                new[] { view.ProgressButton },
                new[]
                {
                    (view.HeadingText, 8, "Heading"),
                    (view.Dialogue, 8, "Dialogue"),
                    (progressLabel, 8, "ProgressButton")
                });
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-qi-que-night-portrait-chart" + suffix, 320, 800);

            // Restore 16:9 legacy layout and verify exact legacy metrics.
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 540f)));
            Assert.That(view.StageIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-346f, 39f)));
            Assert.That(view.StageIcon.rectTransform.sizeDelta, Is.EqualTo(new Vector2(112f, 112f)));
            Assert.That(view.HeadingText.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 211f)));
            Assert.That(view.HeadingText.rectTransform.sizeDelta, Is.EqualTo(new Vector2(835f, 50f)));
            Assert.That(view.HeadingText.fontSize, Is.EqualTo(25));
            Assert.That(view.HeadingText.resizeTextForBestFit, Is.True);
            Assert.That(view.Dialogue.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(72f, 39f)));
            Assert.That(view.Dialogue.rectTransform.sizeDelta, Is.EqualTo(new Vector2(678f, 265f)));
            Assert.That(view.Dialogue.alignment, Is.EqualTo(TextAnchor.MiddleLeft));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(21));
            Assert.That(view.Dialogue.resizeTextForBestFit, Is.True);
            Assert.That(((RectTransform)view.ProgressButton.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -213f)));
            Assert.That(((RectTransform)view.ProgressButton.transform).sizeDelta, Is.EqualTo(new Vector2(540f, 55f)));
            Assert.That(progressLabel.fontSize, Is.EqualTo(18));
            RpgFrameCapture.CaptureOverlayCanvasAt(
                canvas, "m02-qi-que-night-legacy-layout" + suffix, 960, 540);

            // Return to portrait and finish.
            view.LayoutForViewportAspect(320f / 800f);
            view.ProgressButton.onClick.Invoke();
            Assert.That(finishedCount, Is.EqualTo(1));
            Assert.That(view.Night.Stage, Is.EqualTo(M02QiQueNightStage.Finished));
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
            var probeObject = new GameObject("M02 Qi Que Night 320x800 canvas raycast", typeof(Camera));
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
