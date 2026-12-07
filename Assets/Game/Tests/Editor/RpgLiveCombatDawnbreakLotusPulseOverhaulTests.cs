using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatDawnbreakLotusPulseOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeTrigger()
        {
            var go = new GameObject("DawnbreakLotusTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatDawnbreakLotusPulseOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(0f, overhaul.ElapsedSeconds);
                Assert.AreEqual(0f, overhaul.ActiveDurationSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatDawnbreakLotusPulseOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerDawnbreakPulse_ActivatesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("DawnbreakLotusTest_Trigger");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatDawnbreakLotusPulseOverhaul>();
                overhaul.TriggerDawnbreakPulse(new Vector3(-1.13f, 0.79f, 0f), 0.68f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.LotusRenderer);
                Assert.IsTrue(overhaul.LotusRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.LotusRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.LotusRenderer.transform.position);

                Assert.IsNotNull(overhaul.RingRenderer);
                Assert.IsTrue(overhaul.RingRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.RingRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.RingRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatDawnbreakLotusPulseOverhaul.PollenMoteCount, overhaul.PollenMoteRendererCount);
                for (int i = 0; i < overhaul.PollenMoteRendererCount; i++)
                {
                    var mote = overhaul.GetPollenMoteRenderer(i);
                    Assert.IsNotNull(mote);
                    Assert.IsTrue(mote.enabled);
                    Assert.AreEqual(FilterMode.Point, mote.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(mote.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatDawnbreakLotusPulseOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEffect_ProgressesPetalsAndReturnsDormantOnExpiry()
        {
            var go = new GameObject("DawnbreakLotusTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatDawnbreakLotusPulseOverhaul>();
                overhaul.TriggerDawnbreakPulse(new Vector3(0.5f, -0.5f, 0f), 0.60f);

                Vector3 initialScale = overhaul.LotusRenderer.transform.localScale;
                Vector3 initialMotePos = overhaul.GetPollenMoteRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialScale, overhaul.LotusRenderer.transform.localScale);
                Assert.AreNotEqual(initialMotePos, overhaul.GetPollenMoteRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetPollenMoteRenderer(0).transform.position);

                overhaul.AdvanceEffect(0.45f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.LotusRenderer.enabled);
                Assert.IsFalse(overhaul.RingRenderer.enabled);
                for (int i = 0; i < overhaul.PollenMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetPollenMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatDawnbreakLotusPulseOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpSafelyAndAllowsRetrigger()
        {
            var go = new GameObject("DawnbreakLotusTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatDawnbreakLotusPulseOverhaul>();
                overhaul.TriggerDawnbreakPulse(Vector3.zero, 0.40f);
                overhaul.DeactivateEffect();

                RpgLiveCombatDawnbreakLotusPulseOverhaul.ReleaseCachedSprites();

                overhaul.TriggerDawnbreakPulse(new Vector3(0.37f, -0.43f, 0f), 0.40f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.LotusRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.LotusRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.LotusRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatDawnbreakLotusPulseOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerOnTransform_TracksActiveTargetRejectsInactiveAndClearsOwnershipOnFixedOverride()
        {
            GameObject host = null;
            GameObject target = null;
            try
            {
                host = new GameObject("DawnbreakLotusLifecycleHost");
                target = new GameObject("DawnbreakLotusTargetAnchor");
                target.transform.position = new Vector3(1.5f, 2.0f, 0f);

                var overhaul = host.AddComponent<RpgLiveCombatDawnbreakLotusPulseOverhaul>();

                overhaul.TriggerOnTransform(null);
                Assert.IsFalse(overhaul.IsEffectActive);

                target.SetActive(false);
                overhaul.TriggerOnTransform(target.transform);
                Assert.IsFalse(overhaul.IsEffectActive);

                target.SetActive(true);
                overhaul.TriggerOnTransform(target.transform, 0.60f);
                Assert.IsTrue(overhaul.IsEffectActive);

                target.transform.position = new Vector3(3.25f, 2.5f, 0f);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(3.25f, overhaul.LotusRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(2.5f, overhaul.LotusRenderer.transform.position.y, 1e-3f);

                target.SetActive(false);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.LotusRenderer.enabled);
                Assert.IsFalse(overhaul.RingRenderer.enabled);
                for (int i = 0; i < overhaul.PollenMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetPollenMoteRenderer(i).enabled);
                }

                target.SetActive(true);
                overhaul.TriggerOnTransform(target.transform, 0.60f);
                overhaul.TriggerDawnbreakPulse(new Vector3(0.5f, 1.0f, 0f), 0.60f);
                target.SetActive(false);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(0.5f, overhaul.LotusRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(1.0f, overhaul.LotusRenderer.transform.position.y, 1e-3f);
            }
            finally
            {
                if (target != null)
                {
                    Object.DestroyImmediate(target);
                }

                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveCombatDawnbreakLotusPulseOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCombatDawnbreakLotusPulseOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCombatDawnbreakLotusPulseOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
