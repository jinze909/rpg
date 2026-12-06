using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatVenomBubbleMistOverhaulTests
    {
        [Test]
        public void TriggerVenomTick_RendersPointFilteredMistAndQuantizedBubbles_AndExpiresCleanly()
        {
            var host = new GameObject("CombatVenomBubbleMistTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatVenomBubbleMistOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveCombatVenomBubbleMistOverhaul.VenomBubbleCount, overhaul.VenomBubbleRendererCount);

                Vector3 origin = new Vector3(-1.0f, 1.5f, 0.0f);
                overhaul.TriggerVenomTick(origin, 0.85f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.MistRingRenderer);
                Assert.IsTrue(overhaul.MistRingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.MistRingRenderer.sprite.texture.filterMode);

                float initialBubble0Y = overhaul.GetVenomBubbleRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.GetVenomBubbleRenderer(0).transform.position.y, initialBubble0Y);
                AssertQuantized(overhaul.MistRingRenderer.transform.position);

                for (int i = 0; i < overhaul.VenomBubbleRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetVenomBubbleRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.70f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.MistRingRenderer.enabled);
                for (int i = 0; i < overhaul.VenomBubbleRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetVenomBubbleRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatVenomBubbleMistOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesMistAndBubbles()
        {
            var host = new GameObject("CombatVenomStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatVenomBubbleMistOverhaul>();

                overhaul.TriggerVenomTick(Vector3.zero, 0.85f);
                overhaul.AdvanceEffect(0.20f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.MistRingRenderer.enabled);
                for (int i = 0; i < overhaul.VenomBubbleRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetVenomBubbleRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCombatVenomBubbleMistOverhaul.ReleaseCachedSprites();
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
