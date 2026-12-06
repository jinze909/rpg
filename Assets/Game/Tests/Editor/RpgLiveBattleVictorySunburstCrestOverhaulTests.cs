using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveBattleVictorySunburstCrestOverhaulTests
    {
        [Test]
        public void BattleVictorySunburst_StartsDormant_RisesPixelSnappedSparks_AndReturnsDormant()
        {
            GameObject host = new GameObject("BattleVictorySunburstTestHost");
            try
            {
                RpgLiveBattleVictorySunburstCrestOverhaul overhaul =
                    host.AddComponent<RpgLiveBattleVictorySunburstCrestOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsVictorySunburstActive);
                Assert.AreEqual(RpgLiveBattleVictorySunburstCrestOverhaul.SparkCount, overhaul.SparkRendererCount);
                Assert.AreEqual(0, overhaul.ActiveSparkCount);

                Vector3 rawOrigin = new Vector3(-0.37f, 1.63f, 0f);
                overhaul.TriggerVictorySunburst(rawOrigin, 1.0f);

                Assert.IsTrue(overhaul.IsVictorySunburstActive);
                Assert.NotNull(overhaul.SunburstRenderer);
                Assert.IsTrue(overhaul.SunburstRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.SunburstRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveBattleVictorySunburstCrestOverhaul.SparkCount, overhaul.ActiveSparkCount);

                float initialScale = overhaul.SunburstRenderer.transform.localScale.x;
                float initialSparkY = overhaul.SparkRenderers[0].transform.position.y;

                overhaul.StepVictorySunburst(0.45f);

                Assert.IsTrue(overhaul.IsVictorySunburstActive);
                Assert.Greater(overhaul.SunburstRenderer.transform.localScale.x, initialScale);
                Assert.Greater(overhaul.SparkRenderers[0].transform.position.y, initialSparkY);

                for (int i = 0; i < overhaul.SparkRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.SparkRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveBattleVictorySunburstCrestOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepVictorySunburst(0.60f);

                Assert.IsFalse(overhaul.IsVictorySunburstActive);
                Assert.IsFalse(overhaul.SunburstRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveSparkCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveBattleVictorySunburstCrestOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
