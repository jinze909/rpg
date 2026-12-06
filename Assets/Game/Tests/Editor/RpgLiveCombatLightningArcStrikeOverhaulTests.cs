using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatLightningArcStrikeOverhaulTests
    {
        [Test]
        public void LightningArcStrike_StartsDormant_ActivatesPixelSnappedBoltAndSparks_ThenReturnsDormant()
        {
            GameObject host = new GameObject("LightningArcStrikeTestHost");
            try
            {
                RpgLiveCombatLightningArcStrikeOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatLightningArcStrikeOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsLightningActive);
                Assert.AreEqual(RpgLiveCombatLightningArcStrikeOverhaul.SparkCount, overhaul.SparkRendererCount);
                Assert.AreEqual(0, overhaul.ActiveSparkCount);

                Vector3 rawTarget = new Vector3(1.67f, -0.83f, 0f);
                overhaul.TriggerLightningStrike(rawTarget, 0.4f);

                Assert.IsTrue(overhaul.IsLightningActive);
                Assert.NotNull(overhaul.BoltRenderer);
                Assert.IsTrue(overhaul.BoltRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.BoltRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatLightningArcStrikeOverhaul.SparkCount, overhaul.ActiveSparkCount);

                Vector3 expectedTarget = RpgLiveCombatLightningArcStrikeOverhaul.QuantizeToPixelGrid(rawTarget);
                float initialSparkOffset = Mathf.Abs(overhaul.SparkRenderers[0].transform.position.x - expectedTarget.x);

                overhaul.StepLightningStrike(0.18f);

                Assert.IsTrue(overhaul.IsLightningActive);
                float midSparkOffset = Mathf.Abs(overhaul.SparkRenderers[0].transform.position.x - expectedTarget.x);
                Assert.Greater(midSparkOffset, initialSparkOffset);

                for (int i = 0; i < overhaul.SparkRenderers.Length; i++)
                {
                    SpriteRenderer spark = overhaul.SparkRenderers[i];
                    Assert.NotNull(spark);
                    Assert.IsTrue(spark.enabled);
                    Assert.AreEqual(FilterMode.Point, spark.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatLightningArcStrikeOverhaul.QuantizeToPixelGrid(spark.transform.position);
                    Assert.AreEqual(snapped.x, spark.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, spark.transform.position.y, 0.0001f);
                }

                overhaul.StepLightningStrike(0.26f);

                Assert.IsFalse(overhaul.IsLightningActive);
                Assert.IsFalse(overhaul.BoltRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveSparkCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatLightningArcStrikeOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
