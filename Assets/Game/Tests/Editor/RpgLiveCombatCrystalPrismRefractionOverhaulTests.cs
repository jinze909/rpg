using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatCrystalPrismRefractionOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeTrigger()
        {
            var go = new GameObject("CrystalPrismTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatCrystalPrismRefractionOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(0f, overhaul.ElapsedSeconds);
                Assert.AreEqual(0f, overhaul.ActiveDurationSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCrystalPrismRefractionOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerPrismSlash_ActivatesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("CrystalPrismTest_Trigger");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatCrystalPrismRefractionOverhaul>();
                overhaul.TriggerPrismSlash(new Vector3(0.73f, -1.29f, 0f), 1f, 0.56f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.ArcRenderer);
                Assert.IsTrue(overhaul.ArcRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.ArcRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.ArcRenderer.transform.position);

                Assert.IsNotNull(overhaul.FlashRenderer);
                Assert.IsTrue(overhaul.FlashRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.FlashRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.FlashRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatCrystalPrismRefractionOverhaul.PrismShardCount, overhaul.PrismShardRendererCount);
                for (int i = 0; i < overhaul.PrismShardRendererCount; i++)
                {
                    var shard = overhaul.GetPrismShardRenderer(i);
                    Assert.IsNotNull(shard);
                    Assert.IsTrue(shard.enabled);
                    Assert.AreEqual(FilterMode.Point, shard.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(shard.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCrystalPrismRefractionOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEffect_ProgressesShardsAndReturnsDormantOnExpiry()
        {
            var go = new GameObject("CrystalPrismTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatCrystalPrismRefractionOverhaul>();
                overhaul.TriggerPrismSlash(new Vector3(1.5f, 0.5f, 0f), 1f, 0.50f);

                Vector3 initialArcPos = overhaul.ArcRenderer.transform.position;
                Vector3 initialShardPos = overhaul.GetPrismShardRenderer(2).transform.position;

                overhaul.AdvanceEffect(0.20f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialArcPos, overhaul.ArcRenderer.transform.position);
                Assert.AreNotEqual(initialShardPos, overhaul.GetPrismShardRenderer(2).transform.position);
                AssertSnappedToPixelGrid(overhaul.ArcRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.GetPrismShardRenderer(2).transform.position);

                overhaul.AdvanceEffect(0.40f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.ArcRenderer.enabled);
                Assert.IsFalse(overhaul.FlashRenderer.enabled);
                for (int i = 0; i < overhaul.PrismShardRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetPrismShardRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCrystalPrismRefractionOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpSafelyAndAllowsRetrigger()
        {
            var go = new GameObject("CrystalPrismTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatCrystalPrismRefractionOverhaul>();
                overhaul.TriggerPrismSlash(Vector3.zero, -1f, 0.40f);
                overhaul.DeactivateEffect();

                RpgLiveCombatCrystalPrismRefractionOverhaul.ReleaseCachedSprites();

                overhaul.TriggerPrismSlash(new Vector3(-0.41f, 0.29f, 0f), -1f, 0.40f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.ArcRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.ArcRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.ArcRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCrystalPrismRefractionOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCombatCrystalPrismRefractionOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCombatCrystalPrismRefractionOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
