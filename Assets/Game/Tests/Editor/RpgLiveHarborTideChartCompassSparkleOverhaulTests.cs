using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborTideChartCompassSparkleOverhaulTests
    {
        [Test]
        public void WayfinderCompassPlinth_StartsDormant_TwinklesPixelSnappedCardinals_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("WayfinderCompassPlinthTestHost");
            try
            {
                RpgLiveHarborTideChartCompassSparkleOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborTideChartCompassSparkleOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsWayfinderCompassActive);
                Assert.AreEqual(RpgLiveHarborTideChartCompassSparkleOverhaul.GlintCount, overhaul.CardinalGlintCount);
                Assert.AreEqual(0, overhaul.ActiveGlintCount);

                Vector3 rawOrigin = new Vector3(2.37f, -0.89f, 0f);
                overhaul.SetWayfinderCompassActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsWayfinderCompassActive);
                Assert.NotNull(overhaul.CompassRoseRenderer);
                Assert.IsTrue(overhaul.CompassRoseRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CompassRoseRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborTideChartCompassSparkleOverhaul.GlintCount, overhaul.ActiveGlintCount);

                float initialGlintAlpha = overhaul.GlintRenderers[0].color.a;

                overhaul.StepWayfinderCompass(0.45f);

                Assert.IsTrue(overhaul.IsWayfinderCompassActive);
                Assert.AreNotEqual(initialGlintAlpha, overhaul.GlintRenderers[0].color.a);

                for (int i = 0; i < overhaul.GlintRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.GlintRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborTideChartCompassSparkleOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetWayfinderCompassActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsWayfinderCompassActive);
                Assert.IsFalse(overhaul.CompassRoseRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveGlintCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborTideChartCompassSparkleOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
