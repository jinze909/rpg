using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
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

                _director.SetMoodOverride(WorldAtmosphereMood.WarmInterior);
                refresh.Invoke(_director, null);
                Assert.That(_director.CurrentMood, Is.EqualTo(WorldAtmosphereMood.WarmInterior));
                _director.SetMoodOverride(null);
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
        public void EnsureVisualsBuilt_CreatesPerimeterOnlyOverlayBelowHudWithReadableTextures()
        {
            _director.EnsureVisualsBuilt();

            Assert.That(_director.OverlayCanvas, Is.Not.Null);
            Assert.That(_director.OverlayCanvas.sortingOrder, Is.EqualTo(5));
            Assert.That(_director.OverlayCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.MistRibbonCount, Is.EqualTo(4));
            Assert.That(_director.AmbientMoteCount, Is.EqualTo(10));

            var graphics = _director.OverlayCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(16));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False, "Atmosphere graphics must never block UI raycasts.");
                RectTransform rect = graphics[i].rectTransform;
                float heightSpan = rect.anchorMax.y - rect.anchorMin.y;
                Assert.That(heightSpan, Is.LessThan(0.25f), "Atmosphere graphics must stay perimeter-scoped, never fullscreen.");
            }

            Assert.That(_director.HorizonTexture, Is.Not.Null);
            Assert.That(_director.BottomShadeTexture, Is.Not.Null);
            Assert.That(_director.MistTexture, Is.Not.Null);
            Assert.That(_director.MoteTexture, Is.Not.Null);

            // Top sky strip fades from opaque top edge to transparent bottom edge.
            Assert.That(_director.HorizonTexture.GetPixel(4, 31).a, Is.GreaterThan(0.95f));
            Assert.That(_director.HorizonTexture.GetPixel(4, 0).a, Is.LessThan(0.01f));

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

            _director.SetMoodOverride(WorldAtmosphereMood.WarmInterior);
            Assert.That(_director.MoodOverride, Is.EqualTo(WorldAtmosphereMood.WarmInterior));
            Assert.That(_director.CurrentMood, Is.EqualTo(WorldAtmosphereMood.WarmInterior));

            _director.SetMoodOverride(null);
            Assert.That(_director.MoodOverride, Is.Null);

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
            Assert.That(_director.HorizonTexture, Is.Null);
            Assert.That(_director.MistRibbonCount, Is.EqualTo(0));
            Assert.That(_director.AmbientMoteCount, Is.EqualTo(0));
        }

        [Test]
        public void AtmosphereOverlaysUseExpandFitReferenceArea()
        {
            _director.EnsureVisualsBuilt();
            CanvasScaler atmosphereScaler = _director.OverlayCanvas.GetComponent<CanvasScaler>();
            Assert.That(atmosphereScaler, Is.Not.Null);
            Assert.That(atmosphereScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(atmosphereScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            Assert.That(atmosphereScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));

            var weatherHost = new GameObject("CoastalWeatherScalerTestHost");
            var glintHost = new GameObject("HarborWaterGlintScalerTestHost");
            RpgCoastalWeatherFxDirector weather = null;
            RpgHarborWaterGlintDirector glint = null;
            try
            {
                weather = weatherHost.AddComponent<RpgCoastalWeatherFxDirector>();
                weather.SetWeatherMode(CoastalWeatherMode.HarborDrizzle);
                CanvasScaler weatherScaler = weather.WeatherCanvas.GetComponent<CanvasScaler>();
                Assert.That(weatherScaler, Is.Not.Null);
                Assert.That(weatherScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(weatherScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(weatherScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));

                glint = glintHost.AddComponent<RpgHarborWaterGlintDirector>();
                glint.SetGlintMood(WaterGlintMood.MoonlitTide);
                CanvasScaler glintScaler = glint.GlintCanvas.GetComponent<CanvasScaler>();
                Assert.That(glintScaler, Is.Not.Null);
                Assert.That(glintScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(glintScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(glintScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));
            }
            finally
            {
                if (weather != null) weather.CleanupVisuals();
                if (glint != null) glint.CleanupVisuals();
                UnityEngine.Object.DestroyImmediate(weatherHost);
                UnityEngine.Object.DestroyImmediate(glintHost);
            }
        }
    }
}
