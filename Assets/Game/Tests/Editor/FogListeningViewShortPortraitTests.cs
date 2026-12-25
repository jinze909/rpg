using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class FogListeningViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitViewportEnlargesAllControlsTo44PxInChinese()
        {
            AssertShortPortraitControls44Px(RpgUiLocalization.Chinese, "zh");
        }

        [Test]
        public void ShortPortraitViewportEnlargesAllControlsTo44PxInEnglish()
        {
            AssertShortPortraitControls44Px(RpgUiLocalization.English, "en");
        }

        [Test]
        public void CueTextFollowsPlayerTextSizeAndRestoresStandard()
        {
            bool hadPref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            int savedPref = PlayerPrefs.GetInt(RpgTextSize.PreferenceKey, 0);
            string savedLanguage = RpgUiLocalization.Language;
            var root = new GameObject("FogListeningTextSize");
            FogListeningView view = null;
            try
            {
                RpgTextSize.SetLarge(false);
                int grew = 0;
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    view?.Dispose();
                    var session = new FogListeningSession(
                        new[]
                        {
                            new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 90)
                        },
                        maxListenFocus: 1,
                        maxHullIntegrity: 2);
                    view = new FogListeningView(root.transform, session, _ => { });
                    var cue = (RpgCjkText)view.CueText;
                    Assert.That(cue.FollowsTextSize, Is.True, lang);

                    foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                    {
                        string at = lang + " " + aspect;
                        view.LayoutForViewportAspect(aspect);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(cue.DrawnFontSize, Is.EqualTo(16), at);
                        int standard = DrawnSize(cue);

                        RpgTextSize.SetLarge(true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(cue.DrawnFontSize, Is.EqualTo(RpgTextSize.Scale(16)), at);
                        int large = DrawnSize(cue);
                        Assert.That(large, Is.GreaterThanOrEqualTo(standard), at);
                        Assert.That(large, Is.LessThanOrEqualTo(RpgTextSize.Scale(standard) + 1), at);
                        if (large > standard)
                            grew++;
                        Assert.That(cue.DrawnText.Replace("\n", string.Empty),
                            Is.EqualTo(cue.text.Replace("\n", string.Empty)), at);

                        RpgTextSize.SetLarge(false);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(cue.DrawnFontSize, Is.EqualTo(16), "Back at " + at);
                        Assert.That(DrawnSize(cue), Is.EqualTo(standard), "Back at " + at);
                    }
                }
                Assert.That(grew, Is.GreaterThan(0), "Large text grows the fog cue narration where it has room.");
            }
            finally
            {
                view?.Dispose();
                if (hadPref) PlayerPrefs.SetInt(RpgTextSize.PreferenceKey, savedPref);
                else PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static int DrawnSize(RpgCjkText label)
        {
            if (!label.resizeTextForBestFit)
                return label.DrawnFontSize;
            TextGenerationSettings settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            settings.resizeTextMaxSize = label.DrawnFontSize;
            label.cachedTextGenerator.Populate(label.DrawnText, settings);
            return Mathf.RoundToInt(label.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.0001f, label.pixelsPerUnit));
        }

        private static void AssertShortPortraitControls44Px(string language, string localeTag)
        {
            var root = new GameObject("FogListeningShortPortrait_" + localeTag);
            string savedLanguage = RpgUiLocalization.Language;
            FogListeningView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = new FogListeningSession(
                    new[]
                    {
                        new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 90)
                    },
                    maxListenFocus: 1,
                    maxHullIntegrity: 2);
                view = new FogListeningView(root.transform, session, _ => { });
                var canvas = view.PortButton.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                view.LayoutForViewportAspect(320f / 568f);
                var activeButtons = new[]
                {
                    view.ReplayButton,
                    view.PortButton,
                    view.HoldButton,
                    view.StarboardButton,
                    view.FocusButton,
                    view.SlowButton,
                    view.SignalButton
                };
                AssertShortPortraitButtonsHitAndSized(canvas, activeButtons);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-fog-short-portrait-active-" + localeTag, 320, 568);

                // Completing the leg swaps ReplayButton for ContinueButton at >= 44px height.
                view.HoldButton.onClick.Invoke();
                Assert.That(session.IsComplete, Is.True);
                Assert.That(view.ContinueButton.gameObject.activeInHierarchy, Is.True);
                AssertShortPortraitButtonsHitAndSized(canvas, new[] { view.ContinueButton });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-fog-short-portrait-complete-" + localeTag, 320, 568);

                // Returning to 320x800 and 16:9 restores legacy heights.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta.y, Is.EqualTo(84f));
                Assert.That(((RectTransform)view.PortButton.transform).sizeDelta.y, Is.EqualTo(40f));

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(((RectTransform)view.ContinueButton.transform).sizeDelta.y, Is.EqualTo(44f));
                Assert.That(((RectTransform)view.PortButton.transform).sizeDelta.y, Is.EqualTo(40f));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertShortPortraitButtonsHitAndSized(Canvas canvas, Button[] controls)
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
            var probeObject = new GameObject("FogListening 320x568 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 568, 24);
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
                    568f / scaler.referenceResolution.y);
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
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.y - low.y >= 43.5f, Is.True, button.name + " must reach 44px inside 320x568.");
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
