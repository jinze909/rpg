using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCoastalLanternFireflyDriftOverhaulTests
    {
        [Test]
        public void CoastalFireflies_AreDormantByDefault_DriftOnPixelGridWhenActive_AndClearCleanly()
        {
            var host = new GameObject("CoastalFireflyTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCoastalLanternFireflyDriftOverhaul>();
                Assert.IsFalse(overhaul.IsFirefliesActive);
                // Edit Mode may not invoke Awake. Dormant visuals must not draw.
                for (int i = 0; i < overhaul.FireflyRendererCount; i++)
                {
                    var sprite = overhaul.GetFireflyRenderer(i);
                    Assert.That(sprite == null || !sprite.enabled, Is.True);
                }

                overhaul.SetFirefliesActive(true, new Vector3(2.13f, -0.77f, 0f));
                Assert.IsTrue(overhaul.IsFirefliesActive);
                Assert.AreEqual(6, overhaul.FireflyRendererCount);
                for (int i = 0; i < overhaul.FireflyRendererCount; i++)
                {
                    var sr = overhaul.GetFireflyRenderer(i);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                }

                overhaul.StepSimulation(0.85f);
                for (int i = 0; i < overhaul.FireflyRendererCount; i++)
                {
                    Vector3 pos = overhaul.GetFireflyRenderer(i).transform.position;
                    Assert.AreEqual(Mathf.Round(pos.x * 16f) / 16f, pos.x, 1e-4f);
                    Assert.AreEqual(Mathf.Round(pos.y * 16f) / 16f, pos.y, 1e-4f);
                }

                overhaul.ClearFireflies();
                Assert.IsFalse(overhaul.IsFirefliesActive);
                for (int i = 0; i < overhaul.FireflyRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetFireflyRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCoastalLanternFireflyDriftOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
