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
