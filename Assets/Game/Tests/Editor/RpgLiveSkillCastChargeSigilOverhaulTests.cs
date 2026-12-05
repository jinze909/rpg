using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSkillCastChargeSigilOverhaulTests
    {
        [Test]
        public void CastSigilStartsHiddenAndRejectsNullCaster()
        {
            var host = new GameObject("CastSigilHiddenTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSkillCastChargeSigilOverhaul>();
                overhaul.EnsureVisualHierarchy();

                Assert.That(overhaul.IsCharging, Is.False);
                Assert.That(overhaul.StartCastCharge(null), Is.False);
                foreach (SpriteRenderer sr in host.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.That(sr.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveSkillCastChargeSigilOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void CastSigilActivatesPointFilteredSpritesAndFinishesCleanlyAfterDuration()
        {
            var host = new GameObject("CastSigilLifecycleTest");
            var caster = new GameObject("CasterActor", typeof(SpriteRenderer));
            caster.transform.position = new Vector3(2f, 1f, 0f);
            try
            {
                var overhaul = host.AddComponent<RpgLiveSkillCastChargeSigilOverhaul>();
                Assert.That(overhaul.StartCastCharge(caster.transform, RpgLiveCastSigilElement.AmberFlame, 0.50f), Is.True);

                overhaul.StepCharge(0.25f);
                Assert.That(overhaul.IsCharging, Is.True);
                Assert.That(overhaul.NormalizedProgress, Is.EqualTo(0.50f).Within(0.01f));

                foreach (SpriteRenderer sr in host.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    Assert.That(sr.enabled, Is.True);
                    Assert.That(sr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                }

                overhaul.StepCharge(0.30f);
                Assert.That(overhaul.IsCharging, Is.False);
                foreach (SpriteRenderer sr in host.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.That(sr.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(caster);
                Object.DestroyImmediate(host);
                RpgLiveSkillCastChargeSigilOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void NonFiniteCastTimingCannotLeaveAnEndlessTelegraph()
        {
            var host = new GameObject("CastSigilTimingTest");
            var caster = new GameObject("Caster");
            try
            {
                var effect = host.AddComponent<RpgLiveSkillCastChargeSigilOverhaul>();
                foreach (float duration in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                {
                    Assert.That(effect.StartCastCharge(caster.transform, castDuration: duration), Is.True);
                    Assert.That(effect.IsCharging, Is.True);
                    effect.StepCharge(float.NaN);
                    effect.StepCharge(float.PositiveInfinity);
                    Assert.That(effect.NormalizedProgress, Is.EqualTo(0f));
                    effect.StepCharge(RpgLiveSkillCastChargeSigilOverhaul.DefaultCastDurationSeconds + 0.01f);
                    Assert.That(effect.IsCharging, Is.False);
                }
            }
            finally
            {
                Object.DestroyImmediate(caster);
                Object.DestroyImmediate(host);
                RpgLiveSkillCastChargeSigilOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void DestroyedCasterStopsCastChargeSafelyWithoutNullReference()
        {
            var host = new GameObject("CastSigilDespawnTest");
            var caster = new GameObject("TempCaster");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSkillCastChargeSigilOverhaul>();
                Assert.That(overhaul.StartCastCharge(caster.transform, RpgLiveCastSigilElement.EmeraldHeal, 0.60f), Is.True);
                overhaul.StepCharge(0.10f);
                Assert.That(overhaul.IsCharging, Is.True);

                Object.DestroyImmediate(caster);
                caster = null;

                overhaul.StepCharge(0.10f);
                Assert.That(overhaul.IsCharging, Is.False);
            }
            finally
            {
                if (caster != null)
                    Object.DestroyImmediate(caster);
                Object.DestroyImmediate(host);
                RpgLiveSkillCastChargeSigilOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
