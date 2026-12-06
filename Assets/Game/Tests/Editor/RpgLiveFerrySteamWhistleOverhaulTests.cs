using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveFerrySteamWhistleOverhaulTests
    {
        [Test]
        public void TriggerFerryWhistle_ExpandsPointFilteredRingAndLiftsQuantizedPuffs_ThenExpiresCleanly()
        {
            var host = new GameObject("FerrySteamWhistleTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveFerrySteamWhistleOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveFerrySteamWhistleOverhaul.SteamPuffCount, overhaul.SteamPuffRendererCount);

                Vector3 origin = new Vector3(2.0f, 1.5f, 0.0f);
                overhaul.TriggerFerryWhistle(origin, 1.00f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.WhistleRingRenderer);
                Assert.IsTrue(overhaul.WhistleRingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.WhistleRingRenderer.sprite.texture.filterMode);

                float initialRingScale = overhaul.WhistleRingRenderer.transform.localScale.x;
                float initialPuff0Y = overhaul.GetSteamPuffRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.28f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.WhistleRingRenderer.transform.localScale.x, initialRingScale);
                Assert.Greater(overhaul.GetSteamPuffRenderer(0).transform.position.y, initialPuff0Y);
                AssertQuantized(overhaul.WhistleRingRenderer.transform.position);

                for (int i = 0; i < overhaul.SteamPuffRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetSteamPuffRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.85f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.WhistleRingRenderer.enabled);
                for (int i = 0; i < overhaul.SteamPuffRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSteamPuffRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveFerrySteamWhistleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesRingAndPuffs()
        {
            var host = new GameObject("FerrySteamWhistleStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveFerrySteamWhistleOverhaul>();

                overhaul.TriggerFerryWhistle(Vector3.zero, 1.00f);
                overhaul.AdvanceEffect(0.20f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.WhistleRingRenderer.enabled);
                for (int i = 0; i < overhaul.SteamPuffRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSteamPuffRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveFerrySteamWhistleOverhaul.ReleaseCachedSprites();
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
