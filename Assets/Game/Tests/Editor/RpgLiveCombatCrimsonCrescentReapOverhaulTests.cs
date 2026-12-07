using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatCrimsonCrescentReapOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeTrigger()
        {
            var go = new GameObject("CrimsonCrescentTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatCrimsonCrescentReapOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(0f, overhaul.ElapsedSeconds);
                Assert.AreEqual(0f, overhaul.ActiveDurationSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCrimsonCrescentReapOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerCrescentReap_ActivatesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("CrimsonCrescentTest_Trigger");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatCrimsonCrescentReapOverhaul>();
                overhaul.TriggerCrescentReap(new Vector3(0.67f, -1.11f, 0f), 1f, 0.54f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.CrescentRenderer);
                Assert.IsTrue(overhaul.CrescentRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CrescentRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CrescentRenderer.transform.position);

                Assert.IsNotNull(overhaul.CrossGlintRenderer);
                Assert.IsTrue(overhaul.CrossGlintRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CrossGlintRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CrossGlintRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatCrimsonCrescentReapOverhaul.TrailSparkCount, overhaul.TrailSparkRendererCount);
                for (int i = 0; i < overhaul.TrailSparkRendererCount; i++)
                {
                    var spark = overhaul.GetTrailSparkRenderer(i);
                    Assert.IsNotNull(spark);
                    Assert.IsTrue(spark.enabled);
                    Assert.AreEqual(FilterMode.Point, spark.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(spark.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCrimsonCrescentReapOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEffect_ProgressesArcAndSparksAndReturnsDormantOnExpiry()
        {
            var go = new GameObject("CrimsonCrescentTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatCrimsonCrescentReapOverhaul>();
                overhaul.TriggerCrescentReap(new Vector3(-1.5f, 0.5f, 0f), 1f, 0.50f);

                Vector3 initialCrescentPos = overhaul.CrescentRenderer.transform.position;
                Vector3 initialSparkPos = overhaul.GetTrailSparkRenderer(2).transform.position;

                overhaul.AdvanceEffect(0.20f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialCrescentPos, overhaul.CrescentRenderer.transform.position);
                Assert.AreNotEqual(initialSparkPos, overhaul.GetTrailSparkRenderer(2).transform.position);
                AssertSnappedToPixelGrid(overhaul.CrescentRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.GetTrailSparkRenderer(2).transform.position);

                overhaul.AdvanceEffect(0.40f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.CrescentRenderer.enabled);
                Assert.IsFalse(overhaul.CrossGlintRenderer.enabled);
                for (int i = 0; i < overhaul.TrailSparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetTrailSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCrimsonCrescentReapOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpSafelyAndAllowsRetrigger()
        {
            var go = new GameObject("CrimsonCrescentTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatCrimsonCrescentReapOverhaul>();
                overhaul.TriggerCrescentReap(Vector3.zero, -1f, 0.40f);
                overhaul.DeactivateEffect();

                RpgLiveCombatCrimsonCrescentReapOverhaul.ReleaseCachedSprites();

                overhaul.TriggerCrescentReap(new Vector3(0.23f, -0.59f, 0f), -1f, 0.40f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.CrescentRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.CrescentRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CrescentRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCrimsonCrescentReapOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCombatCrimsonCrescentReapOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCombatCrimsonCrescentReapOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
