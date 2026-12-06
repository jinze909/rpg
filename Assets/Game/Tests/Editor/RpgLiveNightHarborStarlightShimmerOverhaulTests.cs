using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveNightHarborStarlightShimmerOverhaulTests
    {
        [Test]
        public void ProceduralNightSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var star = RpgLiveNightHarborStarlightShimmerOverhaul.GetOrCreateStarSprite();
                var moonbar = RpgLiveNightHarborStarlightShimmerOverhaul.GetOrCreateMoonbarSprite();

                Assert.IsNotNull(star);
                Assert.IsNotNull(moonbar);
                Assert.AreEqual(FilterMode.Point, star.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, moonbar.texture.filterMode);
                Assert.AreEqual(5, star.texture.width);
                Assert.AreEqual(5, star.texture.height);
                Assert.AreEqual(11, moonbar.texture.width);
                Assert.AreEqual(3, moonbar.texture.height);
            }
            finally
            {
                RpgLiveNightHarborStarlightShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void SetNightIntensity_ControlsStarsAndMoonbarsCleanly()
        {
            var go = new GameObject("TestNightStarlightOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveNightHarborStarlightShimmerOverhaul>();
                overhaul.EnsurePoolInitialized();
                Assert.AreEqual(8, overhaul.PooledStarCount);
                Assert.AreEqual(3, overhaul.PooledMoonbarCount);
                Assert.AreEqual(0f, overhaul.NightIntensity);

                overhaul.SetNightIntensity(0.9f);
                overhaul.AdvanceNightAtmosphere(0.4f, Vector3.zero, 8f, 5f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(11, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.SetNightIntensity(0f);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveNightHarborStarlightShimmerOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
