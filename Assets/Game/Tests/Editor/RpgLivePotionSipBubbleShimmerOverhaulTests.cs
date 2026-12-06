using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLivePotionSipBubbleShimmerOverhaulTests
    {
        [Test]
        public void TriggerPotionSip_ActivatesPointFilteredRingAndBubbles_LiftsQuantizedAndExpiresCleanly()
        {
            var host = new GameObject("PotionSipOverhaulTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLivePotionSipBubbleShimmerOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLivePotionSipBubbleShimmerOverhaul.BubbleCount, overhaul.BubbleRendererCount);

                Vector3 origin = new Vector3(2.0f, 1.0f, 0.0f);
                overhaul.TriggerPotionSip(origin, PotionTonicTint.VitalityEmerald, 0.85f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(PotionTonicTint.VitalityEmerald, overhaul.ActiveTint);
                Assert.IsNotNull(overhaul.ShimmerRingRenderer);
                Assert.IsTrue(overhaul.ShimmerRingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.ShimmerRingRenderer.sprite.texture.filterMode);

                float initialRingY = overhaul.ShimmerRingRenderer.transform.position.y;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.ShimmerRingRenderer.transform.position.y, initialRingY);
                AssertQuantized(overhaul.ShimmerRingRenderer.transform.position);

                int enabledBubbles = 0;
                for (int i = 0; i < overhaul.BubbleRendererCount; i++)
                {
                    SpriteRenderer bubble = overhaul.GetBubbleRenderer(i);
                    Assert.IsNotNull(bubble);
                    Assert.AreEqual(FilterMode.Point, bubble.sprite.texture.filterMode);
                    if (bubble.enabled)
                    {
                        enabledBubbles++;
                        AssertQuantized(bubble.transform.position);
                    }
                }

                Assert.GreaterOrEqual(enabledBubbles, 3);

                overhaul.AdvanceEffect(0.75f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.ShimmerRingRenderer.enabled);
                for (int i = 0; i < overhaul.BubbleRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetBubbleRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLivePotionSipBubbleShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerPotionSip_SupportsDistinctTonicTintsAndImmediateStop()
        {
            var host = new GameObject("PotionSipTintTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLivePotionSipBubbleShimmerOverhaul>();

                overhaul.TriggerPotionSip(Vector3.zero, PotionTonicTint.CrimsonElixir, 0.8f);
                overhaul.AdvanceEffect(0.15f);
                Color crimsonColor = overhaul.ShimmerRingRenderer.color;

                overhaul.TriggerPotionSip(Vector3.zero, PotionTonicTint.CeruleanFocus, 0.8f);
                overhaul.AdvanceEffect(0.15f);
                Color ceruleanColor = overhaul.ShimmerRingRenderer.color;

                Assert.Greater(crimsonColor.r, ceruleanColor.r);
                Assert.Greater(ceruleanColor.b, crimsonColor.b);

                overhaul.StopEffect();
                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.ShimmerRingRenderer.enabled);
                for (int i = 0; i < overhaul.BubbleRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetBubbleRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLivePotionSipBubbleShimmerOverhaul.ReleaseCachedSprites();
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
