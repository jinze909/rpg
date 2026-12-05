using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCharacterIdleBreathingOverhaulTests
    {
        [Test]
        public void IdleBindingUsesConfiguredLeaderWithoutScalingTheActorRoot()
        {
            var trial = new GameObject("Idle movement controller");
            var actor = new GameObject("Idle leader actor", typeof(SpriteRenderer));
            actor.transform.SetParent(trial.transform);
            try
            {
                var movement = trial.AddComponent<PartyMovement2D>();
                movement.Configure(actor.transform, SoundwellPartyConfig.Load());
                Assert.That(RpgLiveCharacterIdleBreathingOverhaul.AttachBreather(actor.transform, 0f), Is.False);
                var child = new GameObject("Separate pose renderer", typeof(SpriteRenderer));
                child.transform.SetParent(actor.transform);
                RpgLiveCharacterIdleBreathingOverhaul.BindActiveCharacters();
                Assert.That(trial.GetComponent<RpgLiveCharacterIdleBreather>(), Is.Null);
                Assert.That(actor.GetComponent<RpgLiveCharacterIdleBreather>(), Is.Null);
                Assert.That(child.GetComponent<RpgLiveCharacterIdleBreather>(), Is.Not.Null);
                Assert.That(actor.transform.localScale, Is.EqualTo(Vector3.one));
            }
            finally
            {
                Object.DestroyImmediate(trial);
            }
        }

        [Test]
        public void AttachBreatherIsIdempotentAndPreservesBaseScale()
        {
            var actor = new GameObject("HeroRoot");
            var visual = new GameObject("HeroSprite", typeof(SpriteRenderer));
            visual.transform.SetParent(actor.transform, false);
            visual.transform.localScale = new Vector3(1.25f, 1.25f, 1f);

            try
            {
                Assert.That(RpgLiveCharacterIdleBreathingOverhaul.AttachBreather(actor.transform, 0f), Is.True);
                Assert.That(RpgLiveCharacterIdleBreathingOverhaul.AttachBreather(actor.transform, 0f), Is.False);

                var breather = visual.GetComponent<RpgLiveCharacterIdleBreather>();
                Assert.That(breather, Is.Not.Null);
                Assert.That(breather.BaseLocalScale, Is.EqualTo(new Vector3(1.25f, 1.25f, 1f)));
            }
            finally
            {
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void StepBreathingPulsesWhileIdleAndRestoresExactBaselineWhenMoving()
        {
            var actor = new GameObject("FollowerRoot");
            var visual = new GameObject("FollowerSprite", typeof(SpriteRenderer));
            visual.transform.SetParent(actor.transform, false);
            visual.transform.localScale = new Vector3(-1f, 1f, 1f);

            try
            {
                Assert.That(RpgLiveCharacterIdleBreathingOverhaul.AttachBreather(actor.transform, 0f), Is.True);
                var breather = visual.GetComponent<RpgLiveCharacterIdleBreather>();

                // Stationary at half-cycle peak -> slight Y expansion, X conservation preserving flip sign.
                breather.StepBreathing(actor.transform.position, Mathf.PI / RpgLiveCharacterIdleBreather.BreathSpeedRadians);
                Assert.That(breather.IsIdleBreathing, Is.True);
                Assert.That(visual.transform.localScale.y, Is.GreaterThan(1.01f));
                Assert.That(visual.transform.localScale.x, Is.LessThan(0f));

                // Moving restores exact baseline localScale immediately so walk Animator is never distorted.
                breather.StepBreathing(actor.transform.position + new Vector3(0.25f, 0f, 0f), 0.05f);
                Assert.That(breather.IsIdleBreathing, Is.False);
                Assert.That(visual.transform.localScale, Is.EqualTo(new Vector3(-1f, 1f, 1f)));
            }
            finally
            {
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void EvaluateBreathScaleMultiplierRemainsSubtleAndVolumeBalanced()
        {
            Vector2 rest = RpgLiveCharacterIdleBreather.EvaluateBreathScaleMultiplier(0f);
            Vector2 peak = RpgLiveCharacterIdleBreather.EvaluateBreathScaleMultiplier(
                Mathf.PI / RpgLiveCharacterIdleBreather.BreathSpeedRadians);

            Assert.That(rest.x, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(rest.y, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(peak.y, Is.GreaterThan(1f).And.LessThanOrEqualTo(1.04f));
            Assert.That(peak.x, Is.LessThan(1f).And.GreaterThanOrEqualTo(0.97f));
        }
    }
}
