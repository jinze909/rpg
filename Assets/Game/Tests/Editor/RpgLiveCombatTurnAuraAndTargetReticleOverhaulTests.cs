using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatTurnAuraAndTargetReticleOverhaulTests
    {
        [Test]
        public void IndicatorsStartHiddenUntilCombatActorOrTargetIsBound()
        {
            var host = new GameObject("CombatIndicatorsHiddenTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatTurnAuraAndTargetReticleOverhaul>();
                overhaul.EnsureVisualHierarchy();

                Assert.That(overhaul.IsAuraVisible, Is.False);
                Assert.That(overhaul.IsReticleVisible, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void BindingActorAndTargetShowsPointFilteredIndicatorsAndHidesOnClearOrDespawn()
        {
            var host = new GameObject("CombatIndicatorsBindTest");
            var hero = new GameObject("HeroActor", typeof(SpriteRenderer));
            var enemy = new GameObject("EnemyTarget", typeof(SpriteRenderer));
            hero.transform.position = new Vector3(-2f, 0f, 0f);
            enemy.transform.position = new Vector3(3f, 0.5f, 0f);
            hero.GetComponent<SpriteRenderer>().sortingOrder = 10;
            enemy.GetComponent<SpriteRenderer>().sortingOrder = 10;

            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatTurnAuraAndTargetReticleOverhaul>();
                overhaul.BindActiveTurnActor(hero.transform);
                overhaul.BindSelectedTarget(enemy.transform, RpgLiveTargetReticleTone.HostileAmberCrimson);
                overhaul.StepIndicators(0.25f);

                Assert.That(overhaul.IsAuraVisible, Is.True);
                Assert.That(overhaul.IsReticleVisible, Is.True);

                foreach (SpriteRenderer sr in host.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.That(sr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));

                // Destroying the target safely hides the reticle on the next step.
                Object.DestroyImmediate(enemy);
                enemy = null;
                overhaul.StepIndicators(0.10f);
                Assert.That(overhaul.IsReticleVisible, Is.False);
                Assert.That(overhaul.IsAuraVisible, Is.True);

                overhaul.ClearAll();
                Assert.That(overhaul.IsAuraVisible, Is.False);
            }
            finally
            {
                if (enemy != null)
                    Object.DestroyImmediate(enemy);
                Object.DestroyImmediate(hero);
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void PulseCurvesStayWithinCrispPixelScaleBounds()
        {
            for (float t = 0f; t <= 2f; t += 0.25f)
            {
                float aura = RpgLiveCombatTurnAuraAndTargetReticleOverhaul.EvaluateAuraPulseScale(t);
                float reticle = RpgLiveCombatTurnAuraAndTargetReticleOverhaul.EvaluateReticlePulseScale(t);

                Assert.That(aura, Is.GreaterThanOrEqualTo(0.93f).And.LessThanOrEqualTo(1.09f));
                Assert.That(reticle, Is.GreaterThanOrEqualTo(0.95f).And.LessThanOrEqualTo(1.09f));
            }
        }
    }
}
