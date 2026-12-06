using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatCriticalImpactStarburstOverhaulTests
    {
        [Test]
        public void ProceduralCritSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var star = RpgLiveCombatCriticalImpactStarburstOverhaul.GetOrCreateStarburstSprite();
                var ring = RpgLiveCombatCriticalImpactStarburstOverhaul.GetOrCreateRingSprite();
                var shard = RpgLiveCombatCriticalImpactStarburstOverhaul.GetOrCreateShardSprite();

                Assert.IsNotNull(star);
                Assert.IsNotNull(ring);
                Assert.IsNotNull(shard);

                Assert.AreEqual(FilterMode.Point, star.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, ring.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, shard.texture.filterMode);

                Assert.AreEqual(17, star.texture.width);
                Assert.AreEqual(17, star.texture.height);
                Assert.AreEqual(18, ring.texture.width);
                Assert.AreEqual(10, ring.texture.height);
                Assert.AreEqual(6, shard.texture.width);
                Assert.AreEqual(2, shard.texture.height);
            }
            finally
            {
                RpgLiveCombatCriticalImpactStarburstOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerCriticalImpact_AnimatesAndCompletesCleanly()
        {
            var go = new GameObject("TestCritStarburstOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatCriticalImpactStarburstOverhaul>();
                Assert.IsFalse(overhaul.IsBurstActive);

                overhaul.TriggerCriticalImpact(new Vector3(1.5f, -0.5f, 0f), isMagic: false, durationSeconds: 0.4f);
                Assert.IsTrue(overhaul.IsBurstActive);

                overhaul.AdvanceBurst(0.15f);
                Assert.IsTrue(overhaul.IsBurstActive);
                Assert.Greater(overhaul.BurstElapsed, 0.1f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(8, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.AdvanceBurst(0.30f);
                Assert.IsFalse(overhaul.IsBurstActive);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCriticalImpactStarburstOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
