using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatBarrierAegisHexOverhaulTests
    {
        [Test]
        public void AegisBarrierHex_StartsDormant_OrbitsPixelSnappedWards_AndReturnsDormant()
        {
            GameObject host = new GameObject("AegisBarrierHexTestHost");
            try
            {
                RpgLiveCombatBarrierAegisHexOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatBarrierAegisHexOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsAegisBarrierActive);
                Assert.AreEqual(RpgLiveCombatBarrierAegisHexOverhaul.WardCount, overhaul.WardRendererCount);
                Assert.AreEqual(0, overhaul.ActiveWardCount);

                Vector3 rawOrigin = new Vector3(-3.09f, 2.47f, 0f);
                overhaul.TriggerAegisBarrier(rawOrigin, 0.8f);

                Assert.IsTrue(overhaul.IsAegisBarrierActive);
                Assert.NotNull(overhaul.ShieldHexRenderer);
                Assert.IsTrue(overhaul.ShieldHexRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.ShieldHexRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatBarrierAegisHexOverhaul.WardCount, overhaul.ActiveWardCount);

                Vector3 initialWardPos = overhaul.WardRenderers[0].transform.position;

                overhaul.StepAegisBarrier(0.35f);

                Assert.IsTrue(overhaul.IsAegisBarrierActive);
                Assert.AreNotEqual(initialWardPos, overhaul.WardRenderers[0].transform.position);

                for (int i = 0; i < overhaul.WardRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.WardRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatBarrierAegisHexOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepAegisBarrier(0.50f);

                Assert.IsFalse(overhaul.IsAegisBarrierActive);
                Assert.IsFalse(overhaul.ShieldHexRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveWardCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatBarrierAegisHexOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
