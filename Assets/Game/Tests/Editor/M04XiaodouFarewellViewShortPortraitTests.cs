using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04XiaodouFarewellViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitKeepsPagerAdvanceAndChoicesAt44PxFloorInChinese()
        {
            AssertShortPortraitLayout(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitKeepsPagerAdvanceAndChoicesAt44PxFloorInEnglish()
        {
            AssertShortPortraitLayout(RpgUiLocalization.English, "-en");
        }

        private static void AssertShortPortraitLayout(string language, string suffix)
        {
            var root = new GameObject("M04 Xiaodou farewell short portrait" + suffix);
            string savedLanguage = RpgUiLocalization.Language;
            M04XiaodouFarewellView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M04XiaodouFarewellView(root.transform, true, _ => { });
                Canvas canvas = view.Dialogue.GetComponentInParent<Canvas>();

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(820f, 136f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));

                if (view.Pager.NextButton.gameObject.activeInHierarchy)
                {
                    AssertNativeShortPortraitControls(root, canvas, new[] { view.Pager.NextButton });
                    RpgFrameCapture.CaptureOverlayCanvasAt(
                        canvas, "m04-xiaodou-farewell-short-reading" + suffix, 320, 568);
                    view.Pager.FinishAll();
                }

                Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.True);
                AssertNativeShortPortraitControls(root, canvas, new[] { view.AdvanceButton });
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-xiaodou-farewell-short-advance" + suffix, 320, 568);

                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Encounter.Stage, Is.EqualTo(M04FarewellStage.ChoosingTrueLine));
                if (view.Pager.IsReading)
                    view.Pager.FinishAll();

                Button[] choices = { view.GetChoiceButton(0), view.GetChoiceButton(1) };
                foreach (var choice in choices)
                {
                    Assert.That(choice.gameObject.activeInHierarchy, Is.True, choice.name);
                    Assert.That(((RectTransform)choice.transform).sizeDelta.y, Is.EqualTo(132f), choice.name);
                }
                AssertNativeShortPortraitControls(root, canvas, choices);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "m04-xiaodou-farewell-short-choices" + suffix, 320, 568);

                // Switching 320x568 <-> 320x800 preserves finished pager state and tall-portrait metrics.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(820f, 136f)));
                Assert.That(((RectTransform)view.Pager.NextButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(200f, 136f)));

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(820f, 136f)));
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
            var probeObject = new GameObject("M04 Xiaodou 320x568 canvas raycast", typeof(Camera));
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
