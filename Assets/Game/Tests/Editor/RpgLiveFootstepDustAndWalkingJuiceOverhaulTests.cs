using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveFootstepDustAndWalkingJuiceOverhaulTests
    {
        [Test]
        public void AttachEmitter_IsIdempotent_AndEmitsNothingWhileStandingStill()
        {
            var actorGo = new GameObject("WalkingHeroTest", typeof(SpriteRenderer));
            try
            {
                Assert.That(RpgLiveFootstepDustAndWalkingJuiceOverhaul.AttachEmitter(actorGo), Is.True);
                Assert.That(RpgLiveFootstepDustAndWalkingJuiceOverhaul.AttachEmitter(actorGo), Is.False);

                var emitter = actorGo.GetComponent<RpgLiveActorFootstepDustEmitter>();
                Assert.That(emitter, Is.Not.Null);

                // Standing still or micro-jitter must never emit dust puffs.
                Assert.That(emitter.EvaluateMovement(Vector3.zero), Is.Null);
                Assert.That(emitter.EvaluateMovement(new Vector3(0.0002f, 0f, 0f)), Is.Null);
                Assert.That(emitter.EmittedCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(actorGo);
            }
        }

        [Test]
        public void WorldBindingTargetsConfiguredActorsNotTheSharedTrialRoot()
        {
            var trial = new GameObject("Trial movement controller");
            var leader = new GameObject("Leader on separate child", typeof(SpriteRenderer));
            leader.transform.SetParent(trial.transform);
            try
            {
                var settings = SoundwellPartyConfig.Load();
                var mover = trial.AddComponent<PartyMovement2D>();
                mover.Configure(leader.transform, settings);
                var formation = trial.AddComponent<PartyFormationFollower>();
                formation.Configure(leader.transform, trial.transform, settings);
                var follower = formation.CreateFollower(1, "Walking follower", Vector2.left, Color.white);

                RpgLiveFootstepDustAndWalkingJuiceOverhaul.BindActivePartyActors();
                Assert.That(trial.GetComponent<RpgLiveActorFootstepDustEmitter>(), Is.Null);
                Assert.That(leader.GetComponent<RpgLiveActorFootstepDustEmitter>(), Is.Not.Null);
                Assert.That(follower.GetComponent<RpgLiveActorFootstepDustEmitter>(), Is.Null);

                follower.SetActive(true);
                RpgLiveFootstepDustAndWalkingJuiceOverhaul.BindActivePartyActors();
                Assert.That(follower.GetComponent<RpgLiveActorFootstepDustEmitter>(), Is.Not.Null);
                Assert.That(leader.GetComponents<RpgLiveActorFootstepDustEmitter>().Length, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(trial);
            }
        }

        [Test]
        public void EvaluateMovement_SpawnsPointFilteredDustPuffBehindFeetAfterStride()
        {
            var actorGo = new GameObject("StrideHeroTest", typeof(SpriteRenderer));
            RpgLiveFootstepDustPuff puff = null;
            try
            {
                var sr = actorGo.GetComponent<SpriteRenderer>();
                sr.sortingOrder = 10;
                RpgLiveFootstepDustAndWalkingJuiceOverhaul.AttachEmitter(actorGo);

                var emitter = actorGo.GetComponent<RpgLiveActorFootstepDustEmitter>();
                Assert.That(emitter.EvaluateMovement(new Vector3(0.30f, 0f, 0f), "SoundwellHarbor"), Is.Null);

                puff = emitter.EvaluateMovement(new Vector3(0.65f, 0f, 0f), "SoundwellHarbor");
                Assert.That(puff, Is.Not.Null);
                Assert.That(emitter.EmittedCount, Is.EqualTo(1));

                var puffSr = puff.GetComponent<SpriteRenderer>();
                Assert.That(puffSr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(puffSr.sortingOrder, Is.EqualTo(9));
                Assert.That(puff.transform.position.x, Is.LessThan(0.65f));
            }
            finally
            {
                if (puff != null) Object.DestroyImmediate(puff.gameObject);
                Object.DestroyImmediate(actorGo);
            }
        }

        [Test]
        public void EvaluateMovement_CarriesStrideRemainderAcrossUnevenFrames()
        {
            var actor = new GameObject("UnevenStrideHero", typeof(SpriteRenderer));
            RpgLiveFootstepDustPuff first = null;
            RpgLiveFootstepDustPuff second = null;
            try
            {
                RpgLiveFootstepDustAndWalkingJuiceOverhaul.AttachEmitter(actor);
                var emitter = actor.GetComponent<RpgLiveActorFootstepDustEmitter>();
                Assert.That(emitter.EvaluateMovement(new Vector3(0.40f, 0f, 0f)), Is.Null);
                first = emitter.EvaluateMovement(new Vector3(0.80f, 0f, 0f));
                second = emitter.EvaluateMovement(new Vector3(1.13f, 0f, 0f));
                Assert.That(first, Is.Not.Null);
                Assert.That(second, Is.Not.Null);
                Assert.That(emitter.EmittedCount, Is.EqualTo(2));
            }
            finally
            {
                if (first != null) Object.DestroyImmediate(first.gameObject);
                if (second != null) Object.DestroyImmediate(second.gameObject);
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void EvaluateMovement_ResetsStrideOnTeleportWithoutEmittingDust()
        {
            var actor = new GameObject("TeleportStrideHero", typeof(SpriteRenderer));
            RpgLiveFootstepDustPuff premature = null;
            RpgLiveFootstepDustPuff valid = null;
            try
            {
                RpgLiveFootstepDustAndWalkingJuiceOverhaul.AttachEmitter(actor);
                var emitter = actor.GetComponent<RpgLiveActorFootstepDustEmitter>();
                Assert.That(emitter.EvaluateMovement(new Vector3(0.40f, 0f, 0f)), Is.Null);
                Assert.That(emitter.EvaluateMovement(new Vector3(7f, 0f, 0f)), Is.Null);
                premature = emitter.EvaluateMovement(new Vector3(7.20f, 0f, 0f));
                valid = emitter.EvaluateMovement(new Vector3(7.65f, 0f, 0f));
                Assert.That(premature, Is.Null);
                Assert.That(valid, Is.Not.Null);
                Assert.That(emitter.EmittedCount, Is.EqualTo(1));
            }
            finally
            {
                if (premature != null) Object.DestroyImmediate(premature.gameObject);
                if (valid != null) Object.DestroyImmediate(valid.gameObject);
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void StepPuff_DriftsExpandsFadesOutAndFinishesCleanly()
        {
            RpgLiveFootstepDustPuff puff = RpgLiveFootstepDustAndWalkingJuiceOverhaul.SpawnDustPuff(
                Vector3.zero, Vector2.right, RpgLiveDustSurfaceTint.MineLimestoneDust);
            try
            {
                var sr = puff.GetComponent<SpriteRenderer>();
                float startY = puff.transform.position.y;
                float startAlpha = sr.color.a;
                float startScale = puff.transform.localScale.x;

                puff.StepPuff(0.15f);
                Assert.That(puff.transform.position.y, Is.GreaterThan(startY));
                Assert.That(puff.transform.localScale.x, Is.GreaterThan(startScale));
                Assert.That(sr.color.a, Is.LessThan(startAlpha));
                Assert.That(puff.IsFinished, Is.False);

                puff.StepPuff(0.30f);
                Assert.That(puff.IsFinished, Is.True);
            }
            finally
            {
                if (puff != null) Object.DestroyImmediate(puff.gameObject);
            }
        }

        [Test]
        public void ResolveSurfaceTint_MapsRegionSceneNamesToDistinctTints()
        {
            Assert.That(RpgLiveFootstepDustAndWalkingJuiceOverhaul.ResolveSurfaceTint("M06MineCamp"),
                Is.EqualTo(RpgLiveDustSurfaceTint.MineLimestoneDust));
            Assert.That(RpgLiveFootstepDustAndWalkingJuiceOverhaul.ResolveSurfaceTint("LinchaoMemorialSquare"),
                Is.EqualTo(RpgLiveDustSurfaceTint.LinchaoCobble));
            Assert.That(RpgLiveFootstepDustAndWalkingJuiceOverhaul.ResolveSurfaceTint("SoundwellHarbor"),
                Is.EqualTo(RpgLiveDustSurfaceTint.HarborMistStone));
        }
    }
}
