using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The stand-in global light that fills the moment between two story
    /// places must not keep the next place from having its own dusk or night.
    /// </summary>
    public sealed class StageWorldOwnLightTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp()
        {
            RpgLiveWorldStreetlampLight2DOverhaul.RetireAmbientStandIns(false);
            root = new GameObject("Own light test root");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                Object.DestroyImmediate(root);
            RpgLiveWorldStreetlampLight2DOverhaul.RetireAmbientStandIns(false);
        }

        [Test]
        public void ATownOpenedAfterTheStandInStillTurnsToNight()
        {
            RpgLiveWorldStreetlampLight2DOverhaul.EnsureGlobalAmbientLight();
            Assert.That(StandIns(), Is.EqualTo(1), "Nothing else lights the scene yet.");

            LinchaoTownWalk walk = LinchaoTownWalk.BeginAtSpots(root.transform, "Own light town",
                M08LinchaoNightTown.QuayStepsMarker, Vector2Int.zero, string.Empty, string.Empty);
            Assert.That(walk, Is.Not.Null);
            try
            {
                LinchaoSquareWorld town = walk.World;
                Assert.That(StandIns(), Is.Zero);
                Assert.That(town.GlobalLight, Is.Not.Null, "The town has its own sky light.");
                town.SetTimeOfDay(LinchaoTimeOfDay.Night);
                Assert.That(town.GlobalLight.intensity,
                    Is.EqualTo(LinchaoSquareWorld.LightIntensityAt(LinchaoTimeOfDay.Night)).Within(0.001f));
                Assert.That(Globals(), Is.EqualTo(1));

                RpgLiveWorldStreetlampLight2DOverhaul.EnsureGlobalAmbientLight();
                Assert.That(StandIns(), Is.Zero, "The town is lit, so no stand-in comes back.");
            }
            finally
            {
                walk.Release();
            }
        }

        [Test]
        public void TheStandInStaysOnlyWhileNothingElseLightsTheScene()
        {
            RpgLiveWorldStreetlampLight2DOverhaul.EnsureGlobalAmbientLight();
            RpgLiveWorldStreetlampLight2DOverhaul.RetireAmbientStandIns(true);
            Assert.That(StandIns(), Is.EqualTo(1));
        }

        private static int Globals() => Object.FindObjectsByType<Light2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Count(light => light.isActiveAndEnabled && light.lightType == Light2D.LightType.Global);

        private static int StandIns() => Object.FindObjectsByType<Light2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Count(light => light.name == RpgLiveWorldStreetlampLight2DOverhaul.GlobalAmbientName);
    }
}
