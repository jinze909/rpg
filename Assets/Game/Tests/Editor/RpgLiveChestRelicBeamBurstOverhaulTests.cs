using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveChestRelicBeamBurstOverhaulTests
    {
        [Test]
        public void TriggerChestRelicBurst_RendersPointFilteredBeamAndQuantizedGlints_AndExpiresCleanly()
        {
            var host = new GameObject("ChestRelicBeamTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveChestRelicBeamBurstOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveChestRelicBeamBurstOverhaul.GlintCount, overhaul.GlintRendererCount);

                Vector3 origin = new Vector3(-2.0f, 1.0f, 0.0f);
                overhaul.TriggerChestRelicBurst(origin, 0.95f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.RelicBeamRenderer);
                Assert.IsTrue(overhaul.RelicBeamRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.RelicBeamRenderer.sprite.texture.filterMode);

                float initialGlint0Y = overhaul.GetGlintRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.28f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.GetGlintRenderer(0).transform.position.y, initialGlint0Y);
                AssertQuantized(overhaul.RelicBeamRenderer.transform.position);

                int enabledGlints = 0;
                for (int i = 0; i < overhaul.GlintRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetGlintRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    if (sr.enabled)
                    {
                        enabledGlints++;
                        AssertQuantized(sr.transform.position);
                    }
                }

                Assert.GreaterOrEqual(enabledGlints, 3);

                overhaul.AdvanceEffect(0.80f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.RelicBeamRenderer.enabled);
                for (int i = 0; i < overhaul.GlintRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetGlintRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveChestRelicBeamBurstOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesBeamAndGlints()
        {
            var host = new GameObject("ChestRelicBeamStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveChestRelicBeamBurstOverhaul>();

                overhaul.TriggerChestRelicBurst(Vector3.zero, 0.95f);
                overhaul.AdvanceEffect(0.20f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.RelicBeamRenderer.enabled);
                for (int i = 0; i < overhaul.GlintRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetGlintRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveChestRelicBeamBurstOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 pos)
        {
            const float step = 1f / 16f;
            float snappedX = Mathf.Round(pos.x / step) * step;
            float snappedY = Mathf.Round(pos.y / step) * step;
            Assert.AreEqual(snappedX, pos.x, 1e-4f);
            Assert.AreEqual(snappedY, pos.y, 1e-4f);
        }
    }
}
