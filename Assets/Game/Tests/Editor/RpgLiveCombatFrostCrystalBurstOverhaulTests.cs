using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatFrostCrystalBurstOverhaulTests
    {
        [Test]
        public void FrostCrystalBurst_StartsDormant_ActivatesPixelSnappedShards_AndReturnsDormant()
        {
            GameObject host = new GameObject("FrostCrystalBurstTestHost");
            try
            {
                RpgLiveCombatFrostCrystalBurstOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatFrostCrystalBurstOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsFrostBurstActive);
                Assert.AreEqual(RpgLiveCombatFrostCrystalBurstOverhaul.ShardCount, overhaul.ShardRendererCount);
                Assert.AreEqual(0, overhaul.ActiveShardCount);

                Vector3 rawOrigin = new Vector3(3.14f, -1.73f, 0f);
                overhaul.TriggerFrostBurst(rawOrigin, 0.5f);

                Assert.IsTrue(overhaul.IsFrostBurstActive);
                Assert.NotNull(overhaul.FrostRingRenderer);
                Assert.IsTrue(overhaul.FrostRingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.FrostRingRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatFrostCrystalBurstOverhaul.ShardCount, overhaul.ActiveShardCount);

                Vector3 expectedOrigin = RpgLiveCombatFrostCrystalBurstOverhaul.QuantizeToPixelGrid(rawOrigin);
                Assert.AreEqual(expectedOrigin.x, overhaul.FrostRingRenderer.transform.position.x, 0.0001f);
                Assert.AreEqual(expectedOrigin.y, overhaul.FrostRingRenderer.transform.position.y, 0.0001f);

                float initialShardDist = Vector2.Distance(
                    overhaul.ShardRenderers[0].transform.position,
                    expectedOrigin);

                overhaul.StepFrostBurst(0.25f);

                Assert.IsTrue(overhaul.IsFrostBurstActive);
                float midShardDist = Vector2.Distance(
                    overhaul.ShardRenderers[0].transform.position,
                    expectedOrigin);
                Assert.Greater(midShardDist, initialShardDist);

                for (int i = 0; i < overhaul.ShardRenderers.Length; i++)
                {
                    SpriteRenderer shard = overhaul.ShardRenderers[i];
                    Assert.NotNull(shard);
                    Assert.IsTrue(shard.enabled);
                    Assert.AreEqual(FilterMode.Point, shard.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatFrostCrystalBurstOverhaul.QuantizeToPixelGrid(shard.transform.position);
                    Assert.AreEqual(snapped.x, shard.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, shard.transform.position.y, 0.0001f);
                }

                overhaul.StepFrostBurst(0.30f);

                Assert.IsFalse(overhaul.IsFrostBurstActive);
                Assert.IsFalse(overhaul.FrostRingRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveShardCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatFrostCrystalBurstOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
