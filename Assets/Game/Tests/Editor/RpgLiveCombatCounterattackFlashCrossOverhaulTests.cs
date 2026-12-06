using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatCounterattackFlashCrossOverhaulTests
    {
        [Test]
        public void CounterattackFlash_IsDormantByDefault_TriggersCrossAndSparks_SnapsToPixelGrid_AndClearsCleanly()
        {
            var host = new GameObject("CounterattackFlashTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatCounterattackFlashCrossOverhaul>();
                Assert.IsFalse(overhaul.IsFlashing);
                Assert.AreEqual(4, overhaul.SparkRendererCount);

                overhaul.TriggerCounterattackFlash(new Vector3(2.43f, -1.17f, 0f), 0.6f);
                Assert.IsTrue(overhaul.IsFlashing);
                Assert.IsNotNull(overhaul.CrossRenderer);
                Assert.IsTrue(overhaul.CrossRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CrossRenderer.sprite.texture.filterMode);

                overhaul.StepSimulation(0.25f);
                Vector3 crossPos = overhaul.CrossRenderer.transform.position;
                Assert.AreEqual(Mathf.Round(crossPos.x * 16f) / 16f, crossPos.x, 1e-4f);
                Assert.AreEqual(Mathf.Round(crossPos.y * 16f) / 16f, crossPos.y, 1e-4f);

                for (int i = 0; i < overhaul.SparkRendererCount; i++)
                {
                    var spark = overhaul.GetSparkRenderer(i);
                    Assert.IsNotNull(spark);
                    Assert.IsTrue(spark.enabled);
                    Assert.AreEqual(FilterMode.Point, spark.sprite.texture.filterMode);
                }

                overhaul.StepSimulation(0.45f);
                Assert.IsFalse(overhaul.IsFlashing);
                Assert.IsFalse(overhaul.CrossRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatCounterattackFlashCrossOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
