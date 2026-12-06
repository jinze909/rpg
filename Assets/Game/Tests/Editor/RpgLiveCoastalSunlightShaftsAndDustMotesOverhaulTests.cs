using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCoastalSunlightShaftsAndDustMotesOverhaulTests
    {
        [Test]
        public void ProceduralSunShaftAndMoteSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var shaft = RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul.GetOrCreateShaftSprite();
                var mote = RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul.GetOrCreateMoteSprite();

                Assert.IsNotNull(shaft);
                Assert.IsNotNull(mote);
                Assert.AreEqual(FilterMode.Point, shaft.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, mote.texture.filterMode);
                Assert.AreEqual(12, shaft.texture.width);
                Assert.AreEqual(28, shaft.texture.height);
                Assert.AreEqual(3, mote.texture.width);
                Assert.AreEqual(3, mote.texture.height);
            }
            finally
            {
                RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void SunlightFollowsTheVisibleDayTownAndClearsOnDuskOrCameraLoss()
        {
            var owner = new GameObject("Linchao sunlight owner");
            var root = new GameObject("Linchao sunlight pool");
            var trialMover = new GameObject("Unrelated trial movement");
            LinchaoSquareWorld town = null;
            try
            {
                trialMover.AddComponent<PartyMovement2D>();
                var fx = root.AddComponent<RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul>();
                var refresh = fx.GetType().GetMethod("RefreshFromVisibleTown",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);
                void Refresh() => refresh.Invoke(fx, new object[] { 0f });
                Refresh();
                Assert.That(fx.IsExplorationVisible, Is.False, "A trial mover does not supply daylight.");

                town = LinchaoSquareWorld.Attach(owner.transform, owner.transform);
                Assert.That(town, Is.Not.Null);
                var camera = town.WorldCamera;
                Vector3 previous = camera.transform.position;
                camera.transform.position = new Vector3(12f, 8f, previous.z);
                Refresh();
                Assert.That(fx.IsExplorationVisible, Is.True);
                var shaft = root.transform.Find("CoastalSunShaft_1");
                Assert.That(shaft, Is.Not.Null);
                Assert.That(shaft.GetComponent<SpriteRenderer>().enabled, Is.True);
                Assert.That(shaft.position.x, Is.EqualTo(12f).Within(0.6f),
                    "The middle shaft follows the stage camera, not Camera.main.");
                SoundwellSmokeHost.CaptureWorldWithCanvas(town, null, "m02-linchao-town-sunshafts-day",
                    960, 540, (width, height) => Refresh());

                town.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                Refresh();
                Assert.That(fx.IsExplorationVisible, Is.False);
                Assert.That(shaft.GetComponent<SpriteRenderer>().enabled, Is.False);
                SoundwellSmokeHost.CaptureWorldWithCanvas(town, null, "m02-linchao-town-sunshafts-dusk-control",
                    960, 540, (width, height) => Refresh());
                town.SetTimeOfDay(LinchaoTimeOfDay.Day);
                Refresh();
                Assert.That(fx.IsExplorationVisible, Is.True);
                camera.cullingMask = 0;
                Refresh();
                Assert.That(fx.IsExplorationVisible, Is.False);
            }
            finally
            {
                town?.Dispose();
                Object.DestroyImmediate(trialMover);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void AdvanceAtmosphere_RendersShaftsAndMotesAndHidesWhenPaused()
        {
            var go = new GameObject("TestSunShaftsOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul>();
                overhaul.EnsurePoolInitialized();
                Assert.AreEqual(3, overhaul.PooledShaftCount);
                Assert.AreEqual(6, overhaul.PooledMoteCount);

                overhaul.SetExplorationVisible(true);
                overhaul.AdvanceAtmosphere(0.5f, Vector3.zero, 8f, 5f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(9, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.SetExplorationVisible(false);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
