using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveWaypointRunePulseOverhaulTests
    {
        [Test]
        public void TriggerWaypointPulse_ExpandsPointFilteredRuneRingAndLiftsQuantizedMotes_ThenExpiresCleanly()
        {
            var host = new GameObject("WaypointRunePulseTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveWaypointRunePulseOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveWaypointRunePulseOverhaul.RuneMoteCount, overhaul.RuneMoteRendererCount);

                Vector3 origin = new Vector3(-3.0f, 0.5f, 0.0f);
                overhaul.TriggerWaypointPulse(origin, 0.90f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.RuneRingRenderer);
                Assert.IsTrue(overhaul.RuneRingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.RuneRingRenderer.sprite.texture.filterMode);

                float initialRingScale = overhaul.RuneRingRenderer.transform.localScale.x;
                float initialMote0Y = overhaul.GetRuneMoteRenderer(0).transform.position.y;

                overhaul.AdvanceEffect(0.28f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.RuneRingRenderer.transform.localScale.x, initialRingScale);
                Assert.Greater(overhaul.GetRuneMoteRenderer(0).transform.position.y, initialMote0Y);
                AssertQuantized(overhaul.RuneRingRenderer.transform.position);

                for (int i = 0; i < overhaul.RuneMoteRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetRuneMoteRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.75f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.RuneRingRenderer.enabled);
                for (int i = 0; i < overhaul.RuneMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetRuneMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveWaypointRunePulseOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesRingAndMotes()
        {
            var host = new GameObject("WaypointRunePulseStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveWaypointRunePulseOverhaul>();

                overhaul.TriggerWaypointPulse(Vector3.zero, 0.90f);
                overhaul.AdvanceEffect(0.20f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.RuneRingRenderer.enabled);
                for (int i = 0; i < overhaul.RuneMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetRuneMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveWaypointRunePulseOverhaul.ReleaseCachedSprites();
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
