using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatGoldenSuncrestCounterAuraOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeTrigger()
        {
            var go = new GameObject("SuncrestCounterTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(0f, overhaul.ElapsedSeconds);
                Assert.AreEqual(0f, overhaul.ActiveDurationSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerCounterAura_ActivatesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("SuncrestCounterTest_Trigger");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
                overhaul.TriggerCounterAura(new Vector3(-1.17f, 0.83f, 0f), 0.64f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.SuncrestRenderer);
                Assert.IsTrue(overhaul.SuncrestRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.SuncrestRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.SuncrestRenderer.transform.position);

                Assert.IsNotNull(overhaul.HaloRenderer);
                Assert.IsTrue(overhaul.HaloRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.HaloRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.HaloRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.CounterSparkCount, overhaul.CounterSparkRendererCount);
                for (int i = 0; i < overhaul.CounterSparkRendererCount; i++)
                {
                    var spark = overhaul.GetCounterSparkRenderer(i);
                    Assert.IsNotNull(spark);
                    Assert.IsTrue(spark.enabled);
                    Assert.AreEqual(FilterMode.Point, spark.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(spark.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEffect_ProgressesSparksAndReturnsDormantOnExpiry()
        {
            var go = new GameObject("SuncrestCounterTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
                overhaul.TriggerCounterAura(new Vector3(1.0f, -1.0f, 0f), 0.60f);

                Vector3 initialScale = overhaul.SuncrestRenderer.transform.localScale;
                Vector3 initialSparkPos = overhaul.GetCounterSparkRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialScale, overhaul.SuncrestRenderer.transform.localScale);
                Assert.AreNotEqual(initialSparkPos, overhaul.GetCounterSparkRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetCounterSparkRenderer(0).transform.position);

                overhaul.AdvanceEffect(0.45f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.SuncrestRenderer.enabled);
                Assert.IsFalse(overhaul.HaloRenderer.enabled);
                for (int i = 0; i < overhaul.CounterSparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetCounterSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpSafelyAndAllowsRetrigger()
        {
            var go = new GameObject("SuncrestCounterTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
                overhaul.TriggerCounterAura(Vector3.zero, 0.40f);
                overhaul.DeactivateEffect();

                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();

                overhaul.TriggerCounterAura(new Vector3(0.41f, -0.37f, 0f), 0.40f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.SuncrestRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.SuncrestRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.SuncrestRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
