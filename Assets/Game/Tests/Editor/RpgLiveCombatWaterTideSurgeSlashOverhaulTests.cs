using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatWaterTideSurgeSlashOverhaulTests
    {
        [Test]
        public void WaterTideSurge_StartsDormant_SweepsPixelSnappedWaveAndSplashes_ThenReturnsDormant()
        {
            GameObject host = new GameObject("WaterTideSurgeTestHost");
            try
            {
                RpgLiveCombatWaterTideSurgeSlashOverhaul overhaul =
                    host.AddComponent<RpgLiveCombatWaterTideSurgeSlashOverhaul>();

                // Before trigger: EditMode AddComponent does not invoke Awake, so assert boolean/count invariants only.
                Assert.IsFalse(overhaul.IsWaterSurgeActive);
                Assert.AreEqual(RpgLiveCombatWaterTideSurgeSlashOverhaul.SplashCount, overhaul.SplashRendererCount);
                Assert.AreEqual(0, overhaul.ActiveSplashCount);

                Vector3 rawOrigin = new Vector3(0.67f, -1.19f, 0f);
                overhaul.TriggerWaterTideSurge(rawOrigin, 1f, 0.5f);

                Assert.IsTrue(overhaul.IsWaterSurgeActive);
                Assert.NotNull(overhaul.WaveCrestRenderer);
                Assert.IsTrue(overhaul.WaveCrestRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.WaveCrestRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatWaterTideSurgeSlashOverhaul.SplashCount, overhaul.ActiveSplashCount);

                float initialWaveX = overhaul.WaveCrestRenderer.transform.position.x;

                overhaul.StepWaterTideSurge(0.24f);

                Assert.IsTrue(overhaul.IsWaterSurgeActive);
                Assert.Greater(overhaul.WaveCrestRenderer.transform.position.x, initialWaveX);

                for (int i = 0; i < overhaul.SplashRenderers.Length; i++)
                {
                    SpriteRenderer sr = overhaul.SplashRenderers[i];
                    Assert.NotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);

                    Vector3 snapped = RpgLiveCombatWaterTideSurgeSlashOverhaul.QuantizeToPixelGrid(sr.transform.position);
                    Assert.AreEqual(snapped.x, sr.transform.position.x, 0.0001f);
                    Assert.AreEqual(snapped.y, sr.transform.position.y, 0.0001f);
                }

                overhaul.StepWaterTideSurge(0.30f);

                Assert.IsFalse(overhaul.IsWaterSurgeActive);
                Assert.IsFalse(overhaul.WaveCrestRenderer.enabled);
                Assert.AreEqual(0, overhaul.ActiveSplashCount);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatWaterTideSurgeSlashOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
