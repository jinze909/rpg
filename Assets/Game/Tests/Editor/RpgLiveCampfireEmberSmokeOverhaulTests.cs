using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCampfireEmberSmokeOverhaulTests
    {
        [Test]
        public void SetCampfireActive_RendersPointFilteredQuantizedEmbersAndSmoke_AndDisablesCleanly()
        {
            var host = new GameObject("CampfireEmberSmokeOverhaulTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCampfireEmberSmokeOverhaul>();

                Assert.IsFalse(overhaul.IsCampfireActive);
                Assert.AreEqual(RpgLiveCampfireEmberSmokeOverhaul.EmberCount, overhaul.EmberRendererCount);
                Assert.AreEqual(RpgLiveCampfireEmberSmokeOverhaul.SmokeCount, overhaul.SmokeRendererCount);

                Vector3 origin = new Vector3(3.0f, 1.5f, 0.0f);
                overhaul.SetCampfireActive(true, origin);

                Assert.IsTrue(overhaul.IsCampfireActive);

                float initialEmber0Y = overhaul.GetEmberRenderer(0).transform.position.y;
                float initialSmoke0Y = overhaul.GetSmokeRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.35f);

                Assert.Greater(overhaul.GetEmberRenderer(0).transform.position.y, initialEmber0Y);
                Assert.Greater(overhaul.GetSmokeRenderer(0).transform.position.y, initialSmoke0Y);

                int enabledEmbers = 0;
                for (int i = 0; i < overhaul.EmberRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetEmberRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    if (sr.enabled)
                    {
                        enabledEmbers++;
                        AssertQuantized(sr.transform.position);
                    }
                }

                int enabledSmoke = 0;
                for (int i = 0; i < overhaul.SmokeRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetSmokeRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    if (sr.enabled)
                    {
                        enabledSmoke++;
                        AssertQuantized(sr.transform.position);
                    }
                }

                Assert.GreaterOrEqual(enabledEmbers, 2);
                Assert.GreaterOrEqual(enabledSmoke, 2);

                overhaul.SetCampfireActive(false, origin);

                Assert.IsFalse(overhaul.IsCampfireActive);
                for (int i = 0; i < overhaul.EmberRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetEmberRenderer(i).enabled);
                }

                for (int i = 0; i < overhaul.SmokeRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSmokeRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCampfireEmberSmokeOverhaul.ReleaseCachedSprites();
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
