using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveRiverLanternWaterFloatGlowOverhaulTests
    {
        [Test]
        public void RiverLanterns_AreDormantByDefault_FloatWithReflectionsOnPixelGrid_AndClearCleanly()
        {
            var host = new GameObject("RiverLanternTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveRiverLanternWaterFloatGlowOverhaul>();
                Assert.IsFalse(overhaul.IsLanternsActive);
                Assert.AreEqual(3, overhaul.LanternRendererCount);

                overhaul.SetLanternsActive(true, new Vector3(1.57f, -2.19f, 0f));
                Assert.IsTrue(overhaul.IsLanternsActive);
                for (int i = 0; i < overhaul.LanternRendererCount; i++)
                {
                    var lantern = overhaul.GetLanternRenderer(i);
                    var refl = overhaul.GetReflectionRenderer(i);
                    Assert.IsNotNull(lantern);
                    Assert.IsNotNull(refl);
                    Assert.IsTrue(lantern.enabled);
                    Assert.IsTrue(refl.enabled);
                    Assert.AreEqual(FilterMode.Point, lantern.sprite.texture.filterMode);
                    Assert.AreEqual(FilterMode.Point, refl.sprite.texture.filterMode);
                }

                overhaul.StepSimulation(0.75f);
                for (int i = 0; i < overhaul.LanternRendererCount; i++)
                {
                    Vector3 pos = overhaul.GetLanternRenderer(i).transform.position;
                    Assert.AreEqual(Mathf.Round(pos.x * 16f) / 16f, pos.x, 1e-4f);
                    Assert.AreEqual(Mathf.Round(pos.y * 16f) / 16f, pos.y, 1e-4f);
                }

                overhaul.ClearLanterns();
                Assert.IsFalse(overhaul.IsLanternsActive);
                for (int i = 0; i < overhaul.LanternRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetLanternRenderer(i).enabled);
                    Assert.IsFalse(overhaul.GetReflectionRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveRiverLanternWaterFloatGlowOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
