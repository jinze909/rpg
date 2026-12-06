using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatShieldShatterOverhaulTests
    {
        [Test]
        public void TriggerShieldShatter_ExpandsFractureRingAndDispersesQuantizedShards_ThenExpiresCleanly()
        {
            var host = new GameObject("CombatShieldShatterTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatShieldShatterOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveCombatShieldShatterOverhaul.ShardCount, overhaul.ShardRendererCount);

                Vector3 origin = new Vector3(0.5f, 1.25f, 0.0f);
                overhaul.TriggerShieldShatter(origin, 0.65f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.FractureRingRenderer);
                Assert.IsTrue(overhaul.FractureRingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.FractureRingRenderer.sprite.texture.filterMode);

                float initialRingScale = overhaul.FractureRingRenderer.transform.localScale.x;
                Vector3 initialShard0Pos = overhaul.GetShardRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.20f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.FractureRingRenderer.transform.localScale.x, initialRingScale);
                Assert.AreNotEqual(initialShard0Pos, overhaul.GetShardRenderer(0).transform.position);
                AssertQuantized(overhaul.FractureRingRenderer.transform.position);

                for (int i = 0; i < overhaul.ShardRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetShardRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.55f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.FractureRingRenderer.enabled);
                for (int i = 0; i < overhaul.ShardRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetShardRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatShieldShatterOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesRingAndShards()
        {
            var host = new GameObject("CombatShieldShatterStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatShieldShatterOverhaul>();

                overhaul.TriggerShieldShatter(Vector3.zero, 0.65f);
                overhaul.AdvanceEffect(0.12f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.FractureRingRenderer.enabled);
                for (int i = 0; i < overhaul.ShardRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetShardRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatShieldShatterOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 pos)
        {
            const float step = 1f / 16f;
            float snappedX = Mathf.Round(pos.x / step) * step;
            float snappedY = Mathf.Round(pos.y / step) * step;
            Assert.AreEqual(snappedX, pos.x, 1e-4f);
            Assert.AreEqual(snappedY, pos.y, 1e-4f);
        }
    }
}
