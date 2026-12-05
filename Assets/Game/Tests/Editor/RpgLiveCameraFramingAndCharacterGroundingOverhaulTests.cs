using System.Collections;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCameraFramingAndCharacterGroundingOverhaulTests
    {
        [Test]
        public void LiveZoomDoesNotConsumeMenuInput()
        {
            AssertOwnership(true, false, false, false);
        }

        [Test]
        public void LiveZoomDoesNotConsumeTextEditingInput()
        {
            AssertOwnership(false, true, false, false);
        }

        [Test]
        public void LiveZoomDoesNotConsumeUiScroll()
        {
            AssertOwnership(false, false, true, false);
        }

        [Test]
        public void LiveZoomConsumesWorldInput()
        {
            AssertOwnership(false, false, false, true);
        }

        [UnityTest]
        public IEnumerator WheelOwnershipUsesARealPlayModeCanvasAndIgnoresDecorativeGraphics()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            var input = new GameObject("Wheel Test Events", typeof(EventSystem));
            var cameraOwner = new GameObject("Wheel Test Camera Owner", typeof(Camera));
            var camera = cameraOwner.GetComponent<Camera>();
            var target = new RenderTexture(320, 240, 0);
            var framingOwner = new GameObject("Wheel Test Framing Owner");
            var canvasObject = new GameObject("Wheel Test Canvas", typeof(Canvas), typeof(GraphicRaycaster));
            var graphic = new GameObject("Wheel Destination", typeof(RectTransform), typeof(Image));
            try
            {
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.orthographic = true;
                camera.targetTexture = target;
                target.Create();
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                var rect = graphic.GetComponent<RectTransform>();
                rect.SetParent(canvasObject.transform, false);
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = rect.anchorMin;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = Vector2.one * 40f;
                yield return null;
                Canvas.ForceUpdateCanvases();

                framingOwner.SetActive(false);
                var framing = framingOwner.AddComponent<RpgLiveCameraFramingAndCharacterGroundingOverhaul>();
                var method = typeof(RpgLiveCameraFramingAndCharacterGroundingOverhaul).GetMethod(
                    "HasGraphicUnderWheel",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(method, Is.Not.Null);
                EventSystem events = input.GetComponent<EventSystem>();
                Vector2 center = RectTransformUtility.WorldToScreenPoint(camera, rect.position);
                var fixtureHits = new System.Collections.Generic.List<RaycastResult>();
                events.RaycastAll(new PointerEventData(events) { position = center }, fixtureHits);
                Assert.That(fixtureHits.Exists(hit => hit.gameObject == graphic), Is.True,
                    "The live canvas itself must register its target before testing the zoom policy.");
                Assert.That(method.Invoke(framing, new object[] { events, center }), Is.True);
                Assert.That(method.Invoke(framing, new object[] { events, new Vector2(8f, 8f) }), Is.False);
                graphic.GetComponent<Image>().raycastTarget = false;
                Assert.That(method.Invoke(framing, new object[] { events, center }), Is.False);
            }
            finally
            {
                camera.targetTexture = null;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(canvasObject);
                Object.Destroy(framingOwner);
                Object.Destroy(cameraOwner);
                Object.Destroy(input);
            }

            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator LeavePlayModeAfterWheelTestFailure()
        {
            if (Application.isPlaying)
                yield return new ExitPlayMode();
        }

        private static void AssertOwnership(bool menu, bool editing, bool ui, bool expected)
        {
            var method = typeof(RpgLiveCameraFramingAndCharacterGroundingOverhaul).GetMethod(
                "CanConsumeZoomGesture",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.Invoke(null, new object[] { menu, editing, ui }), Is.EqualTo(expected));
        }

        [Test]
        public void ComputeComfortableLogicalSize_PullsBackOnDesktopWidescreen_AndSkipsCompactPortrait()
        {
            Vector2Int fhd = RpgLiveCameraFramingAndCharacterGroundingOverhaul.ComputeComfortableLogicalSize(1920, 1080, 1.0f);
            Assert.That(fhd.x, Is.EqualTo(480));
            Assert.That(fhd.y, Is.EqualTo(270));

            Vector2Int hd = RpgLiveCameraFramingAndCharacterGroundingOverhaul.ComputeComfortableLogicalSize(1280, 720, 1.0f);
            Assert.That(hd.x, Is.GreaterThanOrEqualTo(420));
            Assert.That(hd.y, Is.EqualTo(240));

            // Portrait 320x800 and 960x540 smoke viewports must remain untouched.
            Assert.That(RpgLiveCameraFramingAndCharacterGroundingOverhaul.ComputeComfortableLogicalSize(320, 800, 1.0f), Is.EqualTo(Vector2Int.zero));
            Assert.That(RpgLiveCameraFramingAndCharacterGroundingOverhaul.ComputeComfortableLogicalSize(960, 540, 1.0f), Is.EqualTo(Vector2Int.zero));
        }

        [Test]
        public void ComputeComfortableLogicalSize_RespondsToPlayerZoomAndClampsSafely()
        {
            Vector2Int closer = RpgLiveCameraFramingAndCharacterGroundingOverhaul.ComputeComfortableLogicalSize(1920, 1080, 0.80f);
            Vector2Int neutral = RpgLiveCameraFramingAndCharacterGroundingOverhaul.ComputeComfortableLogicalSize(1920, 1080, 1.00f);
            Vector2Int wider = RpgLiveCameraFramingAndCharacterGroundingOverhaul.ComputeComfortableLogicalSize(1920, 1080, 1.35f);

            Assert.That(closer.y, Is.LessThan(neutral.y));
            Assert.That(wider.y, Is.GreaterThan(neutral.y));
            Assert.That(closer.x % 2, Is.EqualTo(0));
            Assert.That(wider.y % 2, Is.EqualTo(0));
        }

        [Test]
        public void ApplyDesktopFraming_UpdatesPixelPerfectCameraAndOrthographicSize()
        {
            var camGo = new GameObject("FramingTestCamera", typeof(Camera), typeof(PixelPerfectCamera));
            try
            {
                var cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.625f;

                var ppc = camGo.GetComponent<PixelPerfectCamera>();
                ppc.assetsPPU = 16;
                ppc.refResolutionX = 320;
                ppc.refResolutionY = 180;

                bool applied = RpgLiveCameraFramingAndCharacterGroundingOverhaul.ApplyDesktopFraming(cam, 1920, 1080, 1.0f);
                Assert.That(applied, Is.True);
                Assert.That(ppc.refResolutionX, Is.EqualTo(480));
                Assert.That(ppc.refResolutionY, Is.EqualTo(270));
                Assert.That(cam.orthographicSize, Is.EqualTo(270f / 32f).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void AttachContactShadow_CreatesPointFilteredShadowUnderFeet_AndIsIdempotent()
        {
            var actorGo = new GameObject("TestHeroActor", typeof(SpriteRenderer));
            Texture2D tex = new Texture2D(16, 24, TextureFormat.RGBA32, false);
            Sprite heroSprite = Sprite.Create(tex, new Rect(0, 0, 16, 24), new Vector2(0.5f, 0.5f), 16f);
            try
            {
                var sr = actorGo.GetComponent<SpriteRenderer>();
                sr.sprite = heroSprite;
                sr.sortingOrder = 10;

                bool attached = RpgLiveCameraFramingAndCharacterGroundingOverhaul.AttachContactShadow(sr);
                Assert.That(attached, Is.True);

                Transform shadowTf = actorGo.transform.Find(RpgLiveCameraFramingAndCharacterGroundingOverhaul.ContactShadowName);
                Assert.That(shadowTf, Is.Not.Null);

                var shadowSr = shadowTf.GetComponent<SpriteRenderer>();
                Assert.That(shadowSr, Is.Not.Null);
                Assert.That(shadowSr.sprite, Is.Not.Null);
                Assert.That(shadowSr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(shadowSr.sortingOrder, Is.EqualTo(9));
                Assert.That(shadowTf.localPosition.y, Is.LessThan(0f));

                // Second call must be idempotent.
                Assert.That(RpgLiveCameraFramingAndCharacterGroundingOverhaul.AttachContactShadow(sr), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(actorGo);
                Object.DestroyImmediate(heroSprite);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
