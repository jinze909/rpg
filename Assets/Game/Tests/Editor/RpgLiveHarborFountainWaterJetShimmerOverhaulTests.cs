using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborFountainWaterJetShimmerOverhaulTests
    {
        [Test]
        public void TownFountainShimmer_StartsDormant_AnimatesPixelSnappedJetAndRipples_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("TownFountainShimmerTestHost");
            try
            {
                RpgLiveHarborFountainWaterJetShimmerOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborFountainWaterJetShimmerOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsFountainActive);
                Assert.AreEqual(RpgLiveHarborFountainWaterJetShimmerOverhaul.RippleCount, overhaul.RippleRendererCount);
                Assert.AreEqual(0, overhaul.ActiveRippleCount);

                Vector3 rawOrigin = new Vector3(0.53f, -2.17f, 0f);
                overhaul.SetFountainActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsFountainActive);
                Assert.NotNull(overhaul.WaterJetRenderer);
                Assert.IsTrue(overhaul.WaterJetRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.WaterJetRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborFountainWaterJetShimmerOverhaul.RippleCount, overhaul.ActiveRippleCount);

                float initialRippleScaleX = overhaul.RippleRenderers[0].transform.localScale.x;

                overhaul.StepFountain(0.35f);

                Assert.IsTrue(overhaul.IsFountainActive);
                Assert.AreNotEqual(initialRippleScaleX, overhaul.RippleRenderers[0].transform.localScale.x);

                for (int i = 0; i < overhaul.RippleRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.RippleRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborFountainWaterJetShimmerOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetFountainActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsFountainActive);
                Assert.IsFalse(overhaul.WaterJetRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveRippleCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborFountainWaterJetShimmerOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
