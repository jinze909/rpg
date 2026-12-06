using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveTidepoolFoamSparkleOverhaulTests
    {
        [Test]
        public void SetTidepoolActive_RendersPointFilteredQuantizedFoamAndSparkles_AndDisablesCleanly()
        {
            var host = new GameObject("TidepoolFoamSparkleTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveTidepoolFoamSparkleOverhaul>();

                Assert.IsFalse(overhaul.IsTidepoolActive);
                Assert.AreEqual(RpgLiveTidepoolFoamSparkleOverhaul.FoamCount, overhaul.FoamRendererCount);
                Assert.AreEqual(RpgLiveTidepoolFoamSparkleOverhaul.SparkleCount, overhaul.SparkleRendererCount);

                Vector3 origin = new Vector3(-1.5f, -2.0f, 0.0f);
                overhaul.SetTidepoolActive(true, origin);

                Assert.IsTrue(overhaul.IsTidepoolActive);
                Vector3 initialFoam0Pos = overhaul.GetFoamRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.55f);

                Assert.AreNotEqual(initialFoam0Pos, overhaul.GetFoamRenderer(0).transform.position);

                for (int i = 0; i < overhaul.FoamRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetFoamRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                for (int i = 0; i < overhaul.SparkleRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetSparkleRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.SetTidepoolActive(false, origin);

                Assert.IsFalse(overhaul.IsTidepoolActive);
                for (int i = 0; i < overhaul.FoamRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetFoamRenderer(i).enabled);
                }

                for (int i = 0; i < overhaul.SparkleRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSparkleRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveTidepoolFoamSparkleOverhaul.ReleaseCachedSprites();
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
