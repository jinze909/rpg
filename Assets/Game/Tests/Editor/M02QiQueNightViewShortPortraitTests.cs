using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02QiQueNightViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitKeepsQiQueNightControlsAt44PxFloorInChinese()
        {
            AssertShortPortraitQiQueNight(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitKeepsQiQueNightControlsAt44PxFloorInEnglish()
        {
            AssertShortPortraitQiQueNight(RpgUiLocalization.English, "-en");
        }

        private static void AssertShortPortraitQiQueNight(string language, string suffix)
        {
            var root = new GameObject("M02 Qi Que night short portrait" + suffix);
            string savedLanguage = RpgUiLocalization.Language;
            M02QiQueNightView cardView = null;
            M02QiQueNightView warehouseView = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);

                // Card mode (onLocation: false) on 320x568.
                cardView = new M02QiQueNightView(root.transform, true, () => { });
                Canvas cardCanvas = cardView.AuthoredPanel.GetComponentInParent<Canvas>();
                cardView.LayoutForViewportAspect(320f / 568f);

                Assert.That(cardView.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)cardView.ProgressButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                AssertNativeShortPortraitTarget(root, cardCanvas, cardView.ProgressButton);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    cardCanvas, "m02-qi-que-night-short-card" + suffix, 320, 568);

                // Switching 320x568 <-> 320x800 restores tall portrait and returns cleanly.
                cardView.LayoutForViewportAspect(320f / 800f);
                Assert.That(cardView.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1800f)));
                Assert.That(((RectTransform)cardView.ProgressButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 104f)));

                cardView.LayoutForViewportAspect(320f / 568f);
                Assert.That(cardView.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)cardView.ProgressButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));

                cardView.Dispose();
                cardView = null;

                // On-location warehouse mode (onLocation: true) on 320x568.
                int completed = 0;
                warehouseView = new M02QiQueNightView(
                    root.transform, true, () => completed++, onLocation: true);
                Canvas warehouseCanvas = warehouseView.AuthoredPanel.GetComponentInParent<Canvas>();
                warehouseView.LayoutForViewportAspect(320f / 568f);

                // Advance into ConfrontingDebt so multi-page reading is guaranteed in both locales.
                if (warehouseView.Pager.IsReading)
                    warehouseView.Pager.FinishAll();
                warehouseView.ProgressButton.onClick.Invoke();
                Assert.That(warehouseView.Night.Stage, Is.EqualTo(M02QiQueNightStage.ConfrontingDebt));
                Assert.That(((RectTransform)warehouseView.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(((RectTransform)warehouseView.ProgressButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));

                if (warehouseView.Pager.IsReading)
                {
                    AssertNativeShortPortraitTarget(root, warehouseCanvas, warehouseView.Pager.NextButton);
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        warehouseCanvas, "m02-qi-que-night-short-warehouse-reading" + suffix, 320, 568);
                    warehouseView.Pager.FinishAll();
                }

                Assert.That(warehouseView.ProgressButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(warehouseView.ProgressButton.interactable, Is.True);
                AssertNativeShortPortraitTarget(root, warehouseCanvas, warehouseView.ProgressButton);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    warehouseCanvas, "m02-qi-que-night-short-warehouse-action" + suffix, 320, 568);

                // Round-trip 320x568 <-> 320x800 preserves finished pager and restores tall portrait sizes.
                warehouseView.LayoutForViewportAspect(320f / 800f);
                Assert.That(warehouseView.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)warehouseView.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(144f, 76f)));
                Assert.That(((RectTransform)warehouseView.ProgressButton.transform).sizeDelta,
                    Is.EqualTo(RpgUiTheme.DialogueAdvanceSize));

                warehouseView.LayoutForViewportAspect(320f / 568f);
                Assert.That(warehouseView.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)warehouseView.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));
                Assert.That(((RectTransform)warehouseView.ProgressButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(completed, Is.Zero);
            }
            finally
            {
                cardView?.Dispose();
                warehouseView?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeShortPortraitTarget(GameObject root, Canvas canvas, Button button)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var eventSystem = EventSystem.current ?? root.AddComponent<EventSystem>();
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M02 Qi Que 320x568 raycast", typeof(Camera));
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
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                    high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                    Is.True, button.name + " must fit 320x568 and reach 44 px floor.");

                var hits = new List<RaycastResult>();
                var data = new PointerEventData(eventSystem)
                    { button = PointerEventData.InputButton.Left };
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
