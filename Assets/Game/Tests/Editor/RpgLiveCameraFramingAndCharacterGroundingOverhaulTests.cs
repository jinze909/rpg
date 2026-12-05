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

        [Test]
        public void WheelOwnershipDistinguishesGraphicHitsFromWorldHits()
        {
            var world = new GameObject("Wheel world raycaster", typeof(Camera), typeof(Physics2DRaycaster));
            var ui = new GameObject("Wheel UI raycaster", typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                var method = typeof(RpgLiveCameraFramingAndCharacterGroundingOverhaul).GetMethod(
                    "HasUiGraphicHit",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                Assert.That(method, Is.Not.Null);
                var hits = new System.Collections.Generic.List<RaycastResult>();
                Assert.That(method.Invoke(null, new object[] { hits }), Is.False);
                hits.Add(new RaycastResult { module = world.GetComponent<Physics2DRaycaster>() });
                Assert.That(method.Invoke(null, new object[] { hits }), Is.False);
                hits.Add(new RaycastResult { module = ui.GetComponent<GraphicRaycaster>() });
                Assert.That(method.Invoke(null, new object[] { hits }), Is.True);
                hits.RemoveAt(1);
                Assert.That(method.Invoke(null, new object[] { hits }), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(ui);
                Object.DestroyImmediate(world);
            }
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

        [Test]
        public void DesktopFramingReusesTopologyBetweenFramesAndRefreshesAfterCameraChanges()
        {
            var host = new GameObject("Desktop camera cache");
            host.SetActive(false);
            var first = new GameObject("First camera", typeof(Camera));
            var second = new GameObject("Replacement camera", typeof(Camera));
            try
            {
                var framing = host.AddComponent<RpgLiveCameraFramingAndCharacterGroundingOverhaul>();
                var firstCamera = first.GetComponent<Camera>();
                firstCamera.orthographic = true;
                var replacement = second.GetComponent<Camera>();
                replacement.orthographic = true;
                var type = framing.GetType();
                const System.Reflection.BindingFlags instance = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var apply = type.GetMethod("ApplyLiveDesktopFraming", instance);
                var field = type.GetField("desktopVirtualCameras", instance);
                Assert.That(apply, Is.Not.Null);
                Assert.That(field, Is.Not.Null);

                apply.Invoke(framing, new object[] { firstCamera, 1280, 720, 1f });
                var initial = field.GetValue(framing);
                Assert.That(initial, Is.Not.Null);
                // Zoom/lens changes are not blocked by a still-valid topology.
                firstCamera.orthographicSize = 1f;
                apply.Invoke(framing, new object[] { firstCamera, 1280, 720, 1.01f });
                Assert.That(field.GetValue(framing), Is.SameAs(initial));
                Assert.That(firstCamera.orthographicSize, Is.EqualTo(240f / (2f * SoundwellCameraRig.PixelsPerUnit)));

                apply.Invoke(framing, new object[] { replacement, 1280, 720, 1.02f });
                Assert.That(field.GetValue(framing), Is.Not.Null);
                var refreshed = field.GetValue(framing);
                apply.Invoke(framing, new object[] { replacement, 1280, 720, 1.03f });
                Assert.That(field.GetValue(framing), Is.SameAs(refreshed));
                apply.Invoke(framing, new object[] { replacement, 320, 800, 1.04f });
                Assert.That(field.GetValue(framing), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(second);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(host);
            }
        }
    }
}
