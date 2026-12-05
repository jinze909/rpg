using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveFootstepWaterRippleOverhaulTests
    {
        [Test]
        public void IsWetSurfaceNameMatchesWetTokensAndIgnoresDryStoneAndUi()
        {
            Assert.That(RpgLiveFootstepWaterRippleOverhaul.IsWetSurfaceName("Harbor_RainPuddle_01"), Is.True);
            Assert.That(RpgLiveFootstepWaterRippleOverhaul.IsWetSurfaceName("Soundwell_TideShore"), Is.True);
            Assert.That(RpgLiveFootstepWaterRippleOverhaul.IsWetSurfaceName("DockPier_Planks"), Is.True);
            Assert.That(RpgLiveFootstepWaterRippleOverhaul.IsWetSurfaceName("DryCobblePath"), Is.False);
            Assert.That(RpgLiveFootstepWaterRippleOverhaul.IsWetSurfaceName("TitleScreenCanvas"), Is.False);
        }

        [Test]
        public void SpawnRippleCreatesPointFilteredExpandingRingAndExpiresCleanly()
        {
            var host = new GameObject("FootstepRippleHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveFootstepWaterRippleOverhaul>();
                Assert.That(overhaul.ActiveRippleCount, Is.EqualTo(0));

                Assert.That(overhaul.SpawnRipple(new Vector3(1.13f, -0.44f, 0f), 0, 4, 0.50f), Is.True);
                Assert.That(overhaul.ActiveRippleCount, Is.EqualTo(1));

                var sr = host.GetComponentInChildren<SpriteRenderer>(true);
                Assert.That(sr, Is.Not.Null);
                Assert.That(sr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                float initialScale = sr.transform.localScale.x;

                overhaul.StepRipples(0.25f);
                Assert.That(overhaul.ActiveRippleCount, Is.EqualTo(1));
                Assert.That(sr.transform.localScale.x, Is.GreaterThan(initialScale));

                overhaul.StepRipples(0.30f);
                Assert.That(overhaul.ActiveRippleCount, Is.EqualTo(0));
                Assert.That(sr.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveFootstepWaterRippleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void PoolCapsAtMaxPooledRipplesAndClearActiveRipplesHidesAllSlots()
        {
            var host = new GameObject("FootstepRipplePoolHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveFootstepWaterRippleOverhaul>();
                for (int i = 0; i < RpgLiveFootstepWaterRippleOverhaul.MaxPooledRipples + 4; i++)
                {
                    Assert.That(overhaul.SpawnRipple(new Vector3(i * 0.5f, 0f, 0f)), Is.True);
                }

                Assert.That(overhaul.PooledSlotCount, Is.EqualTo(RpgLiveFootstepWaterRippleOverhaul.MaxPooledRipples));
                Assert.That(overhaul.ActiveRippleCount, Is.EqualTo(RpgLiveFootstepWaterRippleOverhaul.MaxPooledRipples));

                overhaul.ClearActiveRipples();
                Assert.That(overhaul.ActiveRippleCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveFootstepWaterRippleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void InvalidCoordinatesAndTimersNeverAllocateOrCorruptVisibleRipple()
        {
            var host = new GameObject("FootstepRippleInvalidInputHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveFootstepWaterRippleOverhaul>();
                Assert.That(overhaul.SpawnRipple(new Vector3(float.NaN, 1f, 0f)), Is.False);
                Assert.That(overhaul.SpawnRipple(new Vector3(0f, float.PositiveInfinity, 0f)), Is.False);
                Assert.That(overhaul.SpawnRipple(new Vector3(0f, 1f, float.NegativeInfinity)), Is.False);
                Assert.That(overhaul.SpawnRipple(new Vector3(float.MaxValue, 1f, 0f)), Is.False);
                Assert.That(overhaul.SpawnRipple(Vector3.zero, durationSeconds: float.NaN), Is.False);
                Assert.That(overhaul.SpawnRipple(Vector3.zero, durationSeconds: float.PositiveInfinity), Is.False);
                Assert.That(overhaul.PooledSlotCount, Is.Zero);

                Assert.That(overhaul.SpawnRipple(Vector3.one, durationSeconds: 0.5f), Is.True);
                var renderer = host.GetComponentInChildren<SpriteRenderer>(true);
                float originalScale = renderer.transform.localScale.x;
                overhaul.StepRipples(float.NaN);
                overhaul.StepRipples(float.PositiveInfinity);
                overhaul.StepRipples(-1f);
                Assert.That(overhaul.ActiveRippleCount, Is.EqualTo(1));
                Assert.That(renderer.transform.localScale.x, Is.EqualTo(originalScale));
                overhaul.StepRipples(0.5f);
                Assert.That(overhaul.ActiveRippleCount, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveFootstepWaterRippleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void EvaluateQuantizedRippleAlphaDecreasesMonotonicallyToZero()
        {
            float start = RpgLiveFootstepWaterRippleOverhaul.EvaluateQuantizedRippleAlpha(0.0f);
            float mid = RpgLiveFootstepWaterRippleOverhaul.EvaluateQuantizedRippleAlpha(0.5f);
            float end = RpgLiveFootstepWaterRippleOverhaul.EvaluateQuantizedRippleAlpha(1.0f);

            Assert.That(start, Is.GreaterThan(mid));
            Assert.That(mid, Is.GreaterThan(end));
            Assert.That(end, Is.EqualTo(0.0f));
        }
    }
}
