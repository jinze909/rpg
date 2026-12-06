using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborSeagullGlideWingbeatOverhaulTests
    {
        [Test]
        public void HarborSeagulls_AreDormantByDefault_GlideAndFlapOnPixelGrid_AndClearCleanly()
        {
            var host = new GameObject("HarborSeagullTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveHarborSeagullGlideWingbeatOverhaul>();
                Assert.IsFalse(overhaul.IsSeagullsActive);
                Assert.AreEqual(2, overhaul.GullRendererCount);

                overhaul.SetSeagullsActive(true, new Vector3(-0.83f, 1.37f, 0f));
                Assert.IsTrue(overhaul.IsSeagullsActive);
                for (int i = 0; i < overhaul.GullRendererCount; i++)
                {
                    var gull = overhaul.GetGullRenderer(i);
                    Assert.IsNotNull(gull);
                    Assert.IsTrue(gull.enabled);
                    Assert.AreEqual(FilterMode.Point, gull.sprite.texture.filterMode);
                }

                overhaul.StepSimulation(0.65f);
                for (int i = 0; i < overhaul.GullRendererCount; i++)
                {
                    Vector3 pos = overhaul.GetGullRenderer(i).transform.position;
                    Assert.AreEqual(Mathf.Round(pos.x * 16f) / 16f, pos.x, 1e-4f);
                    Assert.AreEqual(Mathf.Round(pos.y * 16f) / 16f, pos.y, 1e-4f);
                }

                overhaul.ClearSeagulls();
                Assert.IsFalse(overhaul.IsSeagullsActive);
                for (int i = 0; i < overhaul.GullRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetGullRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborSeagullGlideWingbeatOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
