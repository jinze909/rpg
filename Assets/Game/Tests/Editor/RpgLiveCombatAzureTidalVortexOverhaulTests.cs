using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatAzureTidalVortexOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeTrigger()
        {
            var go = new GameObject("AzureTidalVortexTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatAzureTidalVortexOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(0f, overhaul.ElapsedSeconds);
                Assert.AreEqual(0f, overhaul.ActiveDurationSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatAzureTidalVortexOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerTidalVortex_ActivatesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("AzureTidalVortexTest_Trigger");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatAzureTidalVortexOverhaul>();
                overhaul.TriggerTidalVortex(new Vector3(-0.79f, 1.37f, 0f), 0.62f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.VortexRenderer);
                Assert.IsTrue(overhaul.VortexRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.VortexRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.VortexRenderer.transform.position);

                Assert.IsNotNull(overhaul.CoreRenderer);
                Assert.IsTrue(overhaul.CoreRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CoreRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CoreRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatAzureTidalVortexOverhaul.VortexDropletCount, overhaul.VortexDropletRendererCount);
                for (int i = 0; i < overhaul.VortexDropletRendererCount; i++)
                {
                    var drop = overhaul.GetVortexDropletRenderer(i);
                    Assert.IsNotNull(drop);
                    Assert.IsTrue(drop.enabled);
                    Assert.AreEqual(FilterMode.Point, drop.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(drop.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatAzureTidalVortexOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEffect_ProgressesDropletsAndReturnsDormantOnExpiry()
        {
            var go = new GameObject("AzureTidalVortexTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatAzureTidalVortexOverhaul>();
                overhaul.TriggerTidalVortex(new Vector3(1.0f, -0.5f, 0f), 0.60f);

                Vector3 initialScale = overhaul.VortexRenderer.transform.localScale;
                Vector3 initialDropPos = overhaul.GetVortexDropletRenderer(0).transform.position;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreNotEqual(initialScale, overhaul.VortexRenderer.transform.localScale);
                Assert.AreNotEqual(initialDropPos, overhaul.GetVortexDropletRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetVortexDropletRenderer(0).transform.position);

                overhaul.AdvanceEffect(0.45f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.VortexRenderer.enabled);
                Assert.IsFalse(overhaul.CoreRenderer.enabled);
                for (int i = 0; i < overhaul.VortexDropletRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetVortexDropletRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatAzureTidalVortexOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpSafelyAndAllowsRetrigger()
        {
            var go = new GameObject("AzureTidalVortexTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCombatAzureTidalVortexOverhaul>();
                overhaul.TriggerTidalVortex(Vector3.zero, 0.40f);
                overhaul.DeactivateEffect();

                RpgLiveCombatAzureTidalVortexOverhaul.ReleaseCachedSprites();

                overhaul.TriggerTidalVortex(new Vector3(0.47f, -0.23f, 0f), 0.40f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.VortexRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.VortexRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.VortexRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCombatAzureTidalVortexOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void TriggerOnTransform_TracksActiveTargetHandlesDisableDestroyAndFixedOverride()
        {
            GameObject host = null;
            GameObject target = null;
            try
            {
                host = new GameObject("AzureTidalVortexLifecycleHost");
                target = new GameObject("AzureTidalVortexTargetAnchor");
                target.transform.position = new Vector3(1.5f, -1.0f, 0f);

                var overhaul = host.AddComponent<RpgLiveCombatAzureTidalVortexOverhaul>();

                overhaul.TriggerOnTransform(null);
                Assert.IsFalse(overhaul.IsEffectActive);

                target.SetActive(false);
                overhaul.TriggerOnTransform(target.transform);
                Assert.IsFalse(overhaul.IsEffectActive);

                target.SetActive(true);
                overhaul.TriggerOnTransform(target.transform, 0.62f);
                Assert.IsTrue(overhaul.IsEffectActive);

                target.transform.position = new Vector3(3.0f, -0.5f, 0f);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(3.0f, overhaul.VortexRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(-0.5f, overhaul.VortexRenderer.transform.position.y, 1e-3f);

                target.SetActive(false);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.VortexRenderer.enabled);
                Assert.IsFalse(overhaul.CoreRenderer.enabled);
                for (int i = 0; i < overhaul.VortexDropletRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetVortexDropletRenderer(i).enabled);
                }

                target.SetActive(true);
                overhaul.TriggerOnTransform(target.transform, 0.62f);
                overhaul.TriggerTidalVortex(new Vector3(0.5f, 1.0f, 0f), 0.62f);
                target.SetActive(false);
                overhaul.AdvanceEffect(0.10f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(0.5f, overhaul.VortexRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(1.0f, overhaul.VortexRenderer.transform.position.y, 1e-3f);

                target.SetActive(true);
                overhaul.TriggerOnTransform(target.transform, 0.62f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Object.DestroyImmediate(target);
                target = null;
                overhaul.AdvanceEffect(0.10f);
                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.VortexRenderer.enabled);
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

                RpgLiveCombatAzureTidalVortexOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCombatAzureTidalVortexOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCombatAzureTidalVortexOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
