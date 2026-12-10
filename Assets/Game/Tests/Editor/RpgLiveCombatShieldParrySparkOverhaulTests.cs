using NUnit.Framework;
using Rpg.Runtime;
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

        [Test]
        public void TriggerShieldBlock_SupportsThreeConcurrentBlocksWithoutInterruptingEarlierSparks()
        {
            var go = new GameObject("TestConcurrentGuardParryOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatShieldParrySparkOverhaul>();

                overhaul.TriggerShieldBlock(new Vector3(0f, 0f, 0f), isPerfectParry: false, durationSeconds: 0.4f);
                overhaul.AdvanceGuard(0.1f);
                overhaul.TriggerShieldBlock(new Vector3(1f, 0f, 0f), isPerfectParry: false, durationSeconds: 0.4f);
                overhaul.AdvanceGuard(0.1f);
                overhaul.TriggerShieldBlock(new Vector3(2f, 0f, 0f), isPerfectParry: true, durationSeconds: 0.4f);

                Assert.IsTrue(overhaul.IsGuardActive);
                Assert.AreEqual(3, overhaul.ActiveGuardCount);

                var crest0 = go.transform.Find("GuardShieldWardCrest")?.GetComponent<SpriteRenderer>();
                var crest1 = go.transform.Find("GuardShieldWardCrest_1")?.GetComponent<SpriteRenderer>();
                var crest2 = go.transform.Find("GuardShieldWardCrest_2")?.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(crest0);
                Assert.IsNotNull(crest1);
                Assert.IsNotNull(crest2);
                Assert.IsTrue(crest0.enabled);
                Assert.IsTrue(crest1.enabled);
                Assert.IsTrue(crest2.enabled);
                Assert.AreEqual(0f, crest0.transform.position.x, 0.07f);
                Assert.AreEqual(1f, crest1.transform.position.x, 0.07f);
                Assert.AreEqual(2f, crest2.transform.position.x, 0.07f);

                // First block finishes at 0.4s total while blocks 2 and 3 keep animating.
                overhaul.AdvanceGuard(0.25f);
                Assert.IsTrue(overhaul.IsGuardActive);
                Assert.AreEqual(2, overhaul.ActiveGuardCount);
                Assert.IsFalse(crest0.enabled);
                Assert.IsTrue(crest1.enabled);
                Assert.IsTrue(crest2.enabled);

                // Exceeding MaxConcurrentGuards recycles the oldest slot without growing the pool.
                for (int i = 0; i < RpgLiveCombatShieldParrySparkOverhaul.MaxConcurrentGuards + 2; i++)
                {
                    overhaul.TriggerShieldBlock(new Vector3(i, 0f, 0f), isPerfectParry: false, durationSeconds: 0.4f);
                }

                Assert.AreEqual(RpgLiveCombatShieldParrySparkOverhaul.MaxConcurrentGuards, overhaul.ActiveGuardCount);
                Assert.AreEqual(RpgLiveCombatShieldParrySparkOverhaul.MaxConcurrentGuards * 7,
                    go.GetComponentsInChildren<SpriteRenderer>(true).Length);

                var retained = new System.Collections.Generic.List<int>();
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.enabled && sr.name.StartsWith("GuardShieldWardCrest", System.StringComparison.Ordinal))
                        retained.Add(Mathf.RoundToInt(sr.transform.position.x));
                }
                var expected = new System.Collections.Generic.List<int>();
                for (int i = 2; i < RpgLiveCombatShieldParrySparkOverhaul.MaxConcurrentGuards + 2; i++)
                    expected.Add(i);
                CollectionAssert.AreEquivalent(expected, retained);

                overhaul.StopGuard();
                Assert.IsFalse(overhaul.IsGuardActive);
                Assert.AreEqual(0, overhaul.ActiveGuardCount);
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    Assert.IsFalse(sr.enabled);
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
