using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSunsetHorizonShimmerOverhaulTests
    {
        [Test]
        public void SetSunsetShimmerActive_RendersPointFilteredQuantizedBarsAndGlints_AndDisablesCleanly()
        {
            var host = new GameObject("SunsetHorizonShimmerTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSunsetHorizonShimmerOverhaul>();

                Assert.IsFalse(overhaul.IsSunsetShimmerActive);
                Assert.AreEqual(RpgLiveSunsetHorizonShimmerOverhaul.ShimmerBarCount, overhaul.ShimmerBarRendererCount);
                Assert.AreEqual(RpgLiveSunsetHorizonShimmerOverhaul.GlintCount, overhaul.GlintRendererCount);

                Vector3 origin = new Vector3(0.0f, -2.5f, 0.0f);
                overhaul.SetSunsetShimmerActive(true, origin);

                Assert.IsTrue(overhaul.IsSunsetShimmerActive);
                float initialBar0ScaleX = overhaul.GetShimmerBarRenderer(0).transform.localScale.x;

                overhaul.AdvanceEffect(0.50f);

                Assert.AreNotEqual(initialBar0ScaleX, overhaul.GetShimmerBarRenderer(0).transform.localScale.x);

                for (int i = 0; i < overhaul.ShimmerBarRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetShimmerBarRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                for (int i = 0; i < overhaul.GlintRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetGlintRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.SetSunsetShimmerActive(false, origin);

                Assert.IsFalse(overhaul.IsSunsetShimmerActive);
                for (int i = 0; i < overhaul.ShimmerBarRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetShimmerBarRenderer(i).enabled);
                }

                for (int i = 0; i < overhaul.GlintRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetGlintRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveSunsetHorizonShimmerOverhaul.ReleaseCachedSprites();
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
