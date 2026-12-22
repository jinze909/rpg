using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04CastOffViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitKeepsCastOffControlsAt44PxFloorInChinese()
        {
            AssertShortPortraitCastOff(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitKeepsCastOffControlsAt44PxFloorInEnglish()
        {
            AssertShortPortraitCastOff(RpgUiLocalization.English, "-en");
        }

        private static void AssertShortPortraitCastOff(string language, string suffix)
        {
            var root = new GameObject("M04 cast off short portrait" + suffix);
            string savedLanguage = RpgUiLocalization.Language;
            M04CastOffView readyView = null;
            M04CastOffView sailedView = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var saved = new Dictionary<string, int>();
                ConfirmReady(saved);
                Func<string, int> read = key => saved.TryGetValue(key, out int v) ? v : 0;
                Action<string, int> write = (key, value) => saved[key] = value;

                int handoffs = 0;
                readyView = new M04CastOffView(root.transform, read, write, () => handoffs++);
                Canvas readyCanvas = readyView.Panel.GetComponentInParent<Canvas>();
                readyView.LayoutForViewportAspect(320f / 568f);

                Assert.That(readyView.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 860f)));
                Assert.That(((RectTransform)readyView.CastOffButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(840f, 136f)));
                Assert.That(((RectTransform)readyView.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));

                if (readyView.Pager.IsReading)
                {
                    AssertNativeShortPortraitTarget(root, readyCanvas, readyView.Pager.NextButton);
                    readyView.Pager.FinishAll();
                }

                Assert.That(readyView.CastOffButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(readyView.CastOffButton.interactable, Is.True);
                AssertNativeShortPortraitTarget(root, readyCanvas, readyView.CastOffButton);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    readyCanvas, "m04-cast-off-short-ready" + suffix, 320, 568);

                // Switching 320x568 <-> 320x800 restores tall portrait and preserves finished pager.
                readyView.LayoutForViewportAspect(320f / 800f);
                Assert.That(readyView.Pager.IsReading, Is.False);
                Assert.That(readyView.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 720f)));
                Assert.That(((RectTransform)readyView.CastOffButton.transform).sizeDelta.y, Is.EqualTo(84f));
                Assert.That(((RectTransform)readyView.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(180f, 72f)));

                readyView.LayoutForViewportAspect(320f / 568f);
                Assert.That(readyView.Pager.IsReading, Is.False);
                Assert.That(readyView.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 860f)));
                Assert.That(((RectTransform)readyView.CastOffButton.transform).sizeDelta.y, Is.EqualTo(136f));
                Assert.That(((RectTransform)readyView.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));

                readyView.CastOffButton.onClick.Invoke();
                Assert.That(handoffs, Is.EqualTo(1));
                readyView.Dispose();
                readyView = null;

                // Sailed retry state (longer briefing with song, paging + Continue at 44 px floor).
                int retries = 0;
                sailedView = new M04CastOffView(root.transform, read, write, () => retries++);
                Canvas sailedCanvas = sailedView.Panel.GetComponentInParent<Canvas>();
                sailedView.LayoutForViewportAspect(320f / 568f);
                if (sailedView.Pager.IsReading)
                {
                    AssertNativeShortPortraitTarget(root, sailedCanvas, sailedView.Pager.NextButton);
                    sailedView.Pager.FinishAll();
                }

                Assert.That(sailedView.CastOffButton.gameObject.activeInHierarchy, Is.True);
                AssertNativeShortPortraitTarget(root, sailedCanvas, sailedView.CastOffButton);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    sailedCanvas, "m04-cast-off-short-sailed" + suffix, 320, 568);

                sailedView.CastOffButton.onClick.Invoke();
                Assert.That(retries, Is.EqualTo(1));
            }
            finally
            {
                readyView?.Dispose();
                sailedView?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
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
            var probeObject = new GameObject("M04 cast off 320x568 raycast", typeof(Camera));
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
