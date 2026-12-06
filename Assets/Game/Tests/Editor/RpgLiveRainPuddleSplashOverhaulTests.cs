using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveRainPuddleSplashOverhaulTests
    {
        [Test]
        public void SetRainSplashesActive_ExpandsPointFilteredQuantizedRings_AndDisablesCleanly()
        {
            var host = new GameObject("RainPuddleSplashTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveRainPuddleSplashOverhaul>();

                Assert.IsFalse(overhaul.IsRainSplashesActive);
                Assert.AreEqual(RpgLiveRainPuddleSplashOverhaul.SplashRingCount, overhaul.SplashRingRendererCount);

                Vector3 origin = new Vector3(-2.5f, -1.0f, 0.0f);
                overhaul.SetRainSplashesActive(true, origin);

                Assert.IsTrue(overhaul.IsRainSplashesActive);
                float initialRing0Scale = overhaul.GetSplashRingRenderer(0).transform.localScale.x;

                overhaul.AdvanceEffect(0.30f);

                Assert.Greater(overhaul.GetSplashRingRenderer(0).transform.localScale.x, initialRing0Scale);

                int enabledCount = 0;
                for (int i = 0; i < overhaul.SplashRingRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetSplashRingRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    if (sr.enabled)
                    {
                        enabledCount++;
                        AssertQuantized(sr.transform.position);
                    }
                }

                Assert.GreaterOrEqual(enabledCount, 3);

                overhaul.SetRainSplashesActive(false, origin);

                Assert.IsFalse(overhaul.IsRainSplashesActive);
                for (int i = 0; i < overhaul.SplashRingRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSplashRingRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveRainPuddleSplashOverhaul.ReleaseCachedSprites();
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
