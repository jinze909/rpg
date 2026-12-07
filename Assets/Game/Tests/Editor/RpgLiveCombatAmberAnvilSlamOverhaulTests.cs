using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatAmberAnvilSlamOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeTrigger()
        {
            var go = new GameObject("AmberAnvilSlamTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatAmberAnvilSlamOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(0f, overhaul.ElapsedSeconds);
                Assert.AreEqual(0f, overhaul.ActiveDurationSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatAmberAnvilSlamOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerAnvilSlam_ActivatesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("AmberAnvilSlamTest_Trigger");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatAmberAnvilSlamOverhaul>();
                overhaul.TriggerAnvilSlam(new Vector3(0.83f, -1.27f, 0f), 0.58f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.ShockwaveRenderer);
                Assert.IsTrue(overhaul.ShockwaveRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.ShockwaveRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.ShockwaveRenderer.transform.position);

                Assert.IsNotNull(overhaul.StrikeFlashRenderer);
                Assert.IsTrue(overhaul.StrikeFlashRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.StrikeFlashRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.StrikeFlashRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatAmberAnvilSlamOverhaul.ForgeSparkCount, overhaul.ForgeSparkRendererCount);
                for (int i = 0; i < overhaul.ForgeSparkRendererCount; i++)
                {
                    var spark = overhaul.GetForgeSparkRenderer(i);
                    Assert.IsNotNull(spark);
                    Assert.IsTrue(spark.enabled);
                    Assert.AreEqual(FilterMode.Point, spark.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(spark.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatAmberAnvilSlamOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEffect_ProgressesSparksAndReturnsDormantOnExpiry()
        {
            var go = new GameObject("AmberAnvilSlamTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatAmberAnvilSlamOverhaul>();
                overhaul.TriggerAnvilSlam(new Vector3(-1.0f, 0.5f, 0f), 0.55f);

                Vector3 initialScale = overhaul.ShockwaveRenderer.transform.localScale;
                Vector3 initialSparkPos = overhaul.GetForgeSparkRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.22f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialScale, overhaul.ShockwaveRenderer.transform.localScale);
                Assert.AreNotEqual(initialSparkPos, overhaul.GetForgeSparkRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetForgeSparkRenderer(0).transform.position);

                overhaul.AdvanceEffect(0.40f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.ShockwaveRenderer.enabled);
                Assert.IsFalse(overhaul.StrikeFlashRenderer.enabled);
                for (int i = 0; i < overhaul.ForgeSparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetForgeSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatAmberAnvilSlamOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpSafelyAndAllowsRetrigger()
        {
            var go = new GameObject("AmberAnvilSlamTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatAmberAnvilSlamOverhaul>();
                overhaul.TriggerAnvilSlam(Vector3.zero, 0.40f);
                overhaul.DeactivateEffect();

                RpgLiveCombatAmberAnvilSlamOverhaul.ReleaseCachedSprites();

                overhaul.TriggerAnvilSlam(new Vector3(-0.31f, 0.49f, 0f), 0.40f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.ShockwaveRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.ShockwaveRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.ShockwaveRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatAmberAnvilSlamOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCombatAmberAnvilSlamOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCombatAmberAnvilSlamOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
