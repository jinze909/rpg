using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatWindBladeGustArcOverhaulTests
    {
        [Test]
        public void WindBladeGustArc_StartsDormant_SweepsPixelSnappedCrescentAndStreaks_ThenReturnsDormant()
        {
            GameObject host = new GameObject("WindBladeGustTestHost");
            try
            {
                RpgLiveCombatWindBladeGustArcOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatWindBladeGustArcOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsWindBladeActive);
                Assert.AreEqual(RpgLiveCombatWindBladeGustArcOverhaul.StreakCount, overhaul.StreakRendererCount);
                Assert.AreEqual(0, overhaul.ActiveStreakCount);

                Vector3 rawOrigin = new Vector3(-1.43f, 0.59f, 0f);
                overhaul.TriggerWindBladeGust(rawOrigin, 1f, 0.5f);

                Assert.IsTrue(overhaul.IsWindBladeActive);
                Assert.NotNull(overhaul.CrescentRenderer);
                Assert.IsTrue(overhaul.CrescentRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CrescentRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatWindBladeGustArcOverhaul.StreakCount, overhaul.ActiveStreakCount);

                float initialCrescentX = overhaul.CrescentRenderer.transform.position.x;

                overhaul.StepWindBladeGust(0.22f);

                Assert.IsTrue(overhaul.IsWindBladeActive);
                Assert.Greater(overhaul.CrescentRenderer.transform.position.x, initialCrescentX);

                for (int i = 0; i < overhaul.StreakRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.StreakRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatWindBladeGustArcOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepWindBladeGust(0.32f);

                Assert.IsFalse(overhaul.IsWindBladeActive);
                Assert.IsFalse(overhaul.CrescentRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveStreakCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatWindBladeGustArcOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
