using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04DepartureReadinessViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitKeepsPagerConfirmAndBackAt44PxFloorInChinese()
        {
            AssertShortPortraitLayout(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitKeepsPagerConfirmAndBackAt44PxFloorInEnglish()
        {
            AssertShortPortraitLayout(RpgUiLocalization.English, "-en");
        }

        private static void AssertShortPortraitLayout(string language, string suffix)
        {
            var root = new GameObject("M04 departure readiness short portrait" + suffix);
            string savedLanguage = RpgUiLocalization.Language;
            M04DepartureReadinessView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var ready = new M04DepartureManifest(M03VoyageChoice.HanQiaoOfficial,
                    "Inspected hull", "Confirmed pilot", 3, "Inspected tender",
                    true, 18, 13, "Named landing receiver", true, false);
                view = new M04DepartureReadinessView(root.transform, ready, _ => { }, () => { });
                Canvas canvas = view.Details.GetComponentInParent<Canvas>();

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(((RectTransform)view.BackButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));

                var controls = new List<Button> { view.ConfirmButton, view.BackButton };
                if (view.Pager.NextButton.gameObject.activeInHierarchy)
                    controls.Add(view.Pager.NextButton);
                AssertNativeShortPortraitControls(root, canvas, controls.ToArray());
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-departure-readiness-short-ready" + suffix, 320, 568);

                // Switching 320x568 <-> 320x800 preserves finished pager state and tall-portrait metrics.
                if (view.Pager.IsReading)
                    view.Pager.FinishAll();
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1480f)));
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 88f)));
                Assert.That(((RectTransform)view.BackButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 88f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(180f, 72f)));

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(view.AuthoredPanel.sizeDelta, Is.EqualTo(new Vector2(960f, 1640f)));
                Assert.That(((RectTransform)view.ConfirmButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(((RectTransform)view.BackButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeShortPortraitControls(
            GameObject root, Canvas canvas, Button[] controls)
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
            var probeObject = new GameObject("M04 readiness 320x568 canvas raycast", typeof(Camera));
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
                var screenRects = new List<Rect>(controls.Length);
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(eventSystem)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                        high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                        Is.True, button.name + " must fit 320x568 and reach 44 px touch target floor.");
                    var rect = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
                    foreach (var other in screenRects)
                        Assert.That(rect.Overlaps(other), Is.False, button.name + " must not overlap another button.");
                    screenRects.Add(rect);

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
