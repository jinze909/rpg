using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatFireballEmberBurstOverhaulTests
    {
        [Test]
        public void FireballEmberBurst_StartsDormant_ExpandsPixelSnappedEmbers_AndReturnsDormant()
        {
            GameObject host = new GameObject("FireballEmberBurstTestHost");
            try
            {
                RpgLiveCombatFireballEmberBurstOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatFireballEmberBurstOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsFireballBurstActive);
                Assert.AreEqual(RpgLiveCombatFireballEmberBurstOverhaul.EmberCount, overhaul.EmberRendererCount);
                Assert.AreEqual(0, overhaul.ActiveEmberCount);

                Vector3 rawOrigin = new Vector3(-0.79f, 1.33f, 0f);
                overhaul.TriggerFireballBurst(rawOrigin, 0.5f);

                Assert.IsTrue(overhaul.IsFireballBurstActive);
                Assert.NotNull(overhaul.CoreBurstRenderer);
                Assert.IsTrue(overhaul.CoreBurstRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CoreBurstRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatFireballEmberBurstOverhaul.EmberCount, overhaul.ActiveEmberCount);

                Vector3 expectedOrigin = RpgLiveCombatFireballEmberBurstOverhaul.QuantizeToPixelGrid(rawOrigin);
                float initialEmberDist = Vector2.Distance(
                    overhaul.EmberRenderers[0].transform.position,
                    expectedOrigin);

                overhaul.StepFireballBurst(0.24f);

                Assert.IsTrue(overhaul.IsFireballBurstActive);
                float midEmberDist = Vector2.Distance(
                    overhaul.EmberRenderers[0].transform.position,
                    expectedOrigin);
                Assert.Greater(midEmberDist, initialEmberDist);

                for (int i = 0; i < overhaul.EmberRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.EmberRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatFireballEmberBurstOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepFireballBurst(0.32f);

                Assert.IsFalse(overhaul.IsFireballBurstActive);
                Assert.IsFalse(overhaul.CoreBurstRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveEmberCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatFireballEmberBurstOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
