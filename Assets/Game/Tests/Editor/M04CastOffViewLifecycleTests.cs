using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04CastOffViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> saved)
        {
            return key => saved.TryGetValue(key, out int value) ? value : 0;
        }

        private static void ConfirmReady(Dictionary<string, int> saved)
        {
            saved[M03LuJunFacts.ConfessionKey] = (int)M03LuConfession.NotAsked + 1;
            saved[M03LuJunFacts.SecrecyKey] = (int)M03SecrecyAnswer.NotTriggered + 1;
            saved[M03LuJunFacts.VoyageKey] = (int)M03VoyageChoice.QiQueMerchant + 1;
            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant, "Verified hull", "A Yuan", 4,
                "Actual shallow tender", true, 15, 9, "Named landing receiver",
                false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest,
                (key, value) => saved[key] = value), Is.True);
        }

        [Test]
        public void DestroyedCanvasReportsDisposedImmediatelyAndBlocksCastOffAndLocaleRefresh()
        {
            var root = new GameObject("M04CastOffCanvasDestroyRoot");
            var saved = new Dictionary<string, int>();
            ConfirmReady(saved);
            string previousLanguage = RpgUiLocalization.Language;
            M04CastOffView view = null;

            try
            {
                int sailedCallbacks = 0;
                view = new M04CastOffView(
                    root.transform,
                    Reader(saved),
                    (key, value) => saved[key] = value,
                    () => sailedCallbacks++);

                Assert.That(view.IsDisposed, Is.False);
                var button = view.CastOffButton;

                UnityEngine.Object.DestroyImmediate(view.Panel.parent.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => button.onClick.Invoke());
                Assert.That(sailedCallbacks, Is.Zero);
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.Zero);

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
            var root = new GameObject("M04CastOffAspectRoot");
            var saved = new Dictionary<string, int>();
            ConfirmReady(saved);
            M04CastOffView view = null;

            try
            {
                view = new M04CastOffView(
                    root.transform,
                    Reader(saved),
                    (key, value) => saved[key] = value,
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
        public void PortraitLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutChinese()
        {
            AssertPortraitLayout(RpgUiLocalization.Chinese);
        }

        [Test]
        public void PortraitLayoutReflowsControlsFitsViewportAndRestoresLegacyLayoutEnglish()
        {
            AssertPortraitLayout(RpgUiLocalization.English);
        }

        private static void AssertPortraitLayout(string language)
        {
            var root = new GameObject("M04CastOffPortrait_" + language);
            var saved = new Dictionary<string, int>();
            ConfirmReady(saved);
            string previousLanguage = RpgUiLocalization.Language;
            M04CastOffView view = null;
            int sailedCallbacks = 0;

            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M04CastOffView(
                    root.transform,
                    Reader(saved),
                    (key, value) => saved[key] = value,
                    () => sailedCallbacks++);

                string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                var actionLabel = view.CastOffButton.GetComponentInChildren<Text>();
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>();

                // Portrait ready-to-sail state.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 720f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(34));
                Assert.That(view.Details.fontSize, Is.EqualTo(30));
                Assert.That(((RectTransform)view.CastOffButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 84f)));
                Assert.That(actionLabel.fontSize, Is.EqualTo(32));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(nextLabel.preferredHeight, Is.LessThanOrEqualTo(nextRect.sizeDelta.y));
                AssertNativePortraitRender(canvas,
                    new[] { view.CastOffButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 8, "PageText"),
                        (actionLabel, 8, "CastOffButton")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-cast-off-portrait-ready" + suffix, 320, 800);

                // Portrait already-sailed retry state.
                saved[M04DepartureFacts.SailedKey] = 1;
                view.Refresh();
                view.Pager.FinishAll();
                AssertNativePortraitRender(canvas,
                    new[] { view.CastOffButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (view.Pager.PageText, 8, "PageText"),
                        (actionLabel, 8, "ContinueButton")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-cast-off-portrait-sailed" + suffix, 320, 800);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                saved[M04DepartureFacts.SailedKey] = 0;
                view.Refresh();
                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(912f, 196f)));
                Assert.That(view.Panel.anchoredPosition, Is.EqualTo(new Vector2(0f, 107f)));
                Assert.That(view.StatusIcon.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(-376f, 20f)));
                Assert.That(view.Heading.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(64f, 71f)));
                Assert.That(view.Heading.rectTransform.sizeDelta, Is.EqualTo(new Vector2(707f, 35f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(21));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(21));
                Assert.That(view.Details.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(64f, 8f)));
                Assert.That(view.Details.rectTransform.sizeDelta, Is.EqualTo(new Vector2(710f, 95f)));
                Assert.That(view.Details.fontSize, Is.EqualTo(17));
                Assert.That(((RectTransform)view.CastOffButton.transform).anchoredPosition,
                    Is.EqualTo(new Vector2(310f, -74f)));
                Assert.That(((RectTransform)view.CastOffButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(220f, 36f)));
                Assert.That(actionLabel.fontSize, Is.EqualTo(16));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-cast-off-legacy-layout" + suffix, 960, 540);

                // Return to portrait and verify cast-off delivery still succeeds.
                view.LayoutForViewportAspect(320f / 800f);
                view.Pager.FinishAll();
                view.CastOffButton.onClick.Invoke();
                Assert.That(sailedCallbacks, Is.EqualTo(1));
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.EqualTo(1));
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
            var probeObject = new GameObject("M04 320x800 canvas raycast", typeof(Camera));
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
