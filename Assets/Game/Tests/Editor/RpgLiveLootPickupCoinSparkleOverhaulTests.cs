using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveLootPickupCoinSparkleOverhaulTests
    {
        [Test]
        public void ProceduralLootSprites_UsePointFilteringAndCleanUp()
        {
            try
            {
                var coin = RpgLiveLootPickupCoinSparkleOverhaul.GetOrCreateCoinSprite();
                var glint = RpgLiveLootPickupCoinSparkleOverhaul.GetOrCreateGlintSprite();

                Assert.IsNotNull(coin);
                Assert.IsNotNull(glint);
                Assert.AreEqual(FilterMode.Point, coin.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, glint.texture.filterMode);
                Assert.AreEqual(9, coin.texture.width);
                Assert.AreEqual(9, coin.texture.height);
                Assert.AreEqual(5, glint.texture.width);
                Assert.AreEqual(5, glint.texture.height);
            }
            finally
            {
                RpgLiveLootPickupCoinSparkleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerLootPickup_AnimatesCoinSpinAndCompletesCleanly()
        {
            var go = new GameObject("TestLootPickupOverhaul");
            try
            {
                var overhaul = go.AddComponent<RpgLiveLootPickupCoinSparkleOverhaul>();
                Assert.IsFalse(overhaul.IsPickupActive);

                overhaul.TriggerLootPickup(new Vector3(1f, 2f, 0f), RpgLiveLootPickupCoinSparkleOverhaul.LootVisualKind.GoldRelic, 0.8f);
                Assert.IsTrue(overhaul.IsPickupActive);
                Assert.AreEqual(RpgLiveLootPickupCoinSparkleOverhaul.LootVisualKind.GoldRelic, overhaul.ActiveKind);

                overhaul.AdvancePickup(0.3f);
                Assert.IsTrue(overhaul.IsPickupActive);
                Assert.Greater(overhaul.PickupElapsed, 0.25f);

                var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.AreEqual(5, renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsTrue(renderers[i].enabled);
                }

                overhaul.AdvancePickup(0.6f);
                Assert.IsFalse(overhaul.IsPickupActive);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.IsFalse(renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveLootPickupCoinSparkleOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
