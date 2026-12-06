using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveShrineIncenseAuraOverhaulTests
    {
        [Test]
        public void SetShrineAuraActive_RendersPointFilteredQuantizedIncenseAndMotes_AndDisablesCleanly()
        {
            var host = new GameObject("ShrineIncenseAuraTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveShrineIncenseAuraOverhaul>();

                Assert.IsFalse(overhaul.IsShrineAuraActive);
                Assert.AreEqual(RpgLiveShrineIncenseAuraOverhaul.IncenseRibbonCount, overhaul.IncenseRibbonRendererCount);
                Assert.AreEqual(RpgLiveShrineIncenseAuraOverhaul.BlessingMoteCount, overhaul.BlessingMoteRendererCount);

                Vector3 origin = new Vector3(3.5f, 2.0f, 0.0f);
                overhaul.SetShrineAuraActive(true, origin);

                Assert.IsTrue(overhaul.IsShrineAuraActive);
                float initialIncense0Y = overhaul.GetIncenseRibbonRenderer(0).transform.position.y;
                Vector3 initialMote0Pos = overhaul.GetBlessingMoteRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.50f);

                Assert.Greater(overhaul.GetIncenseRibbonRenderer(0).transform.position.y, initialIncense0Y);
                Assert.AreNotEqual(initialMote0Pos, overhaul.GetBlessingMoteRenderer(0).transform.position);

                for (int i = 0; i < overhaul.IncenseRibbonRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetIncenseRibbonRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    if (sr.enabled)
                    {
                        AssertQuantized(sr.transform.position);
                    }
                }

                for (int i = 0; i < overhaul.BlessingMoteRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetBlessingMoteRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.SetShrineAuraActive(false, origin);

                Assert.IsFalse(overhaul.IsShrineAuraActive);
                for (int i = 0; i < overhaul.IncenseRibbonRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetIncenseRibbonRenderer(i).enabled);
                }

                for (int i = 0; i < overhaul.BlessingMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetBlessingMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveShrineIncenseAuraOverhaul.ReleaseCachedSprites();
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
