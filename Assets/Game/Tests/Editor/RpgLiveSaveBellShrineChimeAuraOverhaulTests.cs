using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSaveBellShrineChimeAuraOverhaulTests
    {
        [Test]
        public void SaveShrineAura_StartsDormant_RisesPixelSnappedMotes_AndReturnsDormant()
        {
            GameObject host = new GameObject("SaveShrineAuraTestHost");
            try
            {
                RpgLiveSaveBellShrineChimeAuraOverhaul overhaul =
                    host.AddComponent<RpgLiveSaveBellShrineChimeAuraOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsSaveAuraActive);
                Assert.AreEqual(RpgLiveSaveBellShrineChimeAuraOverhaul.MoteCount, overhaul.MoteRendererCount);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);

                Vector3 rawOrigin = new Vector3(-1.27f, 0.71f, 0f);
                overhaul.TriggerSaveShrineAura(rawOrigin, 0.8f);

                Assert.IsTrue(overhaul.IsSaveAuraActive);
                Assert.NotNull(overhaul.CrestRenderer);
                Assert.IsTrue(overhaul.CrestRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CrestRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveSaveBellShrineChimeAuraOverhaul.MoteCount, overhaul.ActiveMoteCount);

                float initialMoteY = overhaul.MoteRenderers[0].transform.position.y;

                overhaul.StepSaveShrineAura(0.35f);

                Assert.IsTrue(overhaul.IsSaveAuraActive);
                Assert.Greater(overhaul.MoteRenderers[0].transform.position.y, initialMoteY);

                for (int i = 0; i < overhaul.MoteRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.MoteRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveSaveBellShrineChimeAuraOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepSaveShrineAura(0.50f);

                Assert.IsFalse(overhaul.IsSaveAuraActive);
                Assert.IsFalse(overhaul.CrestRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveSaveBellShrineChimeAuraOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
