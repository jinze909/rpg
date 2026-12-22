using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M08NightTownCardViewShortPortraitTests
    {
        [Test]
        public void ShortPortraitKeepsNightTownCardContinueAt44PxFloorInChinese()
        {
            AssertShortPortraitCard(RpgUiLocalization.Chinese, "-zh");
        }

        [Test]
        public void ShortPortraitKeepsNightTownCardContinueAt44PxFloorInEnglish()
        {
            AssertShortPortraitCard(RpgUiLocalization.English, "-en");
        }

        private static void AssertShortPortraitCard(string language, string suffix)
        {
            var root = new GameObject("M08 night town card short portrait" + suffix);
            string savedLanguage = RpgUiLocalization.Language;
            M08NightTownCardView restCard = null;
            M08NightTownCardView refusalCard = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);

                int restCalls = 0;
                restCard = new M08NightTownCardView(
                    root.transform,
                    M08LinchaoNightTown.RestHeadingKey,
                    M08LinchaoNightTown.RestBodyKey,
                    () => restCalls++);
                restCard.LayoutForViewportAspect(320f / 568f);
                Assert.That(((RectTransform)restCard.ContinueButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(842f, 136f)));
                AssertNativeShortPortraitCard(root, restCard);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    restCard.Canvas, "m08-night-card-short-rest" + suffix, 320, 568);

                // Switching 320x568 <-> 320x800 restores tall-portrait height and returns to 136f.
                restCard.LayoutForViewportAspect(320f / 800f);
                Assert.That(((RectTransform)restCard.ContinueButton.transform).sizeDelta.y, Is.EqualTo(72f));
                restCard.LayoutForViewportAspect(320f / 568f);
                Assert.That(((RectTransform)restCard.ContinueButton.transform).sizeDelta.y, Is.EqualTo(136f));

                restCard.ContinueButton.onClick.Invoke();
                Assert.That(restCalls, Is.EqualTo(1));
                restCard.Dispose();
                restCard = null;

                int refusalCalls = 0;
                refusalCard = new M08NightTownCardView(
                    root.transform,
                    null,
                    M08LinchaoNightTown.RefusalBodyKey,
                    () => refusalCalls++);
                refusalCard.LayoutForViewportAspect(320f / 568f);
                Assert.That(((RectTransform)refusalCard.ContinueButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(842f, 136f)));
                AssertNativeShortPortraitCard(root, refusalCard);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    refusalCard.Canvas, "m08-night-card-short-refusal" + suffix, 320, 568);

                refusalCard.ContinueButton.onClick.Invoke();
                Assert.That(refusalCalls, Is.EqualTo(1));
            }
            finally
            {
                restCard?.Dispose();
                refusalCard?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeShortPortraitCard(GameObject root, M08NightTownCardView view)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            Canvas canvas = view.Canvas;
            var eventSystem = EventSystem.current ?? root.AddComponent<EventSystem>();
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M08 night card 320x568 raycast", typeof(Camera));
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
                ((RectTransform)view.ContinueButton.transform).GetWorldCorners(corners);
                Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 568f &&
                    high.x - low.x >= 43.5f && high.y - low.y >= 43.5f,
                    Is.True, "Continue button must fit 320x568 and reach 44 px touch target floor.");

                var hits = new List<RaycastResult>();
                var data = new PointerEventData(eventSystem)
                    { button = PointerEventData.InputButton.Left };
                foreach (float y in new[] { low.y + 1f, high.y - 1f })
                {
                    data.position = new Vector2((low.x + high.x) * 0.5f, y);
                    hits.Clear();
                    raycaster.Raycast(data, hits);
                    Assert.That(hits, Is.Not.Empty, "Continue at y=" + y);
                    GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                    Assert.That(handler, Is.SameAs(view.ContinueButton.gameObject), "Continue at y=" + y);
                }

                // Body text must render completely without vertical clipping.
                var actual = view.Body.cachedTextGenerator;
                var settings = view.Body.GetGenerationSettings(view.Body.rectTransform.rect.size);
                settings.resizeTextForBestFit = false;
                settings.fontSize = view.Body.fontSize;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                using (var unclipped = new TextGenerator())
                {
                    Assert.That(unclipped.Populate(view.Body.text, settings), Is.True);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0));
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        "Body text must not clip at 320x568.");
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
