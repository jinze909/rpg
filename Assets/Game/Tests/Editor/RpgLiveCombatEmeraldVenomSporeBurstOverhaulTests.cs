using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatEmeraldVenomSporeBurstOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeTrigger()
        {
            var go = new GameObject("VenomSporeTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatEmeraldVenomSporeBurstOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(0f, overhaul.ElapsedSeconds);
                Assert.AreEqual(0f, overhaul.ActiveDurationSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatEmeraldVenomSporeBurstOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerSporeBurst_ActivatesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("VenomSporeTest_Trigger");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatEmeraldVenomSporeBurstOverhaul>();
                overhaul.TriggerSporeBurst(new Vector3(1.13f, -0.49f, 0f), 0.66f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.MistRenderer);
                Assert.IsTrue(overhaul.MistRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.MistRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.MistRenderer.transform.position);

                Assert.IsNotNull(overhaul.CoreRenderer);
                Assert.IsTrue(overhaul.CoreRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CoreRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CoreRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatEmeraldVenomSporeBurstOverhaul.SporeDropletCount, overhaul.SporeDropletRendererCount);
                for (int i = 0; i < overhaul.SporeDropletRendererCount; i++)
                {
                    var spore = overhaul.GetSporeDropletRenderer(i);
                    Assert.IsNotNull(spore);
                    Assert.IsTrue(spore.enabled);
                    Assert.AreEqual(FilterMode.Point, spore.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(spore.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatEmeraldVenomSporeBurstOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEffect_ProgressesSporesAndReturnsDormantOnExpiry()
        {
            var go = new GameObject("VenomSporeTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatEmeraldVenomSporeBurstOverhaul>();
                overhaul.TriggerSporeBurst(new Vector3(-1.0f, 0.5f, 0f), 0.60f);

                Vector3 initialMistScale = overhaul.MistRenderer.transform.localScale;
                Vector3 initialSporePos = overhaul.GetSporeDropletRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialMistScale, overhaul.MistRenderer.transform.localScale);
                Assert.AreNotEqual(initialSporePos, overhaul.GetSporeDropletRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetSporeDropletRenderer(0).transform.position);

                overhaul.AdvanceEffect(0.45f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.MistRenderer.enabled);
                Assert.IsFalse(overhaul.CoreRenderer.enabled);
                for (int i = 0; i < overhaul.SporeDropletRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSporeDropletRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatEmeraldVenomSporeBurstOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpSafelyAndAllowsRetrigger()
        {
            var go = new GameObject("VenomSporeTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatEmeraldVenomSporeBurstOverhaul>();
                overhaul.TriggerSporeBurst(Vector3.zero, 0.40f);
                overhaul.DeactivateEffect();

                RpgLiveCombatEmeraldVenomSporeBurstOverhaul.ReleaseCachedSprites();

                overhaul.TriggerSporeBurst(new Vector3(-0.29f, 0.71f, 0f), 0.40f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.MistRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.MistRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.MistRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatEmeraldVenomSporeBurstOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerOnTransform_TracksActiveTargetHandlesDisableDestroyAndFixedOverride()
        {
            GameObject host = null;
            GameObject target = null;
            try
            {
                host = new GameObject("VenomSporeLifecycleHost");
                target = new GameObject("VenomSporeTargetAnchor");
                target.transform.position = new Vector3(1.25f, -0.75f, 0f);

                var overhaul = host.AddComponent<RpgLiveCombatEmeraldVenomSporeBurstOverhaul>();

                overhaul.TriggerOnTransform(null);
                Assert.IsFalse(overhaul.IsEffectActive);

                target.SetActive(false);
                overhaul.TriggerOnTransform(target.transform);
                Assert.IsFalse(overhaul.IsEffectActive);

                target.SetActive(true);
                overhaul.TriggerOnTransform(target.transform, 0.66f);
                Assert.IsTrue(overhaul.IsEffectActive);

                target.transform.position = new Vector3(2.5f, 0.25f, 0f);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(2.5f, overhaul.MistRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(0.25f, overhaul.MistRenderer.transform.position.y, 1e-3f);

                target.SetActive(false);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.MistRenderer.enabled);
                Assert.IsFalse(overhaul.CoreRenderer.enabled);
                for (int i = 0; i < overhaul.SporeDropletRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSporeDropletRenderer(i).enabled);
                }

                target.SetActive(true);
                overhaul.TriggerOnTransform(target.transform, 0.66f);
                overhaul.TriggerSporeBurst(new Vector3(0.5f, 1.0f, 0f), 0.66f);
                target.SetActive(false);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(0.5f, overhaul.MistRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(1.0f, overhaul.MistRenderer.transform.position.y, 1e-3f);

                target.SetActive(true);
                overhaul.TriggerOnTransform(target.transform, 0.66f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Object.DestroyImmediate(target);
                target = null;
                overhaul.AdvanceEffect(0.10f);
                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.MistRenderer.enabled);
                Assert.IsFalse(overhaul.CoreRenderer.enabled);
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

                RpgLiveCombatEmeraldVenomSporeBurstOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCombatEmeraldVenomSporeBurstOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCombatEmeraldVenomSporeBurstOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
