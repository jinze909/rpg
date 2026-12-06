using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatFocusChargeAuraOverhaulTests
    {
        [Test]
        public void FocusChargeAura_IsDormantByDefault_TriggersRingAndWisps_SnapsToPixelGrid_AndClearsCleanly()
        {
            var host = new GameObject("FocusChargeAuraTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatFocusChargeAuraOverhaul>();
                Assert.IsFalse(overhaul.IsCharging);
                Assert.AreEqual(4, overhaul.WispRendererCount);

                overhaul.TriggerFocusCharge(new Vector3(-1.37f, 2.63f, 0f), 1.1f);
                Assert.IsTrue(overhaul.IsCharging);
                Assert.IsNotNull(overhaul.RingRenderer);
                Assert.IsTrue(overhaul.RingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.RingRenderer.sprite.texture.filterMode);

                for (int i = 0; i < overhaul.WispRendererCount; i++)
                {
                    var wisp = overhaul.GetWispRenderer(i);
                    Assert.IsNotNull(wisp);
                    Assert.IsTrue(wisp.enabled);
                    Assert.AreEqual(FilterMode.Point, wisp.sprite.texture.filterMode);
                }

                overhaul.StepSimulation(0.35f);
                Vector3 ringPos = overhaul.RingRenderer.transform.position;
                Assert.AreEqual(Mathf.Round(ringPos.x * 16f) / 16f, ringPos.x, 1e-4f);
                Assert.AreEqual(Mathf.Round(ringPos.y * 16f) / 16f, ringPos.y, 1e-4f);

                overhaul.StepSimulation(0.95f);
                Assert.IsFalse(overhaul.IsCharging);
                Assert.IsFalse(overhaul.RingRenderer.enabled);
                for (int i = 0; i < overhaul.WispRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetWispRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatFocusChargeAuraOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
