using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatShadowWispCurseRingOverhaulTests
    {
        [Test]
        public void ShadowCurseRing_StartsDormant_SpiralsPixelSnappedWispsInward_ThenReturnsDormant()
        {
            GameObject host = new GameObject("ShadowCurseRingTestHost");
            try
            {
                RpgLiveCombatShadowWispCurseRingOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatShadowWispCurseRingOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsShadowCurseActive);
                Assert.AreEqual(RpgLiveCombatShadowWispCurseRingOverhaul.WispCount, overhaul.WispRendererCount);
                Assert.AreEqual(0, overhaul.ActiveWispCount);

                Vector3 rawOrigin = new Vector3(1.19f, 2.07f, 0f);
                overhaul.TriggerShadowCurse(rawOrigin, 0.7f);

                Assert.IsTrue(overhaul.IsShadowCurseActive);
                Assert.NotNull(overhaul.CurseRingRenderer);
                Assert.IsTrue(overhaul.CurseRingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CurseRingRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatShadowWispCurseRingOverhaul.WispCount, overhaul.ActiveWispCount);

                Vector3 expectedOrigin = RpgLiveCombatShadowWispCurseRingOverhaul.QuantizeToPixelGrid(rawOrigin);
                float initialWispDist = Vector2.Distance(
                    overhaul.WispRenderers[0].transform.position,
                    expectedOrigin);

                overhaul.StepShadowCurse(0.32f);

                Assert.IsTrue(overhaul.IsShadowCurseActive);
                float midWispDist = Vector2.Distance(
                    overhaul.WispRenderers[0].transform.position,
                    expectedOrigin);
                Assert.Less(midWispDist, initialWispDist);

                for (int i = 0; i < overhaul.WispRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.WispRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatShadowWispCurseRingOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepShadowCurse(0.42f);

                Assert.IsFalse(overhaul.IsShadowCurseActive);
                Assert.IsFalse(overhaul.CurseRingRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveWispCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatShadowWispCurseRingOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
