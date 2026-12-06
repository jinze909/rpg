using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborFogLampHaloBeamOverhaulTests
    {
        [Test]
        public void HarborFogLampBeam_StartsDormant_DriftsPixelSnappedMist_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("HarborFogLampBeamTestHost");
            try
            {
                RpgLiveHarborFogLampHaloBeamOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborFogLampHaloBeamOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsFogLampActive);
                Assert.AreEqual(RpgLiveHarborFogLampHaloBeamOverhaul.MistCount, overhaul.MistRendererCount);
                Assert.AreEqual(0, overhaul.ActiveMistCount);

                Vector3 rawOrigin = new Vector3(-3.41f, 2.77f, 0f);
                overhaul.SetFogLampActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsFogLampActive);
                Assert.NotNull(overhaul.BeamConeRenderer);
                Assert.IsTrue(overhaul.BeamConeRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.BeamConeRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborFogLampHaloBeamOverhaul.MistCount, overhaul.ActiveMistCount);

                float initialMistX = overhaul.MistRenderers[0].transform.position.x;

                overhaul.StepFogLamp(0.45f);

                Assert.IsTrue(overhaul.IsFogLampActive);
                Assert.Greater(overhaul.MistRenderers[0].transform.position.x, initialMistX);

                for (int i = 0; i < overhaul.MistRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.MistRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborFogLampHaloBeamOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetFogLampActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsFogLampActive);
                Assert.IsFalse(overhaul.BeamConeRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveMistCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborFogLampHaloBeamOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
