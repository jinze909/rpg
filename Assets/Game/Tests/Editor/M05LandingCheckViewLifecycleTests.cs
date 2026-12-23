using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M05LandingCheckViewLifecycleTests
    {
        [Test]
        public void DestroyedCanvasReportsDisposedImmediatelyAndBlocksConfirmAndLocaleRefresh()
        {
            var root = new GameObject("M05LandingCheckCanvasDestroyRoot");
            string previousLanguage = RpgUiLocalization.Language;
            M05LandingCheckView view = null;

            try
            {
                int confirmations = 0;
                view = new M05LandingCheckView(
                    root.transform,
                    new M05LandingReport(3, 8, true, true),
                    _ => confirmations++);

                Assert.That(view.IsDisposed, Is.False);
                var button = view.ConfirmButton;

                UnityEngine.Object.DestroyImmediate(view.Panel.parent.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => button.onClick.Invoke());
                Assert.That(confirmations, Is.Zero);

                string alternate = previousLanguage == RpgUiLocalization.Chinese
                    ? RpgUiLocalization.English
                    : RpgUiLocalization.Chinese;
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(alternate));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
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
            var root = new GameObject("M05LandingCheckAspectRoot");
            M05LandingCheckView view = null;

            try
            {
                view = new M05LandingCheckView(
                    root.transform,
                    new M05LandingReport(3, 8, true, true),
                    _ => { });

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
        public void NarrowLandingCheckRendersReadableAndConfirmableInBothLanguages()
        {
            var root = new GameObject("M05 portrait landing check regression");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    int confirmedCalls = 0;
                    // Use the delayed-tender report because it has the longest warning copy.
                    var report = new M05LandingReport(2, 0, false, false);
                    using (var view = new M05LandingCheckView(
                        root.transform, report, _ => confirmedCalls++))
                    {
                        Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                        view.LayoutForViewportAspect(320f / 800f);
                        Canvas.ForceUpdateCanvases();

                        Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 580f)));
                        Assert.That(view.Heading.fontSize, Is.EqualTo(30));
                        Assert.That(view.Summary.fontSize, Is.EqualTo(29));
                        var iconRect = view.StatusIcon.rectTransform;
                        var headingRect = view.Heading.rectTransform;
                        var summaryRect = view.Summary.rectTransform;
                        var confirmRect = (RectTransform)view.ConfirmButton.transform;
                        float panelBottom = -view.Panel.rect.height / 2f;

                        Assert.That(headingRect.anchoredPosition.x - headingRect.rect.width / 2f,
                            Is.GreaterThan(iconRect.anchoredPosition.x + iconRect.rect.width / 2f));
                        Assert.That(summaryRect.anchoredPosition.y + summaryRect.rect.height / 2f,
                            Is.LessThan(iconRect.anchoredPosition.y - iconRect.rect.height / 2f));
                        Assert.That(confirmRect.anchoredPosition.y + confirmRect.rect.height / 2f,
                            Is.LessThan(summaryRect.anchoredPosition.y - summaryRect.rect.height / 2f));
                        Assert.That(confirmRect.anchoredPosition.y - confirmRect.rect.height / 2f,
                            Is.GreaterThan(panelBottom));
                        Assert.That(confirmRect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
                        Assert.That(view.ConfirmButton.GetComponentInChildren<Text>().fontSize, Is.EqualTo(28));
                        AssertPortraitOverlayEdges(canvas, new[] { view.ConfirmButton });
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m05-landing-check-portrait" + suffix, 320, 800);

                        // Switching back to 16:9 restores legacy layout.
                        view.LayoutForViewportAspect(16f / 9f);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 206f)));
                        Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                        Assert.That(view.Summary.fontSize, Is.EqualTo(16));
                        Assert.That(confirmRect.sizeDelta, Is.EqualTo(new Vector2(222f, 35f)));
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m05-landing-check-legacy-layout" + suffix, 960, 540);

                        // Confirming in portrait records once cleanly.
                        view.LayoutForViewportAspect(320f / 800f);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(confirmedCalls, Is.Zero);
                        view.ConfirmButton.onClick.Invoke();
                        Assert.That(confirmedCalls, Is.EqualTo(1));
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            foreach (string child in new[] { "border", "backing", "icon" })
            {
                var root = new GameObject("M05 landing missing portrait child");
                try
                {
                    using (var view = new M05LandingCheckView(
                        root.transform, new M05LandingReport(3, 8, true, true), _ => { }))
                    {
                        view.LayoutForViewportAspect(16f / 9f);
                        GameObject missing = child == "border" ? view.Panel.Find("M05 landing border").gameObject :
                            child == "backing" ? view.Panel.Find("M05 landing backing").gameObject :
                            view.StatusIcon.gameObject;
                        UnityEngine.Object.DestroyImmediate(missing);
                        Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f), child);
                        Assert.That(view.IsDisposed, Is.True, child);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ShortPortraitLandingCheckConfirmReaches44PxTargetInEnglish()
        {
            AssertShortPortraitLandingCheckTarget(RpgUiLocalization.English, "-en");
        }

        [Test]
        public void ShortPortraitLandingCheckConfirmReaches44PxTargetInChinese()
        {
            AssertShortPortraitLandingCheckTarget(RpgUiLocalization.Chinese, "-zh");
        }

        private static void AssertShortPortraitLandingCheckTarget(string language, string suffix)
        {
            var root = new GameObject("M05 short portrait landing check" + suffix);
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                int confirmedCalls = 0;
                // Use the delayed-tender report because it has the longest warning copy.
                var report = new M05LandingReport(2, 0, false, false);
                using (var view = new M05LandingCheckView(
                    root.transform, report, _ => confirmedCalls++))
                {
                    Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                    view.LayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();

                    Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 580f)));
                    var iconRect = view.StatusIcon.rectTransform;
                    var headingRect = view.Heading.rectTransform;
                    var summaryRect = view.Summary.rectTransform;
                    var confirmRect = (RectTransform)view.ConfirmButton.transform;
                    var confirmLabel = view.ConfirmButton.GetComponentInChildren<Text>();
                    float panelBottom = -view.Panel.rect.height / 2f;

                    Assert.That(confirmRect.sizeDelta, Is.EqualTo(new Vector2(842f, 132f)));
                    Assert.That(confirmRect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
                    Assert.That(headingRect.anchoredPosition.x - headingRect.rect.width / 2f,
                        Is.GreaterThan(iconRect.anchoredPosition.x + iconRect.rect.width / 2f));
                    Assert.That(summaryRect.anchoredPosition.y + summaryRect.rect.height / 2f,
                        Is.LessThan(iconRect.anchoredPosition.y - iconRect.rect.height / 2f));
                    Assert.That(confirmRect.anchoredPosition.y + confirmRect.rect.height / 2f,
                        Is.LessThan(summaryRect.anchoredPosition.y - summaryRect.rect.height / 2f));
                    Assert.That(confirmRect.anchoredPosition.y - confirmRect.rect.height / 2f,
                        Is.GreaterThan(panelBottom));

                    AssertNativeShortPortraitRender(
                        canvas,
                        new[] { view.ConfirmButton },
                        new[]
                        {
                            (view.Heading, 8, "Heading"),
                            (view.Summary, 8, "Summary"),
                            (confirmLabel, 8, "Confirm")
                        });
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "m05-landing-check-short" + suffix, 320, 568);

                    // Switching from short portrait to tall portrait keeps the >= 44 px portrait target.
                    view.LayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 580f)));
                    Assert.That(confirmRect.sizeDelta, Is.EqualTo(new Vector2(842f, 132f)));
                    Assert.That(confirmRect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));

                    // Switching back to short portrait keeps confirm working once.
                    view.LayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(confirmedCalls, Is.Zero);
                    view.ConfirmButton.onClick.Invoke();
                    Assert.That(confirmedCalls, Is.EqualTo(1));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeShortPortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var priorMode = canvas.renderMode;
            var priorCamera = canvas.worldCamera;
            float priorDistance = canvas.planeDistance;
            float priorScale = canvas.scaleFactor;
            bool priorScaler = scaler.enabled;
            var priorTarget = RenderTexture.active;
            var probe = new GameObject("M05 landing 320x568 raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 568, 24);
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(
                    320f / scaler.referenceResolution.x,
                    568f / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left
                };
                foreach (Button button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.y - low.y >= 43.5f, Is.True, button.name);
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
                RenderTexture.active = priorTarget;
                if (target != null)
                    RenderTexture.ReleaseTemporary(target);
                canvas.renderMode = priorMode;
                canvas.worldCamera = priorCamera;
                canvas.planeDistance = priorDistance;
                canvas.scaleFactor = priorScale;
                scaler.enabled = priorScaler;
                Canvas.ForceUpdateCanvases();
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        private static void AssertPortraitOverlayEdges(Canvas canvas, Button[] hits)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var priorMode = canvas.renderMode;
            var priorCamera = canvas.worldCamera;
            float priorDistance = canvas.planeDistance;
            float priorScale = canvas.scaleFactor;
            bool priorScaler = scaler.enabled;
            var priorTarget = RenderTexture.active;
            var probe = new GameObject("M05 landing viewport edge raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 800, 24);
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(
                    320f / scaler.referenceResolution.x,
                    800f / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var results = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left
                };
                GameObject Receiver(Vector2 at)
                {
                    data.position = at;
                    results.Clear();
                    raycaster.Raycast(data, results);
                    return results.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(results[0].gameObject);
                }
                var points = new Vector3[4];
                foreach (Button button in hits)
                {
                    ((RectTransform)button.transform).GetWorldCorners(points);
                    Vector2 lt = RectTransformUtility.WorldToScreenPoint(camera, points[1]);
                    Vector2 rb = RectTransformUtility.WorldToScreenPoint(camera, points[3]);
                    Assert.That(lt.x >= 0f && rb.x <= 320f && rb.y >= 0f && lt.y <= 800f &&
                        lt.y - rb.y >= 43.5f,
                        Is.True, button.name);
                    float mid = (lt.x + rb.x) / 2f;
                    Assert.That(Receiver(new Vector2(mid, lt.y - 1f)), Is.SameAs(button.gameObject));
                    Assert.That(Receiver(new Vector2(mid, rb.y + 1f)), Is.SameAs(button.gameObject));
                }
            }
            finally
            {
                RenderTexture.active = priorTarget;
                if (target != null)
                    RenderTexture.ReleaseTemporary(target);
                canvas.renderMode = priorMode;
                canvas.worldCamera = priorCamera;
                canvas.planeDistance = priorDistance;
                canvas.scaleFactor = priorScale;
                scaler.enabled = priorScaler;
                Canvas.ForceUpdateCanvases();
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }
    }
}
