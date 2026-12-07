using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatGoldenSuncrestCounterAuraOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeTrigger()
        {
            var go = new GameObject("SuncrestCounterTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(0f, overhaul.ElapsedSeconds);
                Assert.AreEqual(0f, overhaul.ActiveDurationSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerCounterAura_ActivatesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("SuncrestCounterTest_Trigger");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
                overhaul.TriggerCounterAura(new Vector3(-1.17f, 0.83f, 0f), 0.64f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.SuncrestRenderer);
                Assert.IsTrue(overhaul.SuncrestRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.SuncrestRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.SuncrestRenderer.transform.position);

                Assert.IsNotNull(overhaul.HaloRenderer);
                Assert.IsTrue(overhaul.HaloRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.HaloRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.HaloRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.CounterSparkCount, overhaul.CounterSparkRendererCount);
                for (int i = 0; i < overhaul.CounterSparkRendererCount; i++)
                {
                    var spark = overhaul.GetCounterSparkRenderer(i);
                    Assert.IsNotNull(spark);
                    Assert.IsTrue(spark.enabled);
                    Assert.AreEqual(FilterMode.Point, spark.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(spark.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEffect_ProgressesSparksAndReturnsDormantOnExpiry()
        {
            var go = new GameObject("SuncrestCounterTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
                overhaul.TriggerCounterAura(new Vector3(1.0f, -1.0f, 0f), 0.60f);

                Vector3 initialScale = overhaul.SuncrestRenderer.transform.localScale;
                Vector3 initialSparkPos = overhaul.GetCounterSparkRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialScale, overhaul.SuncrestRenderer.transform.localScale);
                Assert.AreNotEqual(initialSparkPos, overhaul.GetCounterSparkRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetCounterSparkRenderer(0).transform.position);

                overhaul.AdvanceEffect(0.45f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.SuncrestRenderer.enabled);
                Assert.IsFalse(overhaul.HaloRenderer.enabled);
                for (int i = 0; i < overhaul.CounterSparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetCounterSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpSafelyAndAllowsRetrigger()
        {
            var go = new GameObject("SuncrestCounterTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
                overhaul.TriggerCounterAura(Vector3.zero, 0.40f);
                overhaul.DeactivateEffect();

                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();

                overhaul.TriggerCounterAura(new Vector3(0.41f, -0.37f, 0f), 0.40f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.SuncrestRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.SuncrestRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.SuncrestRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerOnTransform_RejectsNullAndInactiveTargets()
        {
            var go = new GameObject("SuncrestCounterTest_RejectInvalidTarget");
            var inactiveTarget = new GameObject("InactiveSuncrestTarget");
            inactiveTarget.SetActive(false);
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();

                overhaul.TriggerOnTransform(null, 0.64f);
                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsNull(overhaul.TargetAnchor);

                overhaul.TriggerOnTransform(inactiveTarget.transform, 0.64f);
                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsNull(overhaul.TargetAnchor);
            }
            finally
            {
                Object.DestroyImmediate(inactiveTarget);
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerOnTransform_TracksMovingTargetAndDeactivatesWhenDisabled()
        {
            var go = new GameObject("SuncrestCounterTest_TrackTargetDisable");
            var target = new GameObject("LiveSuncrestTarget");
            target.transform.position = new Vector3(0.87f, 1.43f, 0f);
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
                overhaul.TriggerOnTransform(target.transform, 0.80f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreSame(target.transform, overhaul.TargetAnchor);
                Vector3 initialCrestPos = overhaul.SuncrestRenderer.transform.position;
                AssertSnappedToPixelGrid(initialCrestPos);

                target.transform.position = new Vector3(3.19f, -1.27f, 0f);
                overhaul.AdvanceEffect(0.20f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialCrestPos, overhaul.SuncrestRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.SuncrestRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.HaloRenderer.transform.position);

                target.SetActive(false);
                overhaul.AdvanceEffect(0.10f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsNull(overhaul.TargetAnchor);
                Assert.IsFalse(overhaul.SuncrestRenderer.enabled);
                Assert.IsFalse(overhaul.HaloRenderer.enabled);
                for (int i = 0; i < overhaul.CounterSparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetCounterSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerOnTransform_DeactivatesWhenTargetDestroyedMidEffect()
        {
            var go = new GameObject("SuncrestCounterTest_DestroyTarget");
            var target = new GameObject("EphemeralSuncrestTarget");
            target.transform.position = new Vector3(-1.33f, 2.09f, 0f);
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
                overhaul.TriggerOnTransform(target.transform, 0.80f);

                Assert.IsTrue(overhaul.IsEffectActive);

                Object.DestroyImmediate(target);
                target = null;

                overhaul.AdvanceEffect(0.15f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsNull(overhaul.TargetAnchor);
                Assert.IsFalse(overhaul.SuncrestRenderer.enabled);
                Assert.IsFalse(overhaul.HaloRenderer.enabled);
            }
            finally
            {
                if (target != null)
                {
                    Object.DestroyImmediate(target);
                }

                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerCounterAura_FixedPositionClearsTargetAnchorOwnership()
        {
            var go = new GameObject("SuncrestCounterTest_FixedOverride");
            var target = new GameObject("PriorSuncrestTarget");
            target.transform.position = new Vector3(0.5f, 1.5f, 0f);
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatGoldenSuncrestCounterAuraOverhaul>();
                overhaul.TriggerOnTransform(target.transform, 0.80f);
                Assert.AreSame(target.transform, overhaul.TargetAnchor);

                overhaul.TriggerCounterAura(new Vector3(2.5f, -0.5f, 0f), 0.80f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNull(overhaul.TargetAnchor);

                target.SetActive(false);
                overhaul.AdvanceEffect(0.20f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsTrue(overhaul.SuncrestRenderer.enabled);
                Assert.IsTrue(overhaul.HaloRenderer.enabled);
                AssertSnappedToPixelGrid(overhaul.SuncrestRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(go);
                RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
