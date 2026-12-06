using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborTideChartLanternMoteOverhaulTests
    {
        [Test]
        public void HarborDeskLamp_StartsDormant_RisesPixelSnappedDustMotes_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("HarborDeskLampTestHost");
            try
            {
                RpgLiveHarborTideChartLanternMoteOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborTideChartLanternMoteOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsDeskLampActive);
                Assert.AreEqual(RpgLiveHarborTideChartLanternMoteOverhaul.MoteCount, overhaul.MoteRendererCount);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);

                Vector3 rawOrigin = new Vector3(1.43f, 2.67f, 0f);
                overhaul.SetDeskLampActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsDeskLampActive);
                Assert.NotNull(overhaul.LampPoolRenderer);
                Assert.IsTrue(overhaul.LampPoolRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.LampPoolRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborTideChartLanternMoteOverhaul.MoteCount, overhaul.ActiveMoteCount);

                float initialMoteY = overhaul.MoteRenderers[0].transform.position.y;

                overhaul.StepDeskLamp(0.42f);

                Assert.IsTrue(overhaul.IsDeskLampActive);
                Assert.Greater(overhaul.MoteRenderers[0].transform.position.y, initialMoteY);

                for (int i = 0; i < overhaul.MoteRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.MoteRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborTideChartLanternMoteOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetDeskLampActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsDeskLampActive);
                Assert.IsFalse(overhaul.LampPoolRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborTideChartLanternMoteOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
