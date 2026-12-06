using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatEarthquakeCrackDustOverhaulTests
    {
        [Test]
        public void EarthSlamFissure_StartsDormant_LiftsPixelSnappedDustPlumes_AndReturnsDormant()
        {
            GameObject host = new GameObject("EarthSlamFissureTestHost");
            try
            {
                RpgLiveCombatEarthquakeCrackDustOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatEarthquakeCrackDustOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsEarthSlamActive);
                Assert.AreEqual(RpgLiveCombatEarthquakeCrackDustOverhaul.PlumeCount, overhaul.PlumeRendererCount);
                Assert.AreEqual(0, overhaul.ActivePlumeCount);

                Vector3 rawOrigin = new Vector3(-2.11f, -0.43f, 0f);
                overhaul.TriggerEarthSlam(rawOrigin, 0.6f);

                Assert.IsTrue(overhaul.IsEarthSlamActive);
                Assert.NotNull(overhaul.FissureRenderer);
                Assert.IsTrue(overhaul.FissureRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.FissureRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatEarthquakeCrackDustOverhaul.PlumeCount, overhaul.ActivePlumeCount);

                float initialPlumeY = overhaul.PlumeRenderers[2].transform.position.y;

                overhaul.StepEarthSlam(0.28f);

                Assert.IsTrue(overhaul.IsEarthSlamActive);
                Assert.Greater(overhaul.PlumeRenderers[2].transform.position.y, initialPlumeY);

                for (int i = 0; i < overhaul.PlumeRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.PlumeRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatEarthquakeCrackDustOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepEarthSlam(0.36f);

                Assert.IsFalse(overhaul.IsEarthSlamActive);
                Assert.IsFalse(overhaul.FissureRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActivePlumeCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatEarthquakeCrackDustOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
