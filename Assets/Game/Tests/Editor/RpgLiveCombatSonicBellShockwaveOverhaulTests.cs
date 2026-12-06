using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatSonicBellShockwaveOverhaulTests
    {
        [Test]
        public void SonicBellShockwave_StartsDormant_ExpandsRingsAndRisesPixelSnappedNotes_ThenReturnsDormant()
        {
            GameObject host = new GameObject("SonicBellShockwaveTestHost");
            try
            {
                RpgLiveCombatSonicBellShockwaveOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatSonicBellShockwaveOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsShockwaveActive);
                Assert.AreEqual(RpgLiveCombatSonicBellShockwaveOverhaul.RingCount, overhaul.RingRendererCount);
                Assert.AreEqual(0, overhaul.ActiveRingCount);
                Assert.AreEqual(RpgLiveCombatSonicBellShockwaveOverhaul.NoteCount, overhaul.NoteRendererCount);
                Assert.AreEqual(0, overhaul.ActiveNoteCount);

                Vector3 rawOrigin = new Vector3(-1.31f, 0.87f, 0f);
                overhaul.TriggerSonicShockwave(rawOrigin, 0.7f);

                Assert.IsTrue(overhaul.IsShockwaveActive);
                Assert.AreEqual(RpgLiveCombatSonicBellShockwaveOverhaul.RingCount, overhaul.ActiveRingCount);
                Assert.AreEqual(RpgLiveCombatSonicBellShockwaveOverhaul.NoteCount, overhaul.ActiveNoteCount);
                Assert.AreEqual(FilterMode.Point, overhaul.RingRenderers[0].sprite.texture.filterMode);

                float initialRingScale = overhaul.RingRenderers[0].transform.localScale.x;
                float initialNoteY = overhaul.NoteRenderers[0].transform.position.y;

                overhaul.StepSonicShockwave(0.32f);

                Assert.IsTrue(overhaul.IsShockwaveActive);
                Assert.Greater(overhaul.RingRenderers[0].transform.localScale.x, initialRingScale);
                Assert.Greater(overhaul.NoteRenderers[0].transform.position.y, initialNoteY);

                for (int i = 0; i < overhaul.NoteRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.NoteRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatSonicBellShockwaveOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepSonicShockwave(0.42f);

                Assert.IsFalse(overhaul.IsShockwaveActive);
                Assert.AreEqual(0, overhaul.ActiveRingCount);
                Assert.AreEqual(0, overhaul.ActiveNoteCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatSonicBellShockwaveOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
