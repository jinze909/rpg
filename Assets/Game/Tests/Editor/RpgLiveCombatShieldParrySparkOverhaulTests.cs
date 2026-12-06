using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatShieldParrySparkOverhaulTests
    {
        [Test]
        public void ProceduralGuardSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var shield = RpgLiveCombatShieldParrySparkOverhaul.GetOrCreateShieldSprite();
                var hexRing = RpgLiveCombatShieldParrySparkOverhaul.GetOrCreateHexRingSprite();
                var ricochet = RpgLiveCombatShieldParrySparkOverhaul.GetOrCreateRicochetSprite();

                Assert.IsNotNull(shield);
                Assert.IsNotNull(hexRing);
                Assert.IsNotNull(ricochet);

                Assert.AreEqual(FilterMode.Point, shield.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, hexRing.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, ricochet.texture.filterMode);

                Assert.AreEqual(13, shield.texture.width);
                Assert.AreEqual(15, shield.texture.height);
                Assert.AreEqual(16, hexRing.texture.width);
                Assert.AreEqual(16, hexRing.texture.height);
                Assert.AreEqual(5, ricochet.texture.width);
                Assert.AreEqual(3, ricochet.texture.height);
            }
            finally
            {
                RpgLiveCombatShieldParrySparkOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerShieldBlockAndParry_AnimatesAndCompletesCleanly()
        {
            var go = new GameObject("TestGuardParryOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatShieldParrySparkOverhaul>();
                Assert.IsFalse(overhaul.IsGuardActive);

                overhaul.TriggerShieldBlock(new Vector3(0.5f, 1.0f, 0f), isPerfectParry: true, durationSeconds: 0.45f);
                Assert.IsTrue(overhaul.IsGuardActive);

                overhaul.AdvanceGuard(0.2f);
                Assert.IsTrue(overhaul.IsGuardActive);
                Assert.Greater(overhaul.GuardElapsed, 0.15f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(7, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.AdvanceGuard(0.3f);
                Assert.IsFalse(overhaul.IsGuardActive);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatShieldParrySparkOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
