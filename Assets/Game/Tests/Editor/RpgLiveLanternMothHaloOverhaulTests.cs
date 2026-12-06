using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveLanternMothHaloOverhaulTests
    {
        [Test]
        public void SetLanternMothsActive_RendersPointFilteredHaloAndQuantizedOrbitingMoths_AndDisablesCleanly()
        {
            var host = new GameObject("LanternMothHaloTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveLanternMothHaloOverhaul>();

                Assert.IsFalse(overhaul.IsLanternMothsActive);
                Assert.AreEqual(RpgLiveLanternMothHaloOverhaul.MothCount, overhaul.MothRendererCount);

                Vector3 origin = new Vector3(2.0f, 3.0f, 0.0f);
                overhaul.SetLanternMothsActive(true, origin);

                Assert.IsTrue(overhaul.IsLanternMothsActive);
                Assert.IsNotNull(overhaul.LanternHaloRenderer);
                Assert.IsTrue(overhaul.LanternHaloRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.LanternHaloRenderer.sprite.texture.filterMode);

                Vector3 initialMoth0Pos = overhaul.GetMothRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.40f);

                Assert.AreNotEqual(initialMoth0Pos, overhaul.GetMothRenderer(0).transform.position);
                AssertQuantized(overhaul.LanternHaloRenderer.transform.position);

                for (int i = 0; i < overhaul.MothRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetMothRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.SetLanternMothsActive(false, origin);

                Assert.IsFalse(overhaul.IsLanternMothsActive);
                Assert.IsFalse(overhaul.LanternHaloRenderer.enabled);
                for (int i = 0; i < overhaul.MothRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetMothRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveLanternMothHaloOverhaul.ReleaseCachedSprites();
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
