using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatCelestialResonanceFinaleOverhaulTests
    {
        [Test]
        public void CelestialResonanceFinale_ActivatesPixelSnappedBurstAndReturnsDormantOnExpiry()
        {
            GameObject host = null;
            GameObject target = null;
            try
            {
                host = new GameObject("CelestialResonanceFinaleTestHost");
                target = new GameObject("CelestialResonanceTarget");
                target.transform.position = new Vector3(2.11f, 4.07f, 0f);

                var overhaul = host.AddComponent<RpgLiveCombatCelestialResonanceFinaleOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.NormalizedProgress, 1e-4f);

                overhaul.TriggerOnTransform(target.transform, 0.60f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.IsNotNull(overhaul.CrestRenderer);
                Assert.IsTrue(overhaul.CrestRenderer.enabled);
                Assert.IsNotNull(overhaul.CrestRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.CrestRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatCelestialResonanceFinaleOverhaul.PixelsPerUnit, overhaul.CrestRenderer.sprite.pixelsPerUnit, 1e-3f);
                AssertQuantized(overhaul.CrestRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatCelestialResonanceFinaleOverhaul.RingCount, overhaul.HarmonicRingRenderers.Count);
                for (int i = 0; i < overhaul.HarmonicRingRenderers.Count; i++)
                {
                    var sr = overhaul.HarmonicRingRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                Assert.AreEqual(RpgLiveCombatCelestialResonanceFinaleOverhaul.MoteCount, overhaul.StarlightMoteRenderers.Count);
                for (int i = 0; i < overhaul.StarlightMoteRenderers.Count; i++)
                {
                    var sr = overhaul.StarlightMoteRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                float initialRingScale = overhaul.HarmonicRingRenderers[0].transform.localScale.x;
                overhaul.StepEffect(0.30f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.50f, overhaul.NormalizedProgress, 1e-3f);
                Assert.Greater(overhaul.HarmonicRingRenderers[0].transform.localScale.x, initialRingScale);
                AssertQuantized(overhaul.StarlightMoteRenderers[0].transform.position);

                overhaul.StepEffect(0.35f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.CrestRenderer.enabled);
                for (int i = 0; i < overhaul.HarmonicRingRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.HarmonicRingRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.StarlightMoteRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.StarlightMoteRenderers[i].enabled);
                }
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

                RpgLiveCombatCelestialResonanceFinaleOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveCombatCelestialResonanceFinaleOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveCombatCelestialResonanceFinaleOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
