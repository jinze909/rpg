using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborStarlightWaterGlintOverhaulTests
    {
        [Test]
        public void HarborStarlightWaterGlint_StartsDormant_ActivatesPixelSnappedTwinkles_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("HarborStarlightWaterGlintTestHost");
            try
            {
                RpgLiveHarborStarlightWaterGlintOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborStarlightWaterGlintOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsStarlightGlintActive);
                Assert.AreEqual(RpgLiveHarborStarlightWaterGlintOverhaul.GlintCount, overhaul.GlintRendererCount);
                Assert.AreEqual(0, overhaul.ActiveGlintCount);

                Vector3 rawOrigin = new Vector3(-4.13f, -2.29f, 0f);
                overhaul.SetStarlightGlintActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsStarlightGlintActive);
                Assert.AreEqual(RpgLiveHarborStarlightWaterGlintOverhaul.GlintCount, overhaul.ActiveGlintCount);

                float initialAlpha = overhaul.GlintRenderers[0].color.a;

                overhaul.StepStarlightGlint(0.55f);

                Assert.IsTrue(overhaul.IsStarlightGlintActive);
                Assert.AreNotEqual(initialAlpha, overhaul.GlintRenderers[0].color.a);

                for (int i = 0; i < overhaul.GlintRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.GlintRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborStarlightWaterGlintOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetStarlightGlintActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsStarlightGlintActive);
                Assert.AreEqual(0, overhaul.ActiveGlintCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborStarlightWaterGlintOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
