using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveMarketBannerSunbeamOverhaulTests
    {
        [Test]
        public void SetSunbeamActive_RendersPointFilteredShaftAndQuantizedDustMotes_AndDisablesCleanly()
        {
            var host = new GameObject("MarketSunbeamTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveMarketBannerSunbeamOverhaul>();

                Assert.IsFalse(overhaul.IsSunbeamActive);
                Assert.AreEqual(RpgLiveMarketBannerSunbeamOverhaul.DustMoteCount, overhaul.DustMoteRendererCount);

                Vector3 origin = new Vector3(1.5f, 0.0f, 0.0f);
                overhaul.SetSunbeamActive(true, origin);

                Assert.IsTrue(overhaul.IsSunbeamActive);
                Assert.IsNotNull(overhaul.SunbeamShaftRenderer);
                Assert.IsTrue(overhaul.SunbeamShaftRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.SunbeamShaftRenderer.sprite.texture.filterMode);

                Vector3 initialMote0Pos = overhaul.GetDustMoteRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.55f);

                Assert.AreNotEqual(initialMote0Pos, overhaul.GetDustMoteRenderer(0).transform.position);
                AssertQuantized(overhaul.SunbeamShaftRenderer.transform.position);

                for (int i = 0; i < overhaul.DustMoteRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetDustMoteRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.SetSunbeamActive(false, origin);

                Assert.IsFalse(overhaul.IsSunbeamActive);
                Assert.IsFalse(overhaul.SunbeamShaftRenderer.enabled);
                for (int i = 0; i < overhaul.DustMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetDustMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveMarketBannerSunbeamOverhaul.ReleaseCachedSprites();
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
