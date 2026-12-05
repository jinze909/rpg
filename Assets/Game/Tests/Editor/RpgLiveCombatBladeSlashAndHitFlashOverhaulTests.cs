using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatBladeSlashAndHitFlashOverhaulTests
    {
        [Test]
        public void RoleImpactSkipsHealingInterruptedAttacksAndNonClawThreats()
        {
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                true, false, null, false, out _), Is.False);
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, true, OrkRoleEncounter.Threat.Lunge, false, out _), Is.False);
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, false, OrkRoleEncounter.Threat.Gather, false, out _), Is.False);
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, false, OrkRoleEncounter.Threat.Howl, false, out _), Is.False);
        }

        [Test]
        public void RoleImpactStyleComesFromResolvedStrikeKind()
        {
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, false, OrkRoleEncounter.Threat.Lunge, false, out var enemy), Is.True);
            Assert.That(enemy, Is.EqualTo(RpgLiveSlashStyle.BeastClawRend));
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, false, null, true, out var exposed), Is.True);
            Assert.That(exposed, Is.EqualTo(RpgLiveSlashStyle.HeavyGuardBreak));
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, false, null, false, out var regular), Is.True);
            Assert.That(regular, Is.EqualTo(RpgLiveSlashStyle.HeroSteelCrescent));
        }

        [Test]
        public void TriggerBladeSlash_SpawnsPointFilteredArcAndSparksAboveTargetSortingOrder()
        {
            var targetGo = new GameObject("TestEnemyCombatant", typeof(SpriteRenderer));
            RpgLiveBladeSlashFx fx = null;
            try
            {
                var targetSr = targetGo.GetComponent<SpriteRenderer>();
                targetSr.sortingOrder = 12;

                fx = RpgLiveCombatBladeSlashAndHitFlashOverhaul.TriggerBladeSlash(
                    new Vector3(4f, 2f, 0f), RpgLiveSlashStyle.HeroSteelCrescent, targetSr);

                Assert.That(fx, Is.Not.Null);
                Assert.That(fx.IsFinished, Is.False);

                SpriteRenderer arc = fx.transform.Find("BladeSlashArc").GetComponent<SpriteRenderer>();
                SpriteRenderer spark0 = fx.transform.Find("BladeSpark_0").GetComponent<SpriteRenderer>();

                Assert.That(arc.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(spark0.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(arc.sortingOrder, Is.GreaterThan(targetSr.sortingOrder));
                Assert.That(spark0.sortingOrder, Is.GreaterThan(arc.sortingOrder));
            }
            finally
            {
                if (fx != null) Object.DestroyImmediate(fx.gameObject);
                Object.DestroyImmediate(targetGo);
            }
        }

        [Test]
        public void StepEffect_SweepsArcFliesSparksOutwardAndFinishesCleanly()
        {
            RpgLiveBladeSlashFx fx = RpgLiveCombatBladeSlashAndHitFlashOverhaul.TriggerBladeSlash(
                Vector3.zero, RpgLiveSlashStyle.HeavyGuardBreak, null);
            try
            {
                Transform arcTf = fx.transform.Find("BladeSlashArc");
                Transform sparkTf = fx.transform.Find("BladeSpark_0");

                float startZ = arcTf.localEulerAngles.z;
                float startDist = sparkTf.localPosition.magnitude;

                fx.StepEffect(0.10f);
                Assert.That(arcTf.localEulerAngles.z, Is.Not.EqualTo(startZ));
                Assert.That(sparkTf.localPosition.magnitude, Is.GreaterThan(startDist));
                Assert.That(fx.IsFinished, Is.False);

                fx.StepEffect(0.25f);
                Assert.That(fx.IsFinished, Is.True);
            }
            finally
            {
                if (fx != null) Object.DestroyImmediate(fx.gameObject);
            }
        }

        [Test]
        public void HitFlashFeedback_FlashesTargetAndRestoresExactOriginalColor()
        {
            var targetGo = new GameObject("FlashTarget", typeof(SpriteRenderer));
            RpgLiveBladeSlashFx fx = null;
            try
            {
                var sr = targetGo.GetComponent<SpriteRenderer>();
                Color original = new Color(0.42f, 0.55f, 0.72f, 1f);
                sr.color = original;

                fx = RpgLiveCombatBladeSlashAndHitFlashOverhaul.TriggerBladeSlash(
                    Vector3.zero, RpgLiveSlashStyle.BeastClawRend, sr);

                var flash = targetGo.GetComponent<RpgLiveHitFlashFeedback>();
                Assert.That(flash, Is.Not.Null);
                Assert.That(flash.IsFlashing, Is.True);
                Assert.That(sr.color.r, Is.GreaterThan(0.95f));

                flash.StepFlash(0.20f);
                Assert.That(flash.IsFlashing, Is.False);
                Assert.That(sr.color, Is.EqualTo(original));
            }
            finally
            {
                if (fx != null) Object.DestroyImmediate(fx.gameObject);
                Object.DestroyImmediate(targetGo);
            }
        }

        [Test]
        public void TriggerBladeSlash_SupportsAllThreeCombatStyles()
        {
            foreach (RpgLiveSlashStyle style in new[]
                     {
                         RpgLiveSlashStyle.HeroSteelCrescent,
                         RpgLiveSlashStyle.HeavyGuardBreak,
                         RpgLiveSlashStyle.BeastClawRend,
                     })
            {
                RpgLiveBladeSlashFx fx = RpgLiveCombatBladeSlashAndHitFlashOverhaul.TriggerBladeSlash(Vector3.zero, style, null);
                try
                {
                    Assert.That(fx, Is.Not.Null);
                    SpriteRenderer arc = fx.transform.Find("BladeSlashArc").GetComponent<SpriteRenderer>();
                    Assert.That(arc.sprite, Is.Not.Null);
                    Assert.That(arc.color.a, Is.GreaterThan(0.8f));
                }
                finally
                {
                    if (fx != null) Object.DestroyImmediate(fx.gameObject);
                }
            }
        }
    }
}
