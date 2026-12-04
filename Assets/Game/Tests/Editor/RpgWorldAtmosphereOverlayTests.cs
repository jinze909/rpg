using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorldAtmosphereOverlayTests
    {
        private GameObject _host;
        private RpgWorldAtmosphereOverlayDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("WorldAtmosphereOverlayTestHost");
            _director = _host.AddComponent<RpgWorldAtmosphereOverlayDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null)
            {
                _director.CleanupVisuals();
            }

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public void SceneContext_TracksLinchaoDayAndDuskAndHidesAfterWorldDisposal()
        {
            var owner = new GameObject("Linchao atmosphere context test");
            LinchaoSquareWorld world = null;
            try
            {
                var refresh = typeof(RpgWorldAtmosphereOverlayDirector).GetMethod("RefreshSceneContext",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);
                refresh.Invoke(_director, null);
                Assert.That(_director.IsActiveOverlay, Is.False);

                world = LinchaoSquareWorld.Attach(owner.transform, owner.transform);
                Assert.That(world, Is.Not.Null);
                refresh.Invoke(_director, null);
                Assert.That(_director.IsActiveOverlay, Is.True);
                Assert.That(_director.CurrentMood, Is.EqualTo(WorldAtmosphereMood.CoastalDay));

                world.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                refresh.Invoke(_director, null);
                Assert.That(_director.CurrentMood, Is.EqualTo(WorldAtmosphereMood.HarborNight));

                world.Dispose();
                refresh.Invoke(_director, null);
                Assert.That(_director.IsActiveOverlay, Is.False);
            }
            finally
            {
                world?.Dispose();
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void EnsureVisualsBuilt_CreatesNonBlockingOverlayBelowHudWithReadableTextures()
        {
            _director.EnsureVisualsBuilt();

            Assert.That(_director.OverlayCanvas, Is.Not.Null);
            Assert.That(_director.OverlayCanvas.sortingOrder, Is.EqualTo(40));
            Assert.That(_director.OverlayCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.MistRibbonCount, Is.EqualTo(4));
            Assert.That(_director.AmbientMoteCount, Is.EqualTo(10));

            var graphics = _director.OverlayCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(16));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False, "Atmosphere graphics must never block UI raycasts.");
            }

            Assert.That(_director.VignetteTexture, Is.Not.Null);
            Assert.That(_director.HorizonTexture, Is.Not.Null);
            Assert.That(_director.MistTexture, Is.Not.Null);
            Assert.That(_director.MoteTexture, Is.Not.Null);

            // Center of vignette must stay completely clear while corners carry edge shading.
            Color centerPixel = _director.VignetteTexture.GetPixel(64, 36);
            Color cornerPixel = _director.VignetteTexture.GetPixel(0, 0);
            Assert.That(centerPixel.a, Is.LessThan(0.01f));
            Assert.That(cornerPixel.a, Is.GreaterThan(0.5f));
            Assert.That(_director.HorizonTexture.GetPixel(0, 0).a, Is.LessThan(0.01f));
            Assert.That(_director.HorizonTexture.GetPixel(0, 63).a, Is.GreaterThan(0.99f));

            // Point-filtered 4x4 pixel mote must have transparent corner and solid center.
            Assert.That(_director.MoteTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.MoteTexture.GetPixel(0, 0).a, Is.EqualTo(0f));
            Assert.That(_director.MoteTexture.GetPixel(1, 1).a, Is.EqualTo(1f));
        }

        [Test]
        public void ApplyMoodAndStepEffects_SwitchPalettesAndAdvanceWithoutNaN()
        {
            _director.EnsureVisualsBuilt();

            Assert.That(
                RpgWorldAtmosphereOverlayDirector.ResolveMoodFromContext("LinchaoSquareWorld", "RpgStageWorld"),
                Is.EqualTo(WorldAtmosphereMood.CoastalDay));
            Assert.That(
                RpgWorldAtmosphereOverlayDirector.ResolveMoodFromContext("OldGuardCampWalk", "NightPier"),
                Is.EqualTo(WorldAtmosphereMood.HarborNight));
            Assert.That(
                RpgWorldAtmosphereOverlayDirector.ResolveMoodFromContext("LinchaoTavernHall", "Indoor"),
                Is.EqualTo(WorldAtmosphereMood.WarmInterior));

            _director.ApplyMood(WorldAtmosphereMood.HarborNight);
            Assert.That(_director.CurrentMood, Is.EqualTo(WorldAtmosphereMood.HarborNight));

            for (int step = 0; step < 30; step++)
            {
                _director.StepEffects(0.1f);
            }

            var rects = _director.OverlayCanvas.GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < rects.Length; i++)
            {
                Assert.That(float.IsNaN(rects[i].anchorMin.x), Is.False);
                Assert.That(float.IsNaN(rects[i].anchorMin.y), Is.False);
                Assert.That(float.IsNaN(rects[i].anchorMax.x), Is.False);
                Assert.That(float.IsNaN(rects[i].anchorMax.y), Is.False);
            }

            _director.CleanupVisuals();
            Assert.That(_director.OverlayCanvas, Is.Null);
            Assert.That(_director.VignetteTexture, Is.Null);
            Assert.That(_director.MistRibbonCount, Is.EqualTo(0));
            Assert.That(_director.AmbientMoteCount, Is.EqualTo(0));
        }
    }
}
