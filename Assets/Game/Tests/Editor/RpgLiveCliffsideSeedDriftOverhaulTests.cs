using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCliffsideSeedDriftOverhaulTests
    {
        [Test]
        public void SetSeedDriftActive_RendersPointFilteredQuantizedSeeds_AndDisablesCleanly()
        {
            var host = new GameObject("CliffsideSeedDriftTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCliffsideSeedDriftOverhaul>();

                Assert.IsFalse(overhaul.IsSeedDriftActive);
                Assert.AreEqual(RpgLiveCliffsideSeedDriftOverhaul.SeedCount, overhaul.SeedRendererCount);

                Vector3 origin = new Vector3(-2.0f, 1.0f, 0.0f);
                overhaul.SetSeedDriftActive(true, origin);

                Assert.IsTrue(overhaul.IsSeedDriftActive);
                float initialSeed0X = overhaul.GetSeedRenderer(0).transform.position.x;

                overhaul.AdvanceEffect(0.60f);

                Assert.Greater(overhaul.GetSeedRenderer(0).transform.position.x, initialSeed0X);

                int enabledCount = 0;
                for (int i = 0; i < overhaul.SeedRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetSeedRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    if (sr.enabled)
                    {
                        enabledCount++;
                        AssertQuantized(sr.transform.position);
                    }
                }

                Assert.GreaterOrEqual(enabledCount, 3);

                overhaul.SetSeedDriftActive(false, origin);

                Assert.IsFalse(overhaul.IsSeedDriftActive);
                for (int i = 0; i < overhaul.SeedRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSeedRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCliffsideSeedDriftOverhaul.ReleaseCachedSprites();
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
