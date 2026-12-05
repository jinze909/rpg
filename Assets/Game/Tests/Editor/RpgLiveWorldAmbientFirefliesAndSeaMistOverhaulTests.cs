using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveWorldAmbientFirefliesAndSeaMistOverhaulTests
    {
        [Test]
        public void StartsHidden_AndCreatesPointFilteredWorldSpacePool()
        {
            var hostGo = new GameObject("AmbientPoolTestHost");
            try
            {
                var overhaul = hostGo.AddComponent<RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul>();
                overhaul.EnsurePool();

                Assert.That(overhaul.IsActive, Is.False);
                Transform pool = hostGo.transform.Find("RpgLiveWorldAmbientPool");
                Assert.That(pool, Is.Not.Null);

                SpriteRenderer[] renderers = pool.GetComponentsInChildren<SpriteRenderer>(true);
                int expected = RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul.FireflyCount
                               + RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul.MistWispCount;
                Assert.That(renderers.Length, Is.EqualTo(expected));
                foreach (SpriteRenderer sr in renderers)
                    Assert.That(sr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            }
            finally
            {
                Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void StepSimulation_MovesFirefliesAndDriftsSeaMistAroundCameraCenter()
        {
            var hostGo = new GameObject("AmbientMotionTestHost");
            try
            {
                var overhaul = hostGo.AddComponent<RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul>();
                overhaul.SetActiveState(true, RpgLiveWorldAtmosphereBiome.HarborFireflyMist);
                overhaul.StepSimulation(0f, new Vector2(10f, 5f));

                Transform pool = hostGo.transform.Find("RpgLiveWorldAmbientPool");
                Transform fly0 = pool.Find("AmbientFirefly_0");
                Transform mist0 = pool.Find("AmbientSeaMist_0");

                Vector3 flyStart = fly0.position;
                float mistStartX = mist0.position.x;

                overhaul.StepSimulation(0.8f, new Vector2(10f, 5f));
                Assert.That(Vector3.Distance(fly0.position, flyStart), Is.GreaterThan(0.1f));
                Assert.That(mist0.position.x, Is.Not.EqualTo(mistStartX));
            }
            finally
            {
                Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void SetActiveState_TogglesVisibilityAndSupportsAllBiomes()
        {
            var hostGo = new GameObject("AmbientBiomeTestHost");
            try
            {
                var overhaul = hostGo.AddComponent<RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul>();
                overhaul.SetActiveState(true, RpgLiveWorldAtmosphereBiome.MineAmberMotes);
                Assert.That(overhaul.IsActive, Is.True);
                Assert.That(overhaul.ActiveBiome, Is.EqualTo(RpgLiveWorldAtmosphereBiome.MineAmberMotes));

                overhaul.SetActiveState(false, RpgLiveWorldAtmosphereBiome.LinchaoEveningGlow);
                Assert.That(overhaul.IsActive, Is.False);
                Assert.That(overhaul.ActiveBiome, Is.EqualTo(RpgLiveWorldAtmosphereBiome.LinchaoEveningGlow));
            }
            finally
            {
                Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void ActualLinchaoWorldShowsMotesOnlyAfterDuskAndReleasesItsCameraOnDispose()
        {
            var root = new GameObject("Linchao atmospheric integration");
            var host = new GameObject("Linchao atmosphere host");
            LinchaoSquareWorld town = null;
            try
            {
                town = LinchaoSquareWorld.Attach(root.transform, root.transform);
                Assert.That(town, Is.Not.Null);
                town.WorldCamera.depth = 90f;
                Assert.That(RpgStageWorld.FindVisibleWorld(), Is.SameAs(town));
                var ambient = host.AddComponent<RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul>();
                var refresh = typeof(RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul)
                    .GetMethod("RefreshActivation", BindingFlags.Instance | BindingFlags.NonPublic);
                var owner = typeof(RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul)
                    .GetField("townStage", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);
                Assert.That(owner, Is.Not.Null);
                refresh.Invoke(ambient, null);
                Assert.That(town.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(ambient.IsActive, Is.False);

                town.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                refresh.Invoke(ambient, null);
                Assert.That(ambient.IsActive, Is.True);
                Assert.That(ambient.ActiveBiome, Is.EqualTo(RpgLiveWorldAtmosphereBiome.LinchaoEveningGlow));
                town.SetTimeOfDay(LinchaoTimeOfDay.Night);
                refresh.Invoke(ambient, null);
                Assert.That(ambient.IsActive, Is.True);
                town.SetTimeOfDay(LinchaoTimeOfDay.Day);
                refresh.Invoke(ambient, null);
                Assert.That(ambient.IsActive, Is.False);
                Assert.That(owner.GetValue(ambient), Is.SameAs(town));

                town.Dispose();
                var nextTown = RpgStageWorld.FindVisibleWorld() as LinchaoSquareWorld;
                Assert.That(nextTown, Is.Not.SameAs(town));
                bool fallbackParty = Object.FindFirstObjectByType<PartyMovement2D>() != null;
                refresh.Invoke(ambient, null);
                Assert.That(owner.GetValue(ambient), Is.EqualTo(nextTown));
                Assert.That(ambient.IsActive, Is.EqualTo(nextTown != null
                    ? nextTown.TimeOfDay != LinchaoTimeOfDay.Day
                    : fallbackParty));
                if (nextTown == null)
                {
                    var fallbackBiome = RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul.ResolveBiome(
                        SceneManager.GetActiveScene().name);
                    Assert.That(ambient.ActiveBiome, Is.EqualTo(fallbackBiome));
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                town?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ResolveBiome_MapsRegionSceneNamesDeterministically()
        {
            Assert.That(RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul.ResolveBiome("M06MineCamp"),
                Is.EqualTo(RpgLiveWorldAtmosphereBiome.MineAmberMotes));
            Assert.That(RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul.ResolveBiome("LinchaoMemorialSquare"),
                Is.EqualTo(RpgLiveWorldAtmosphereBiome.LinchaoEveningGlow));
            Assert.That(RpgLiveWorldAmbientFirefliesAndSeaMistOverhaul.ResolveBiome("SoundwellHarbor"),
                Is.EqualTo(RpgLiveWorldAtmosphereBiome.HarborFireflyMist));
        }
    }
}
