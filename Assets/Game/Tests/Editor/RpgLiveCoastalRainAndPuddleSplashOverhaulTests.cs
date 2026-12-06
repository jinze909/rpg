using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCoastalRainAndPuddleSplashOverhaulTests
    {
        [Test]
        public void ProceduralRainSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var streak = RpgLiveCoastalRainAndPuddleSplashOverhaul.GetOrCreateStreakSprite();
                var splash = RpgLiveCoastalRainAndPuddleSplashOverhaul.GetOrCreateSplashSprite();

                Assert.IsNotNull(streak);
                Assert.IsNotNull(splash);
                Assert.AreEqual(FilterMode.Point, streak.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, splash.texture.filterMode);
                Assert.AreEqual(3, streak.texture.width);
                Assert.AreEqual(9, streak.texture.height);
                Assert.AreEqual(7, splash.texture.width);
                Assert.AreEqual(3, splash.texture.height);
            }
            finally
            {
                RpgLiveCoastalRainAndPuddleSplashOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void SetRainIntensity_ControlsPooledVisibilityCleanly()
        {
            var go = new GameObject("TestCoastalRainOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCoastalRainAndPuddleSplashOverhaul>();
                overhaul.EnsurePoolInitialized();
                Assert.AreEqual(14, overhaul.PooledStreakCount);
                Assert.AreEqual(6, overhaul.PooledSplashCount);
                Assert.AreEqual(0f, overhaul.RainIntensity);

                overhaul.SetRainIntensity(0.8f);
                overhaul.AdvanceRain(0.3f, Vector3.zero, 8f, 5f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(20, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.SetRainIntensity(0f);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCoastalRainAndPuddleSplashOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
