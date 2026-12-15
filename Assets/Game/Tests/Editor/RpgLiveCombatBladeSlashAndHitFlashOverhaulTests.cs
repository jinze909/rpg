using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatBladeSlashAndHitFlashOverhaulTests
    {
        [Test]
        public void RoleStrikeMotionStopsCleanlyWhenTheTargetIsRemoved()
        {
            var actor = new GameObject("Presenting actor");
            var target = new GameObject("Disappearing target");
            try
            {
                target.transform.position = new Vector3(3f, 0f, 0f);
                var motion = typeof(OrkRoleEncounter).GetMethod("TryGetPresentationMotion",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                Assert.That(motion, Is.Not.Null);
                var args = new object[] { actor, target, false, Vector3.zero, 0f };
                Assert.That(motion.Invoke(null, args), Is.True);
                Assert.That(args[3], Is.EqualTo(Vector3.right));
                Assert.That((float)args[4], Is.EqualTo(2.2f).Within(0.001f));

                Object.DestroyImmediate(target);
                Assert.That(motion.Invoke(null, args), Is.False);
                Assert.That(args[3], Is.EqualTo(Vector3.zero));
                Assert.That(args[4], Is.EqualTo(0f));
            }
            finally
            {
                if (target != null) Object.DestroyImmediate(target);
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void RoleImpactSkipsHealingInterruptedAttacksAndNonClawThreats()
        {
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                true, false, null, false, out _), Is.False);
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, true, OrkRoleEncounter.ImpactOf(OrkRoleEncounter.Threat.Lunge), false, out _), Is.False);
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, false, OrkRoleEncounter.ImpactOf(OrkRoleEncounter.Threat.Gather), false, out _), Is.False);
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, false, OrkRoleEncounter.ImpactOf(OrkRoleEncounter.Threat.Howl), false, out _), Is.False);
        }

        [Test]
        public void RoleImpactStyleComesFromResolvedStrikeKind()
        {
            Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                false, false, OrkRoleEncounter.ImpactOf(OrkRoleEncounter.Threat.Lunge), false, out var enemy), Is.True);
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
        public void HitFlashEndingDoesNotOverwriteANewerTargetTint()
        {
            var actor = new GameObject("Changing tint target", typeof(SpriteRenderer));
            try
            {
                var renderer = actor.GetComponent<SpriteRenderer>();
                renderer.color = new Color(0.40f, 0.60f, 0.85f, 1f);
                var flash = actor.AddComponent<RpgLiveHitFlashFeedback>();
                flash.TriggerFlash(renderer, 0.10f);
                var newer = new Color(0.85f, 0.30f, 0.45f, 0.70f);
                renderer.color = newer;
                flash.StepFlash(0.20f);
                Assert.That(flash.IsFlashing, Is.False);
                Assert.That(renderer.color, Is.EqualTo(newer));
            }
            finally
            {
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void HitFlashRebindRestoresThePreviousRendererAndClearsOnDisable()
        {
            var a = new GameObject("First target", typeof(SpriteRenderer));
            var b = new GameObject("Second target", typeof(SpriteRenderer));
            try
            {
                var first = a.GetComponent<SpriteRenderer>();
                var second = b.GetComponent<SpriteRenderer>();
                Color firstTint = new Color(0.40f, 0.60f, 0.85f, 1f);
                Color secondTint = new Color(0.60f, 0.20f, 0.85f, 0.65f);
                first.color = firstTint;
                second.color = secondTint;
                var flash = a.AddComponent<RpgLiveHitFlashFeedback>();
                flash.TriggerFlash(first, 0.10f);
                flash.TriggerFlash(second, 0.10f);
                Assert.That(first.color, Is.EqualTo(firstTint));
                var disable = typeof(RpgLiveHitFlashFeedback).GetMethod("OnDisable",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(disable, Is.Not.Null);
                disable.Invoke(flash, null);
                Assert.That(flash.IsFlashing, Is.False);
                Assert.That(second.color, Is.EqualTo(secondTint));
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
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

        [Test]
        public void SelectWorldBattleBridge_SkipsStorySkirmishBridgesAndReturnsSceneBridge()
        {
            var storyHost = new GameObject("StorySkirmishBridgeHost");
            var worldHost = new GameObject("WorldBattleBridgeHost");
            try
            {
                storyHost.SetActive(false);
                worldHost.SetActive(false);
                var storyBridge = storyHost.AddComponent<RpgStoryBattleBridge>();
                var worldBridge = worldHost.AddComponent<OrkPartyBridge>();

                Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.SelectWorldBattleBridge(null), Is.Null);
                Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.SelectWorldBattleBridge(
                    new OrkPartyBridge[] { storyBridge }), Is.Null);
                Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.SelectWorldBattleBridge(
                    new OrkPartyBridge[] { storyBridge, worldBridge }), Is.SameAs(worldBridge));
                Assert.That(RpgLiveCombatBladeSlashAndHitFlashOverhaul.SelectWorldBattleBridge(
                    new OrkPartyBridge[] { null, storyBridge, worldBridge }), Is.SameAs(worldBridge));
            }
            finally
            {
                Object.DestroyImmediate(storyHost);
                Object.DestroyImmediate(worldHost);
            }
        }
    }
}
