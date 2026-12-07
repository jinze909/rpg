using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatCobaltFrostNeedleOverhaulTests
    {
        [Test]
        public void CobaltFrostNeedleBurst_ActivatesPixelSnappedShardsAndReturnsDormantOnExpiry()
        {
            GameObject host = null;
            try
            {
                host = new GameObject("CobaltFrostNeedleTestHost");
                var overhaul = host.AddComponent<RpgLiveCombatCobaltFrostNeedleOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.NormalizedProgress, 1e-4f);

                overhaul.TriggerFrostBurst(new Vector3(3.11f, 1.09f, 0f), 0.48f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.IsNotNull(overhaul.CoreCrystalRenderer);
                Assert.IsTrue(overhaul.CoreCrystalRenderer.enabled);
                Assert.IsNotNull(overhaul.CoreCrystalRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.CoreCrystalRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatCobaltFrostNeedleOverhaul.PixelsPerUnit, overhaul.CoreCrystalRenderer.sprite.pixelsPerUnit, 1e-3f);
                AssertQuantized(overhaul.CoreCrystalRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatCobaltFrostNeedleOverhaul.NeedleCount, overhaul.NeedleRenderers.Count);
                for (int i = 0; i < overhaul.NeedleRenderers.Count; i++)
                {
                    var sr = overhaul.NeedleRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                Assert.AreEqual(RpgLiveCombatCobaltFrostNeedleOverhaul.SnowMoteCount, overhaul.SnowMoteRenderers.Count);
                for (int i = 0; i < overhaul.SnowMoteRenderers.Count; i++)
                {
                    var sr = overhaul.SnowMoteRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                float initialDist = Vector3.Distance(
                    overhaul.CoreCrystalRenderer.transform.position,
                    overhaul.NeedleRenderers[0].transform.position);
                overhaul.StepEffect(0.24f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.50f, overhaul.NormalizedProgress, 1e-3f);
                float midDist = Vector3.Distance(
                    overhaul.CoreCrystalRenderer.transform.position,
                    overhaul.NeedleRenderers[0].transform.position);
                Assert.Greater(midDist, initialDist);
                AssertQuantized(overhaul.NeedleRenderers[0].transform.position);

                overhaul.StepEffect(0.30f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.CoreCrystalRenderer.enabled);
                for (int i = 0; i < overhaul.NeedleRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.NeedleRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.SnowMoteRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.SnowMoteRenderers[i].enabled);
                }
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveCombatCobaltFrostNeedleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void CobaltFrostNeedleBurst_TracksActiveTargetRejectsInactiveAndClearsOwnershipOnFixedOverride()
        {
            GameObject host = null;
            GameObject target = null;
            try
            {
                host = new GameObject("CobaltFrostLifecycleHost");
                target = new GameObject("CobaltFrostTargetAnchor");
                target.transform.position = new Vector3(2.0f, 3.0f, 0f);

                var overhaul = host.AddComponent<RpgLiveCombatCobaltFrostNeedleOverhaul>();

                overhaul.TriggerAtTransform(null);
                Assert.IsFalse(overhaul.IsActive);

                target.SetActive(false);
                overhaul.TriggerAtTransform(target.transform);
                Assert.IsFalse(overhaul.IsActive);

                target.SetActive(true);
                overhaul.TriggerAtTransform(target.transform, 0.48f);
                Assert.IsTrue(overhaul.IsActive);

                target.transform.position = new Vector3(4.5f, 3.5f, 0f);
                overhaul.StepEffect(0.08f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(4.5f, overhaul.CoreCrystalRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(3.5f, overhaul.CoreCrystalRenderer.transform.position.y, 1e-3f);

                target.SetActive(false);
                overhaul.StepEffect(0.08f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.CoreCrystalRenderer.enabled);
                for (int i = 0; i < overhaul.NeedleRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.NeedleRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.SnowMoteRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.SnowMoteRenderers[i].enabled);
                }

                target.SetActive(true);
                overhaul.TriggerAtTransform(target.transform, 0.48f);
                overhaul.TriggerFrostBurst(new Vector3(1.0f, 1.5f, 0f), 0.48f);
                target.SetActive(false);
                overhaul.StepEffect(0.08f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(1.0f, overhaul.CoreCrystalRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(1.5f, overhaul.CoreCrystalRenderer.transform.position.y, 1e-3f);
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

                RpgLiveCombatCobaltFrostNeedleOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveCombatCobaltFrostNeedleOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveCombatCobaltFrostNeedleOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
