using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCoastalWeatherFxTests
    {
        private GameObject _host;
        private RpgCoastalWeatherFxDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("CoastalWeatherFxTestHost");
            _director = _host.AddComponent<RpgCoastalWeatherFxDirector>();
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
        public void SceneRefresh_ShowsWeatherOnlyWhileLinchaoIsPresent()
        {
            var owner = new GameObject("Linchao weather test");
            LinchaoSquareWorld world = null;
            try
            {
                var refresh = typeof(RpgCoastalWeatherFxDirector).GetMethod("RefreshSceneWeather",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);
                _director.SetModeOverride(CoastalWeatherMode.HarborDrizzle);
                Assert.That(_director.IsWeatherVisible, Is.False,
                    "An override must not start weather on the title screen.");
                _director.SetModeOverride(null);

                world = LinchaoSquareWorld.Attach(owner.transform, owner.transform);
                Assert.That(world, Is.Not.Null);
                refresh.Invoke(_director, null);
                Assert.That(_director.CurrentMode, Is.EqualTo(CoastalWeatherMode.CoastalSpray));
                Assert.That(_director.IsWeatherVisible, Is.True);

                world.Dispose();
                refresh.Invoke(_director, null);
                Assert.That(_director.IsWeatherVisible, Is.False);
            }
            finally
            {
                world?.Dispose();
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void ResolveWeatherFromScene_SelectsDrizzleSprayOrClearCorrectly()
        {
            Assert.That(
                RpgCoastalWeatherFxDirector.ResolveWeatherFromScene("LinchaoTavernHall", "Indoor"),
                Is.EqualTo(CoastalWeatherMode.Clear));
            Assert.That(
                RpgCoastalWeatherFxDirector.ResolveWeatherFromScene("LinchaoSquareWorld", "RpgStageWorld"),
                Is.EqualTo(CoastalWeatherMode.CoastalSpray));
            Assert.That(
                RpgCoastalWeatherFxDirector.ResolveWeatherFromScene("OldGuardCampWalk", "NightBridge"),
                Is.EqualTo(CoastalWeatherMode.HarborDrizzle));
        }

        [Test]
        public void SetWeatherModeAndStep_CreatesNonBlockingPointFilteredFxAndCleansUp()
        {
            _director.SetWeatherMode(CoastalWeatherMode.HarborDrizzle);

            Assert.That(_director.WeatherCanvas, Is.Not.Null);
            Assert.That(_director.WeatherCanvas.sortingOrder, Is.EqualTo(44));
            Assert.That(_director.WeatherCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsWeatherVisible, Is.True);
            Assert.That(_director.StreakPoolCount, Is.EqualTo(14));
            Assert.That(_director.RipplePoolCount, Is.EqualTo(6));

            var graphics = _director.WeatherCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(20));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Assert.That(_director.StreakTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.StreakTexture.GetPixel(0, 7).a, Is.GreaterThan(0.9f));
            Assert.That(_director.RippleTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.RippleTexture.GetPixel(5, 3).a, Is.EqualTo(0f));

            for (int step = 0; step < 25; step++)
            {
                _director.StepWeather(0.05f);
            }

            _director.SetWeatherMode(CoastalWeatherMode.Clear);
            Assert.That(_director.IsWeatherVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.WeatherCanvas, Is.Null);
            Assert.That(_director.StreakTexture, Is.Null);
            Assert.That(_director.RippleTexture, Is.Null);
        }
    }
}
