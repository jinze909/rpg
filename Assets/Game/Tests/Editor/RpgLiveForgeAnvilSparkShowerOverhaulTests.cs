using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveForgeAnvilSparkShowerOverhaulTests
    {
        [Test]
        public void TriggerAnvilStrike_RendersPointFilteredFlashAndQuantizedSparks_AndExpiresCleanly()
        {
            var host = new GameObject("ForgeAnvilSparkTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveForgeAnvilSparkShowerOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveForgeAnvilSparkShowerOverhaul.SparkCount, overhaul.SparkRendererCount);

                Vector3 origin = new Vector3(2.5f, -0.5f, 0.0f);
                overhaul.TriggerAnvilStrike(origin, 0.70f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.ImpactFlashRenderer);
                Assert.IsTrue(overhaul.ImpactFlashRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.ImpactFlashRenderer.sprite.texture.filterMode);

                Vector3 initialSpark0Pos = overhaul.GetSparkRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.20f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialSpark0Pos, overhaul.GetSparkRenderer(0).transform.position);
                AssertQuantized(overhaul.ImpactFlashRenderer.transform.position);

                for (int i = 0; i < overhaul.SparkRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetSparkRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.60f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.ImpactFlashRenderer.enabled);
                for (int i = 0; i < overhaul.SparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveForgeAnvilSparkShowerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesFlashAndSparks()
        {
            var host = new GameObject("ForgeAnvilSparkStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveForgeAnvilSparkShowerOverhaul>();

                overhaul.TriggerAnvilStrike(Vector3.zero, 0.70f);
                overhaul.AdvanceEffect(0.15f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.ImpactFlashRenderer.enabled);
                for (int i = 0; i < overhaul.SparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveForgeAnvilSparkShowerOverhaul.ReleaseCachedSprites();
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
