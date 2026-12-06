using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborWindvaneBreezeStreamerOverhaulTests
    {
        [Test]
        public void HarborWindvaneStreamer_StartsDormant_DriftsPixelSnappedRibbons_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("HarborWindvaneStreamerTestHost");
            try
            {
                RpgLiveHarborWindvaneBreezeStreamerOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborWindvaneBreezeStreamerOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsWindStreamerActive);
                Assert.AreEqual(RpgLiveHarborWindvaneBreezeStreamerOverhaul.RibbonCount, overhaul.RibbonRendererCount);
                Assert.AreEqual(0, overhaul.ActiveRibbonCount);

                Vector3 rawOrigin = new Vector3(-2.63f, 3.81f, 0f);
                overhaul.SetWindStreamerActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsWindStreamerActive);
                Assert.NotNull(overhaul.PennantRenderer);
                Assert.IsTrue(overhaul.PennantRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.PennantRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborWindvaneBreezeStreamerOverhaul.RibbonCount, overhaul.ActiveRibbonCount);

                float initialRibbonX = overhaul.RibbonRenderers[0].transform.position.x;

                overhaul.StepWindStreamer(0.35f);

                Assert.IsTrue(overhaul.IsWindStreamerActive);
                Assert.Greater(overhaul.RibbonRenderers[0].transform.position.x, initialRibbonX);

                for (int i = 0; i < overhaul.RibbonRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.RibbonRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborWindvaneBreezeStreamerOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetWindStreamerActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsWindStreamerActive);
                Assert.IsFalse(overhaul.PennantRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveRibbonCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborWindvaneBreezeStreamerOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
