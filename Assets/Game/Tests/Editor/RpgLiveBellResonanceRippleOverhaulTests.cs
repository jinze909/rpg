using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveBellResonanceRippleOverhaulTests
    {
        [Test]
        public void SpawnBellResonanceCreatesPointFilteredStaggeredRingsAndExpiresCleanly()
        {
            var host = new GameObject("BellRippleHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveBellResonanceRippleOverhaul>();
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(0));

                Assert.That(overhaul.SpawnBellResonance(new Vector3(0.5f, 1.25f, 0f), RpgBellResonanceTone.BrassChime, 0.80f), Is.True);
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(1));

                SpriteRenderer[] renderers = host.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(renderers.Length, Is.EqualTo(RpgLiveBellResonanceRippleOverhaul.RingsPerBurst));
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.That(renderers[i].sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                }

                float startScale = renderers[0].transform.localScale.x;
                overhaul.StepRipples(0.40f);
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(1));
                Assert.That(renderers[0].transform.localScale.x, Is.GreaterThan(startScale));

                overhaul.StepRipples(0.50f);
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveBellResonanceRippleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void PoolCapsAtMaxPooledBurstsAndClearActiveRipplesHidesAll()
        {
            var host = new GameObject("BellRipplePoolHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveBellResonanceRippleOverhaul>();
                for (int i = 0; i < RpgLiveBellResonanceRippleOverhaul.MaxPooledBursts + 3; i++)
                {
                    Assert.That(overhaul.SpawnBellResonance(new Vector3(i, 0f, 0f), RpgBellResonanceTone.FogEcho), Is.True);
                }

                Assert.That(overhaul.PooledSlotCount, Is.EqualTo(RpgLiveBellResonanceRippleOverhaul.MaxPooledBursts));
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(RpgLiveBellResonanceRippleOverhaul.MaxPooledBursts));

                overhaul.ClearActiveRipples();
                Assert.That(overhaul.ActiveBurstCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveBellResonanceRippleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StaggeredRingProgressAndQuantizedAlphaRemainBounded()
        {
            Assert.That(RpgLiveBellResonanceRippleOverhaul.EvaluateRingProgress(0.05f, 0, 3), Is.GreaterThan(0f));
            Assert.That(RpgLiveBellResonanceRippleOverhaul.EvaluateRingProgress(0.05f, 2, 3), Is.LessThan(0f));
            Assert.That(RpgLiveBellResonanceRippleOverhaul.EvaluateQuantizedEchoAlpha(0.10f), Is.GreaterThan(0.50f));
            Assert.That(RpgLiveBellResonanceRippleOverhaul.EvaluateQuantizedEchoAlpha(1.00f), Is.EqualTo(0.00f));
        }
    }
}
