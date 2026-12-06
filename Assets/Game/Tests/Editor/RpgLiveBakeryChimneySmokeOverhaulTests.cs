using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveBakeryChimneySmokeOverhaulTests
    {
        [Test]
        public void SetBakerySmokeActive_RendersPointFilteredQuantizedClouds_AndDisablesCleanly()
        {
            var host = new GameObject("BakeryChimneySmokeTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveBakeryChimneySmokeOverhaul>();

                Assert.IsFalse(overhaul.IsBakerySmokeActive);
                Assert.AreEqual(RpgLiveBakeryChimneySmokeOverhaul.SmokeCloudCount, overhaul.SmokeCloudRendererCount);

                Vector3 origin = new Vector3(-1.0f, 3.0f, 0.0f);
                overhaul.SetBakerySmokeActive(true, origin);

                Assert.IsTrue(overhaul.IsBakerySmokeActive);
                float initialCloud0Y = overhaul.GetSmokeCloudRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.50f);

                Assert.Greater(overhaul.GetSmokeCloudRenderer(0).transform.position.y, initialCloud0Y);

                int enabledCount = 0;
                for (int i = 0; i < overhaul.SmokeCloudRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetSmokeCloudRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    if (sr.enabled)
                    {
                        enabledCount++;
                        AssertQuantized(sr.transform.position);
                    }
                }

                Assert.GreaterOrEqual(enabledCount, 2);

                overhaul.SetBakerySmokeActive(false, origin);

                Assert.IsFalse(overhaul.IsBakerySmokeActive);
                for (int i = 0; i < overhaul.SmokeCloudRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSmokeCloudRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveBakeryChimneySmokeOverhaul.ReleaseCachedSprites();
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
