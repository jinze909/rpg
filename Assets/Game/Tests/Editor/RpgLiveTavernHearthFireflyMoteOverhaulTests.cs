using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveTavernHearthFireflyMoteOverhaulTests
    {
        [Test]
        public void TavernHearthGlow_StartsDormant_ActivatesPixelSnappedEmbers_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("TavernHearthGlowTestHost");
            try
            {
                RpgLiveTavernHearthFireflyMoteOverhaul overhaul =
                    host.AddComponent<RpgLiveTavernHearthFireflyMoteOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsHearthGlowActive);
                Assert.AreEqual(RpgLiveTavernHearthFireflyMoteOverhaul.EmberCount, overhaul.EmberRendererCount);
                Assert.AreEqual(0, overhaul.ActiveEmberCount);

                Vector3 rawOrigin = new Vector3(2.19f, 1.43f, 0f);
                overhaul.SetHearthGlowActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsHearthGlowActive);
                Assert.NotNull(overhaul.HearthGlowRenderer);
                Assert.IsTrue(overhaul.HearthGlowRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.HearthGlowRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveTavernHearthFireflyMoteOverhaul.EmberCount, overhaul.ActiveEmberCount);

                float initialEmberY = overhaul.EmberRenderers[0].transform.position.y;

                overhaul.StepHearthGlow(0.35f);

                Assert.IsTrue(overhaul.IsHearthGlowActive);
                Assert.Greater(overhaul.EmberRenderers[0].transform.position.y, initialEmberY);

                for (int i = 0; i < overhaul.EmberRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.EmberRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveTavernHearthFireflyMoteOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetHearthGlowActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsHearthGlowActive);
                Assert.IsFalse(overhaul.HearthGlowRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveEmberCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveTavernHearthFireflyMoteOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
