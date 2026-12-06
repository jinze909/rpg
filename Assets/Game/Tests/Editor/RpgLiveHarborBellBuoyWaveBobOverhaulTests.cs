using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborBellBuoyWaveBobOverhaulTests
    {
        [Test]
        public void HarborBellBuoy_StartsDormant_ExpandsPixelSnappedRipplesAndBeacon_ThenDeactivatesCleanly()
        {
            GameObject host = new GameObject("HarborBellBuoyTestHost");
            try
            {
                RpgLiveHarborBellBuoyWaveBobOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborBellBuoyWaveBobOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsBellBuoyActive);
                Assert.AreEqual(RpgLiveHarborBellBuoyWaveBobOverhaul.RippleCount, overhaul.RippleRendererCount);
                Assert.AreEqual(0, overhaul.ActiveRippleCount);

                Vector3 rawOrigin = new Vector3(-5.17f, -2.63f, 0f);
                overhaul.SetBellBuoyActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsBellBuoyActive);
                Assert.NotNull(overhaul.BeaconGlowRenderer);
                Assert.IsTrue(overhaul.BeaconGlowRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.BeaconGlowRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborBellBuoyWaveBobOverhaul.RippleCount, overhaul.ActiveRippleCount);

                float initialRippleScale = overhaul.RippleRenderers[0].transform.localScale.x;

                overhaul.StepBellBuoy(0.40f);

                Assert.IsTrue(overhaul.IsBellBuoyActive);
                Assert.AreNotEqual(initialRippleScale, overhaul.RippleRenderers[0].transform.localScale.x);

                Vector3 beaconSnapped = RpgLiveHarborBellBuoyWaveBobOverhaul.QuantizeToPixelGrid(
                    overhaul.BeaconGlowRenderer.transform.position);
                Assert.AreEqual(beaconSnapped.x, overhaul.BeaconGlowRenderer.transform.position.x, 0.0001f);
                Assert.AreEqual(beaconSnapped.y, overhaul.BeaconGlowRenderer.transform.position.y, 0.0001f);

                for (int i = 0; i < overhaul.RippleRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.RippleRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborBellBuoyWaveBobOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetBellBuoyActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsBellBuoyActive);
                Assert.IsFalse(overhaul.BeaconGlowRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveRippleCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborBellBuoyWaveBobOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
