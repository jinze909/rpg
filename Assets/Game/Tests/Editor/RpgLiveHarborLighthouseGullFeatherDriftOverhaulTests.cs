using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborLighthouseGullFeatherDriftOverhaulTests
    {
        [Test]
        public void LighthouseGullFeatherDrift_StartsDormant_DriftsPixelSnappedFeathers_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("LighthouseGullFeatherTestHost");
            try
            {
                RpgLiveHarborLighthouseGullFeatherDriftOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborLighthouseGullFeatherDriftOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsFeatherDriftActive);
                Assert.AreEqual(RpgLiveHarborLighthouseGullFeatherDriftOverhaul.FeatherCount, overhaul.FeatherRendererCount);
                Assert.AreEqual(0, overhaul.ActiveFeatherCount);
                Assert.AreEqual(RpgLiveHarborLighthouseGullFeatherDriftOverhaul.MoteCount, overhaul.MoteRendererCount);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);

                Vector3 rawOrigin = new Vector3(3.67f, 4.11f, 0f);
                overhaul.SetFeatherDriftActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsFeatherDriftActive);
                Assert.AreEqual(RpgLiveHarborLighthouseGullFeatherDriftOverhaul.FeatherCount, overhaul.ActiveFeatherCount);
                Assert.AreEqual(RpgLiveHarborLighthouseGullFeatherDriftOverhaul.MoteCount, overhaul.ActiveMoteCount);

                float initialFeatherY = overhaul.FeatherRenderers[0].transform.position.y;

                overhaul.StepFeatherDrift(0.45f);

                Assert.IsTrue(overhaul.IsFeatherDriftActive);
                Assert.Less(overhaul.FeatherRenderers[0].transform.position.y, initialFeatherY);

                for (int i = 0; i < overhaul.FeatherRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.FeatherRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborLighthouseGullFeatherDriftOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                for (int i = 0; i < overhaul.MoteRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.MoteRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborLighthouseGullFeatherDriftOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetFeatherDriftActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsFeatherDriftActive);
                Assert.AreEqual(0, overhaul.ActiveFeatherCount);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborLighthouseGullFeatherDriftOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
