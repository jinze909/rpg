using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M05HarborWalkViewLifecycleTests
    {
        [Test]
        public void DestroyedCanvasReportsDisposedImmediatelyAndBlocksBeatAdvanceAndLocaleRefresh()
        {
            var root = new GameObject("M05HarborWalkCanvasDestroyRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M05HarborWalkView view = null;

            try
            {
                int observed = 0;
                int finished = 0;
                view = new M05HarborWalkView(
                    root.transform,
                    () => finished++,
                    _ => observed++);

                Assert.That(view.IsDisposed, Is.False);
                var button = view.AdvanceButton;

                UnityEngine.Object.DestroyImmediate(view.Panel.parent.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => button.onClick.Invoke());
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.RepairStall));
                Assert.That(observed, Is.Zero);
                Assert.That(finished, Is.Zero);

                string alternate = previousLanguage == RpgUiLocalization.Chinese
                    ? RpgUiLocalization.English
                    : RpgUiLocalization.Chinese;
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(alternate));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NonFiniteAndNonPositiveAspectIsIgnoredWithoutCorruptingPanelScale()
        {
            var root = new GameObject("M05HarborWalkAspectRoot");
            M05HarborWalkView view = null;

            try
            {
                view = new M05HarborWalkView(root.transform, () => { });
                view.LayoutForViewportAspect(16f / 9f);
                Vector3 baselineScale = view.Panel.localScale;

                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NaN));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.PositiveInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NegativeInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(0f));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(-1f));
                Assert.That(view.Panel.localScale, Is.EqualTo(baselineScale));
                Assert.That(view.IsDisposed, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitViewportRendersReadableAndHittableInChinese()
        {
            AssertPortraitViewportReadableAndHittable(RpgUiLocalization.Chinese, "zh");
        }

        [Test]
        public void PortraitViewportRendersReadableAndHittableInEnglish()
        {
            AssertPortraitViewportReadableAndHittable(RpgUiLocalization.English, "en");
        }

        [Test]
        public void ShortPortraitViewportUsesMinimumTouchTargetHeightInChinese()
        {
            AssertShortPortraitViewportTouchTargets(RpgUiLocalization.Chinese, "zh");
        }

        [Test]
        public void ShortPortraitViewportUsesMinimumTouchTargetHeightInEnglish()
        {
            AssertShortPortraitViewportTouchTargets(RpgUiLocalization.English, "en");
        }

        private static void AssertShortPortraitViewportTouchTargets(string language, string localeTag)
        {
            var root = new GameObject("M05HarborWalkShortPortrait_" + localeTag);
            string previousLanguage = RpgUiLocalization.Language;
            M05HarborWalkView view = null;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M05HarborWalkView(root.transform, () => { });
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 860f)));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);

                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var advanceLabel = view.AdvanceButton.GetComponentInChildren<Text>(true);
                Assert.That(nextLabel, Is.Not.Null);
                Assert.That(advanceLabel, Is.Not.Null);

                AssertNativePortraitRender(
                    canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "heading"),
                        (view.Pager.PageText, 8, "dialogue"),
                        (nextLabel, 8, "next")
                    },
                    320, 568, 44f);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-harbor-walk-short-portrait-reading-" + localeTag, 320, 568);

                int guard = 0;
                while (view.Pager.IsReading && guard++ < 16)
                    view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.True);

                AssertNativePortraitRender(
                    canvas,
                    new[] { view.AdvanceButton },
                    new[]
                    {
                        (view.Heading, 8, "heading"),
                        (view.Pager.PageText, 8, "dialogue"),
                        (advanceLabel, 8, "advance")
                    },
                    320, 568, 44f);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-harbor-walk-short-portrait-advance-" + localeTag, 320, 568);

                // Switching between short portrait and tall portrait must keep the >= 44 px
                // touch floor without rewinding finished reading state.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 860f)));
                Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.True);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 860f)));
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitViewportReadableAndHittable(string language, string localeTag)
        {
            var root = new GameObject("M05HarborWalkPortrait_" + localeTag);
            string previousLanguage = RpgUiLocalization.Language;
            M05HarborWalkView view = null;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                int finished = 0;
                view = new M05HarborWalkView(root.transform, () => finished++);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                // Reading state at 320x800 portrait viewport (advance is held by pager while reading).
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 860f)));
                Assert.That(view.Heading.fontSize, Is.GreaterThanOrEqualTo(32));
                Assert.That(view.Dialogue.fontSize, Is.GreaterThanOrEqualTo(30));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);

                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var advanceLabel = view.AdvanceButton.GetComponentInChildren<Text>(true);
                Assert.That(nextLabel, Is.Not.Null);
                Assert.That(advanceLabel, Is.Not.Null);
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                AssertNativePortraitRender(
                    canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "heading"),
                        (view.Pager.PageText, 8, "dialogue"),
                        (nextLabel, 8, "next")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-harbor-walk-portrait-reading-" + localeTag, 320, 800);

                // Turn pages until reading finishes and the pager releases the advance control.
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 16)
                    view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.True);

                AssertNativePortraitRender(
                    canvas,
                    new[] { view.AdvanceButton },
                    new[]
                    {
                        (view.Heading, 8, "heading"),
                        (view.Pager.PageText, 8, "dialogue"),
                        (advanceLabel, 8, "advance")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-harbor-walk-portrait-advance-" + localeTag, 320, 800);

                // Switching back to 16:9 restores the legacy compact bottom layout.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 202f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(17));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m05-harbor-walk-legacy-layout-" + localeTag, 960, 540);

                // Return to portrait and verify full progression still works.
                view.LayoutForViewportAspect(320f / 800f);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.FisherRumor));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.MarketAccusation));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Beat, Is.EqualTo(M05HarborBeat.Finished));
                Assert.That(finished, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels,
            int viewportWidth = 320,
            int viewportHeight = 800,
            float minControlHeightPx = 44f)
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
            var probeObject = new GameObject($"M05Harbor {viewportWidth}x{viewportHeight} canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(viewportWidth, viewportHeight, 24);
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
                canvas.scaleFactor = Mathf.Min(viewportWidth / scaler.referenceResolution.x,
                    viewportHeight / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= viewportWidth && low.y >= 0f && high.y <= viewportHeight &&
                        high.y - low.y >= minControlHeightPx, Is.True, button.name + " must fit the evidence viewport.");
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
