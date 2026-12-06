using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatCriticalSlashArcOverhaulTests
    {
        [Test]
        public void TriggerCriticalSlash_SweepsPointFilteredArcAndQuantizedSparks_AndExpiresCleanly()
        {
            var host = new GameObject("CombatCriticalSlashTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatCriticalSlashArcOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveCombatCriticalSlashArcOverhaul.ImpactSparkCount, overhaul.ImpactSparkRendererCount);

                Vector3 origin = new Vector3(1.0f, 0.5f, 0.0f);
                overhaul.TriggerCriticalSlash(origin, 1f, 0.55f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.SlashArcRenderer);
                Assert.IsTrue(overhaul.SlashArcRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.SlashArcRenderer.sprite.texture.filterMode);

                Vector3 initialSpark0Pos = overhaul.GetImpactSparkRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.18f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialSpark0Pos, overhaul.GetImpactSparkRenderer(0).transform.position);
                AssertQuantized(overhaul.SlashArcRenderer.transform.position);

                for (int i = 0; i < overhaul.ImpactSparkRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetImpactSparkRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.45f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.SlashArcRenderer.enabled);
                for (int i = 0; i < overhaul.ImpactSparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetImpactSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatCriticalSlashArcOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesArcAndSparks()
        {
            var host = new GameObject("CombatCriticalSlashStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatCriticalSlashArcOverhaul>();

                overhaul.TriggerCriticalSlash(Vector3.zero, -1f, 0.55f);
                overhaul.AdvanceEffect(0.12f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(-1f, overhaul.FacingX, 1e-4f);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.SlashArcRenderer.enabled);
                for (int i = 0; i < overhaul.ImpactSparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetImpactSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatCriticalSlashArcOverhaul.ReleaseCachedSprites();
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
