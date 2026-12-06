using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatStarlightMeteorShardOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeTrigger()
        {
            var go = new GameObject("StarlightMeteorTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatStarlightMeteorShardOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(0f, overhaul.ElapsedSeconds);
                Assert.AreEqual(0f, overhaul.ActiveDurationSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatStarlightMeteorShardOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerMeteorImpact_ActivatesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("StarlightMeteorTest_Trigger");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatStarlightMeteorShardOverhaul>();
                var origin = new Vector3(1.23f, -0.77f, 0f);

                overhaul.TriggerMeteorImpact(origin, 0.60f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.CrestRenderer);
                Assert.IsTrue(overhaul.CrestRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CrestRenderer.sprite.texture.filterMode);

                Assert.IsNotNull(overhaul.StreakRenderer);
                Assert.IsTrue(overhaul.StreakRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.StreakRenderer.sprite.texture.filterMode);

                Assert.AreEqual(RpgLiveCombatStarlightMeteorShardOverhaul.ShardCount, overhaul.ShardRendererCount);
                for (int i = 0; i < overhaul.ShardRendererCount; i++)
                {
                    var shard = overhaul.GetShardRenderer(i);
                    Assert.IsNotNull(shard);
                    Assert.IsTrue(shard.enabled);
                    Assert.AreEqual(FilterMode.Point, shard.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(shard.transform.position);
                }

                AssertSnappedToPixelGrid(overhaul.CrestRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.StreakRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatStarlightMeteorShardOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEffect_ProgressesShardsAndReturnsDormantOnExpiry()
        {
            var go = new GameObject("StarlightMeteorTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatStarlightMeteorShardOverhaul>();
                overhaul.TriggerMeteorImpact(new Vector3(2.0f, 1.0f, 0f), 0.50f);

                Vector3 initialShardPos = overhaul.GetShardRenderer(0).transform.position;
                Vector3 initialStreakPos = overhaul.StreakRenderer.transform.position;

                overhaul.AdvanceEffect(0.20f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialShardPos, overhaul.GetShardRenderer(0).transform.position);
                Assert.AreNotEqual(initialStreakPos, overhaul.StreakRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.GetShardRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.StreakRenderer.transform.position);

                overhaul.AdvanceEffect(0.40f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.CrestRenderer.enabled);
                Assert.IsFalse(overhaul.StreakRenderer.enabled);
                for (int i = 0; i < overhaul.ShardRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetShardRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatStarlightMeteorShardOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpSafelyAndAllowsRetrigger()
        {
            var go = new GameObject("StarlightMeteorTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatStarlightMeteorShardOverhaul>();
                overhaul.TriggerMeteorImpact(Vector3.zero, 0.40f);
                overhaul.DeactivateEffect();

                RpgLiveCombatStarlightMeteorShardOverhaul.ReleaseCachedSprites();

                overhaul.TriggerMeteorImpact(new Vector3(-0.33f, 0.44f, 0f), 0.40f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.CrestRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.CrestRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CrestRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatStarlightMeteorShardOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCombatStarlightMeteorShardOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCombatStarlightMeteorShardOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
