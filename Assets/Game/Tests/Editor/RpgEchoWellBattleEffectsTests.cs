using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using Threat = Rpg.Runtime.OrkRoleEncounter.Threat;
using EnemyActionEffect = Rpg.Runtime.RpgEchoWellBattleEffects.EnemyActionEffect;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Each Echo Well battle moment wired by OrkRoleEncounter and the trial
    /// ORK step callback must start exactly its own procedural effect at the
    /// supplied world anchor, and nothing may start outside Play Mode.
    /// </summary>
    public sealed class RpgEchoWellBattleEffectsTests
    {
        private const float Pixel = 1f / 16f;

        [Test]
        public void ResolvedEnemyActions_PickAtMostOneEffect()
        {
            Assert.AreEqual(EnemyActionEffect.FocusCharge,
                RpgEchoWellBattleEffects.ResolveEnemyActionEffect(Threat.Gather, false, false));
            Assert.AreEqual(EnemyActionEffect.FocusCharge,
                RpgEchoWellBattleEffects.ResolveEnemyActionEffect(Threat.Gather, false, true),
                "Cover during Gather blocks nothing, so the beast still only charges.");
            Assert.AreEqual(EnemyActionEffect.None,
                RpgEchoWellBattleEffects.ResolveEnemyActionEffect(Threat.Lunge, false, false),
                "An uncovered lunge already has its claw slash, sparks and shake.");
            Assert.AreEqual(EnemyActionEffect.ShieldBlock,
                RpgEchoWellBattleEffects.ResolveEnemyActionEffect(Threat.Lunge, false, true));
            Assert.AreEqual(EnemyActionEffect.SonicShockwave,
                RpgEchoWellBattleEffects.ResolveEnemyActionEffect(Threat.Howl, false, false));
            Assert.AreEqual(EnemyActionEffect.ShieldBlock,
                RpgEchoWellBattleEffects.ResolveEnemyActionEffect(Threat.Howl, false, true),
                "A covered howl shows the guard instead of stacking the shockwave.");
            Assert.AreEqual(EnemyActionEffect.None,
                RpgEchoWellBattleEffects.ResolveEnemyActionEffect(Threat.Lunge, true, false));
            Assert.AreEqual(EnemyActionEffect.None,
                RpgEchoWellBattleEffects.ResolveEnemyActionEffect(Threat.Howl, true, true));
        }

        [Test]
        public void ExposedPunish_StartsCriticalStarburstOnTheBeast()
        {
            var go = new GameObject("EchoWellPunishStarburstHost");
            try
            {
                var effect = go.AddComponent<RpgLiveCombatCriticalImpactStarburstOverhaul>();
                Assert.IsFalse(effect.IsBurstActive);

                var beastCenter = new Vector3(45.03f, 28.71f, 0f);
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayExposedPunish(beastCenter, effect));

                Assert.IsTrue(effect.IsBurstActive);
                Transform star = go.transform.Find("CritImpactStarburst");
                Assert.IsNotNull(star);
                AssertOnPixel(Quantize(beastCenter), star.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCriticalImpactStarburstOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void CoveredHit_StartsShieldBlockOnTheVanguard()
        {
            var go = new GameObject("EchoWellCoverShieldHost");
            try
            {
                var effect = go.AddComponent<RpgLiveCombatShieldParrySparkOverhaul>();
                Assert.IsFalse(effect.IsGuardActive);

                Assert.IsTrue(RpgEchoWellBattleEffects.PlayCoveredHit(new Vector3(39f, 28.5625f, 0f), effect));

                Assert.IsTrue(effect.IsGuardActive);
                Transform shieldCrest = go.transform.Find("GuardShieldWardCrest");
                Assert.IsNotNull(shieldCrest);
                Assert.IsTrue(shieldCrest.GetComponent<SpriteRenderer>().enabled);
                // The crest is drawn 0.15 units above the anchored center.
                AssertOnPixel(Quantize(new Vector3(39f, 28.5625f + 0.15f, 0f)), shieldCrest.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatShieldParrySparkOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void Gather_StartsFocusChargeRingAtTheBeastFeet()
        {
            var go = new GameObject("EchoWellGatherChargeHost");
            try
            {
                var effect = go.AddComponent<RpgLiveCombatFocusChargeAuraOverhaul>();
                Assert.IsFalse(effect.IsCharging);

                var beastFeet = new Vector3(45f, 28f, 0f);
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayGatherCharge(beastFeet, effect));

                Assert.IsTrue(effect.IsCharging);
                Assert.IsTrue(effect.RingRenderer.enabled);
                // The ground ring sits two pixels below the anchored feet.
                AssertOnPixel(new Vector3(45f, 28f - 2f * Pixel, 0f), effect.RingRenderer.transform.position);
                Assert.AreEqual(RpgEchoWellBattleEffects.GroundRingSortingOrder, effect.RingRenderer.sortingOrder,
                    "The ground ring must sort under the beast sprite, not over its feet.");
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatFocusChargeAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void Howl_StartsSonicShockwaveFromTheBeast()
        {
            var go = new GameObject("EchoWellHowlShockwaveHost");
            try
            {
                var effect = go.AddComponent<RpgLiveCombatSonicBellShockwaveOverhaul>();
                Assert.IsFalse(effect.IsShockwaveActive);

                var beastCenter = new Vector3(45.02f, 28.55f, 0f);
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayHowlShockwave(beastCenter, effect));

                Assert.IsTrue(effect.IsShockwaveActive);
                Assert.AreEqual(RpgLiveCombatSonicBellShockwaveOverhaul.RingCount, effect.ActiveRingCount);
                AssertOnPixel(Quantize(beastCenter), effect.RingRenderers[0].transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatSonicBellShockwaveOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AcceptedInterrupt_StartsCounterFlashOnTheBeast()
        {
            var go = new GameObject("EchoWellInterruptCounterHost");
            try
            {
                var effect = go.AddComponent<RpgLiveCombatCounterattackFlashCrossOverhaul>();
                Assert.IsFalse(effect.IsFlashing);

                var beastCenter = new Vector3(45f, 28.5625f, 0f);
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayInterruptCounter(beastCenter, effect));

                Assert.IsTrue(effect.IsFlashing);
                Assert.IsTrue(effect.CrossRenderer.enabled);
                // The cross is drawn six pixels above the anchored center.
                AssertOnPixel(new Vector3(45f, 28.5625f + 6f * Pixel, 0f), effect.CrossRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCounterattackFlashCrossOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AcceptedHorizontalTrialStep_StartsDashTrailBehindTheRescuer()
        {
            var go = new GameObject("EchoWellStepTrailHost");
            try
            {
                var effect = go.AddComponent<RpgLiveCombatDodgeDashTrailOverhaul>();
                Assert.IsFalse(effect.IsEffectActive);

                var before = new Vector3(12f, 7f, 0f);
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayBattleStepTrail(before, Vector2.right, effect));

                Assert.IsTrue(effect.IsEffectActive);
                Assert.AreEqual(1f, effect.DashDirectionX, 1e-4f);
                SpriteRenderer nearest = effect.GetEchoRenderer(0);
                Assert.IsTrue(nearest.enabled);
                Assert.AreEqual(before.y + RpgEchoWellBattleEffects.CharacterCenterHeight,
                    nearest.transform.position.y, 1e-4f, "The trail runs through the sprite's center.");
                Assert.Less(nearest.transform.position.x, before.x,
                    "A rightward step leaves its afterimages to the left of where it began.");

                Assert.IsTrue(RpgEchoWellBattleEffects.PlayBattleStepTrail(before, Vector2.left, effect));
                Assert.AreEqual(-1f, effect.DashDirectionX, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatDodgeDashTrailOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void VerticalTrialStep_PlaysNoSidewaysTrail()
        {
            var go = new GameObject("EchoWellVerticalStepHost");
            try
            {
                var effect = go.AddComponent<RpgLiveCombatDodgeDashTrailOverhaul>();

                Assert.IsFalse(RpgEchoWellBattleEffects.PlayBattleStepTrail(Vector3.zero, Vector2.up, effect));
                Assert.IsFalse(RpgEchoWellBattleEffects.PlayBattleStepTrail(Vector3.zero, Vector2.down, effect));
                Assert.IsFalse(effect.IsEffectActive);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatDodgeDashTrailOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void OutsidePlayMode_NoMomentStartsAnEffect()
        {
            // Edit Mode has no play-mode effect singletons, so every route must
            // stay dormant instead of creating or finding a renderer.
            Assert.IsFalse(Application.isPlaying);
            Assert.IsFalse(RpgEchoWellBattleEffects.PlayExposedPunish(Vector3.zero));
            Assert.IsFalse(RpgEchoWellBattleEffects.PlayCoveredHit(Vector3.zero));
            Assert.IsFalse(RpgEchoWellBattleEffects.PlayGatherCharge(Vector3.zero));
            Assert.IsFalse(RpgEchoWellBattleEffects.PlayHowlShockwave(Vector3.zero));
            Assert.IsFalse(RpgEchoWellBattleEffects.PlayInterruptCounter(Vector3.zero));
            Assert.IsFalse(RpgEchoWellBattleEffects.PlayBattleStepTrail(Vector3.zero, Vector2.right));
        }

        [Test]
        public void StopAll_ReturnsEveryWiredEffectToDormant()
        {
            var go = new GameObject("EchoWellStopAllHost");
            try
            {
                var starburst = go.AddComponent<RpgLiveCombatCriticalImpactStarburstOverhaul>();
                var shield = go.AddComponent<RpgLiveCombatShieldParrySparkOverhaul>();
                var charge = go.AddComponent<RpgLiveCombatFocusChargeAuraOverhaul>();
                var shockwave = go.AddComponent<RpgLiveCombatSonicBellShockwaveOverhaul>();
                var counter = go.AddComponent<RpgLiveCombatCounterattackFlashCrossOverhaul>();
                var trail = go.AddComponent<RpgLiveCombatDodgeDashTrailOverhaul>();

                Vector3 anchor = new Vector3(41f, 28f, 0f);
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayExposedPunish(anchor, starburst));
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayCoveredHit(anchor, shield));
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayGatherCharge(anchor, charge));
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayHowlShockwave(anchor, shockwave));
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayInterruptCounter(anchor, counter));
                Assert.IsTrue(RpgEchoWellBattleEffects.PlayBattleStepTrail(anchor, Vector2.left, trail));

                RpgEchoWellBattleEffects.StopAll();

                Assert.IsFalse(starburst.IsBurstActive);
                Assert.IsFalse(shield.IsGuardActive);
                Assert.IsFalse(charge.IsCharging);
                Assert.IsFalse(shockwave.IsShockwaveActive);
                Assert.IsFalse(counter.IsFlashing);
                Assert.IsFalse(trail.IsEffectActive);
                foreach (SpriteRenderer renderer in go.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.IsFalse(renderer.enabled, renderer.name + " must stop rendering.");
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatCriticalImpactStarburstOverhaul.ReleaseCachedSprites();
                RpgLiveCombatShieldParrySparkOverhaul.ReleaseCachedSprites();
                RpgLiveCombatFocusChargeAuraOverhaul.ReleaseCachedSprites();
                RpgLiveCombatSonicBellShockwaveOverhaul.ReleaseCachedSprites();
                RpgLiveCombatCounterattackFlashCrossOverhaul.ReleaseCachedSprites();
                RpgLiveCombatDodgeDashTrailOverhaul.ReleaseCachedSprites();
            }
        }

        private static Vector3 Quantize(Vector3 position) => new Vector3(
            Mathf.Round(position.x / Pixel) * Pixel,
            Mathf.Round(position.y / Pixel) * Pixel,
            position.z);

        private static void AssertOnPixel(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-4f);
            Assert.AreEqual(expected.y, actual.y, 1e-4f);
            Assert.AreEqual(actual.x, Quantize(actual).x, 1e-4f, "Effects must sit on the 1/16-unit grid.");
            Assert.AreEqual(actual.y, Quantize(actual).y, 1e-4f, "Effects must sit on the 1/16-unit grid.");
        }
    }
}
