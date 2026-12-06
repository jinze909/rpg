using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveClocktowerBellChimeWaveOverhaulTests
    {
        [Test]
        public void BellChimeWave_StartsDormant_ExpandsRingsAndDriftsPixelSnappedMotes_ThenReturnsDormant()
        {
            GameObject host = new GameObject("ClocktowerBellChimeTestHost");
            try
            {
                RpgLiveClocktowerBellChimeWaveOverhaul overhaul =
                    host.AddComponent<RpgLiveClocktowerBellChimeWaveOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so check boolean/count invariants only.
                Assert.IsFalse(overhaul.IsBellChimeActive);
                Assert.AreEqual(RpgLiveClocktowerBellChimeWaveOverhaul.RingCount, overhaul.ChimeRingCount);
                Assert.AreEqual(0, overhaul.ActiveRingCount);
                Assert.AreEqual(RpgLiveClocktowerBellChimeWaveOverhaul.MoteCount, overhaul.MoteRendererCount);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);

                Vector3 rawOrigin = new Vector3(-2.31f, 4.19f, 0f);
                overhaul.TriggerBellChime(rawOrigin, 1.0f);

                Assert.IsTrue(overhaul.IsBellChimeActive);
                Assert.AreEqual(RpgLiveClocktowerBellChimeWaveOverhaul.RingCount, overhaul.ActiveRingCount);
                Assert.AreEqual(RpgLiveClocktowerBellChimeWaveOverhaul.MoteCount, overhaul.ActiveMoteCount);

                Vector3 expectedOrigin = RpgLiveClocktowerBellChimeWaveOverhaul.QuantizeToPixelGrid(rawOrigin);
                float initialRingScale = overhaul.ChimeRingRenderers[0].transform.localScale.x;
                float initialMoteY = overhaul.MoteRenderers[0].transform.position.y;

                Assert.AreEqual(expectedOrigin.x, overhaul.ChimeRingRenderers[0].transform.position.x, 0.0001f);
                Assert.AreEqual(expectedOrigin.y, overhaul.ChimeRingRenderers[0].transform.position.y, 0.0001f);
                Assert.AreEqual(FilterMode.Point, overhaul.ChimeRingRenderers[0].sprite.texture.filterMode);

                overhaul.StepBellChime(0.45f);

                Assert.IsTrue(overhaul.IsBellChimeActive);
                Assert.Greater(overhaul.ChimeRingRenderers[0].transform.localScale.x, initialRingScale);
                Assert.Less(overhaul.MoteRenderers[0].transform.position.y, initialMoteY);

                for (int i = 0; i < overhaul.MoteRenderers.Length; i++)
                {
                    SpriteRenderer mote = overhaul.MoteRenderers[i];
                    Assert.NotNull(mote);
                    Assert.IsTrue(mote.enabled);
                    Assert.AreEqual(FilterMode.Point, mote.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveClocktowerBellChimeWaveOverhaul.QuantizeToPixelGrid(mote.transform.position);
                    Assert.AreEqual(snapped.x, mote.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, mote.transform.position.y, 0.0001f);
                }

                overhaul.StepBellChime(0.60f);

                Assert.IsFalse(overhaul.IsBellChimeActive);
                Assert.AreEqual(0, overhaul.ActiveRingCount);
                Assert.AreEqual(0, overhaul.ActiveMoteCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveClocktowerBellChimeWaveOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
