using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborTideFoamCrestOverhaulTests
    {
        [Test]
        public void HarborTideFoamCrest_StartsDormant_ActivatesPixelSnappedSpray_AndDeactivatesCleanly()
        {
            GameObject host = new GameObject("HarborTideFoamCrestTestHost");
            try
            {
                RpgLiveHarborTideFoamCrestOverhaul overhaul =
                    host.AddComponent<RpgLiveHarborTideFoamCrestOverhaul>();

                // Before activation: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsTideFoamActive);
                Assert.AreEqual(RpgLiveHarborTideFoamCrestOverhaul.DropletCount, overhaul.DropletRendererCount);
                Assert.AreEqual(0, overhaul.ActiveDropletCount);

                Vector3 rawOrigin = new Vector3(5.23f, -3.11f, 0f);
                overhaul.SetTideFoamActive(true, rawOrigin);

                Assert.IsTrue(overhaul.IsTideFoamActive);
                Assert.NotNull(overhaul.FoamCrestRenderer);
                Assert.IsTrue(overhaul.FoamCrestRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.FoamCrestRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborTideFoamCrestOverhaul.DropletCount, overhaul.ActiveDropletCount);

                float initialCrestScaleX = overhaul.FoamCrestRenderer.transform.localScale.x;

                overhaul.StepTideFoam(0.45f);

                Assert.IsTrue(overhaul.IsTideFoamActive);
                Assert.AreNotEqual(initialCrestScaleX, overhaul.FoamCrestRenderer.transform.localScale.x);

                for (int i = 0; i < overhaul.DropletRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.DropletRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveHarborTideFoamCrestOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.SetTideFoamActive(false, rawOrigin);

                Assert.IsFalse(overhaul.IsTideFoamActive);
                Assert.IsFalse(overhaul.FoamCrestRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveDropletCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveHarborTideFoamCrestOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
