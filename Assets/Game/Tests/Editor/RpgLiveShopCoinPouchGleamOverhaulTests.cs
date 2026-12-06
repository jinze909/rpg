using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveShopCoinPouchGleamOverhaulTests
    {
        [Test]
        public void ShopCoinGleam_StartsDormant_LiftsPixelSnappedCoinAndGlints_ThenReturnsDormant()
        {
            GameObject host = new GameObject("ShopCoinGleamTestHost");
            try
            {
                RpgLiveShopCoinPouchGleamOverhaul overhaul =
                    host.AddComponent<RpgLiveShopCoinPouchGleamOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsCoinGleamActive);
                Assert.AreEqual(RpgLiveShopCoinPouchGleamOverhaul.GlintCount, overhaul.GlintRendererCount);
                Assert.AreEqual(0, overhaul.ActiveGlintCount);

                Vector3 rawOrigin = new Vector3(4.07f, 0.93f, 0f);
                overhaul.TriggerCoinGleam(rawOrigin, 0.7f);

                Assert.IsTrue(overhaul.IsCoinGleamActive);
                Assert.NotNull(overhaul.CoinRenderer);
                Assert.IsTrue(overhaul.CoinRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CoinRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveShopCoinPouchGleamOverhaul.GlintCount, overhaul.ActiveGlintCount);

                float initialCoinY = overhaul.CoinRenderer.transform.position.y;

                overhaul.StepCoinGleam(0.30f);

                Assert.IsTrue(overhaul.IsCoinGleamActive);
                Assert.Greater(overhaul.CoinRenderer.transform.position.y, initialCoinY);

                for (int i = 0; i < overhaul.GlintRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.GlintRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveShopCoinPouchGleamOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepCoinGleam(0.45f);

                Assert.IsFalse(overhaul.IsCoinGleamActive);
                Assert.IsFalse(overhaul.CoinRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveGlintCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveShopCoinPouchGleamOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
