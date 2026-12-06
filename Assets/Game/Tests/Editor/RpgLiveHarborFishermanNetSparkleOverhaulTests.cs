using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborFishermanNetSparkleOverhaulTests
    {
        [Test]
        public void HarborFishingNetDew_StartsDormant_TwinklesPixelSnappedDewdrops_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("HarborFishingNetDewTestHost");
            try
            {
                RpgLiveHarborFishermanNetSparkleOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborFishermanNetSparkleOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsNetSparkleActive);
                Assert.AreEqual(RpgLiveHarborFishermanNetSparkleOverhaul.DewdropCount, overhaul.DewdropRendererCount);
                Assert.AreEqual(0, overhaul.ActiveDewdropCount);

                Vector3 rawOrigin = new Vector3(-2.77f, -1.39f, 0f);
                overhaul.SetNetSparkleActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsNetSparkleActive);
                Assert.NotNull(overhaul.MistHaloRenderer);
                Assert.IsTrue(overhaul.MistHaloRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.MistHaloRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborFishermanNetSparkleOverhaul.DewdropCount, overhaul.ActiveDewdropCount);

                float initialAlpha = overhaul.DewdropRenderers[0].color.a;

                overhaul.StepNetSparkle(0.45f);

                Assert.IsTrue(overhaul.IsNetSparkleActive);
                Assert.AreNotEqual(initialAlpha, overhaul.DewdropRenderers[0].color.a);

                for (int i = 0; i < overhaul.DewdropRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.DewdropRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborFishermanNetSparkleOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetNetSparkleActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsNetSparkleActive);
                Assert.IsFalse(overhaul.MistHaloRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveDewdropCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborFishermanNetSparkleOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
