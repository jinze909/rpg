using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04DockPreflightViewLifecycleTests
    {
        [Test]
        public void DestroyedCanvasReportsDisposedImmediatelyAndBlocksAdvanceAndLocaleRefresh()
        {
            var root = new GameObject("M04DockPreflightCanvasDestroyRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M04DockPreflightView view = null;

            try
            {
                int completions = 0;
                view = new M04DockPreflightView(
                    root.transform,
                    M03VoyageChoice.QiQueMerchant,
                    () => completions++);

                Assert.That(view.IsDisposed, Is.False);
                var button = view.AdvanceButton;

                UnityEngine.Object.DestroyImmediate(view.Panel.parent.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => button.onClick.Invoke());
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.DawnSupply));
                Assert.That(completions, Is.Zero);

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
            var root = new GameObject("M04DockPreflightAspectRoot");
            M04DockPreflightView view = null;

            try
            {
                view = new M04DockPreflightView(
                    root.transform,
                    M03VoyageChoice.LuJunEscort,
                    () => { });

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

        private static void AssertPortraitViewportReadableAndHittable(string language, string localeTag)
        {
            var root = new GameObject("M04DockPreflightPortrait_" + localeTag);
            string previousLanguage = RpgUiLocalization.Language;
            M04DockPreflightView view = null;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                int completions = 0;
                view = new M04DockPreflightView(
                    root.transform,
                    M03VoyageChoice.QiQueMerchant,
                    () => completions++);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                // Reading state at 320x800 portrait viewport (advance is held by pager while reading).
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 720f)));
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
                    canvas, "m04-dock-preflight-portrait-reading-" + localeTag, 320, 800);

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
                    canvas, "m04-dock-preflight-portrait-advance-" + localeTag, 320, 800);

                // Switching back to 16:9 restores the legacy compact bottom layout.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(914f, 229f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(20));
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(18));
                Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-dock-preflight-legacy-layout-" + localeTag, 960, 540);

                // Return to portrait and verify full stage progression still works.
                view.LayoutForViewportAspect(320f / 800f);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyVoyageRoute));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.VerifyPhysicalReadiness));
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M04DockPreflightStage.Finished));
                Assert.That(completions, Is.EqualTo(1));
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
            var probeObject = new GameObject("M04DockPreflight 320x800 canvas raycast", typeof(Camera));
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
