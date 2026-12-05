using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveLowHpEdgePulseWarningOverhaulTests
    {
        [Test]
        public void SafeOrZeroHpStaysCompletelyHiddenAndNeverBlocksRaycasts()
        {
            var host = new GameObject("LowHpSafeTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveLowHpEdgePulseWarningOverhaul>();
                overhaul.SetHpRatio(1.0f);
                Assert.That(overhaul.IsWarningActive, Is.False);
                Assert.That(overhaul.WarningAlpha, Is.EqualTo(0f));

                overhaul.SetHpRatio(0.30f);
                Assert.That(overhaul.IsWarningActive, Is.False);

                overhaul.SetHpRatio(0.0f);
                Assert.That(overhaul.IsWarningActive, Is.False);

                foreach (Graphic g in host.GetComponentsInChildren<Graphic>(true))
                    Assert.That(g.raycastTarget, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveLowHpEdgePulseWarningOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void CriticalHpActivatesBoundedPulseAndClearsWhenHealed()
        {
            var host = new GameObject("LowHpCriticalTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveLowHpEdgePulseWarningOverhaul>();
                overhaul.SetHpRatio(0.15f);
                Assert.That(overhaul.IsWarningActive, Is.True);
                Assert.That(overhaul.WarningAlpha, Is.GreaterThan(0.05f).And.LessThanOrEqualTo(RpgLiveLowHpEdgePulseWarningOverhaul.MaxWarningAlpha));

                overhaul.StepPulse(0.35f);
                Assert.That(overhaul.IsWarningActive, Is.True);
                Assert.That(overhaul.WarningAlpha, Is.LessThanOrEqualTo(RpgLiveLowHpEdgePulseWarningOverhaul.MaxWarningAlpha));

                overhaul.SetHpRatio(0.60f);
                Assert.That(overhaul.IsWarningActive, Is.False);
                Assert.That(overhaul.WarningAlpha, Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveLowHpEdgePulseWarningOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void EvaluateWarningAlphaIncreasesWithSeverityAndStaysWithinCap()
        {
            float mild = RpgLiveLowHpEdgePulseWarningOverhaul.EvaluateWarningAlpha(0.25f, 0.34f);
            float severe = RpgLiveLowHpEdgePulseWarningOverhaul.EvaluateWarningAlpha(0.05f, 0.34f);

            Assert.That(mild, Is.GreaterThan(0f));
            Assert.That(severe, Is.GreaterThan(mild));
            Assert.That(severe, Is.LessThanOrEqualTo(RpgLiveLowHpEdgePulseWarningOverhaul.MaxWarningAlpha));
        }
    }
}
