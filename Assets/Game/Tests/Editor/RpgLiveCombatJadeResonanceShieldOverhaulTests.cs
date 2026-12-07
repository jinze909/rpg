using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatJadeResonanceShieldOverhaulTests
    {
        [Test]
        public void JadeResonanceShield_ActivatesPixelSnappedWardAndReturnsDormantOnExpiry()
        {
            GameObject host = null;
            try
            {
                host = new GameObject("JadeResonanceShieldTestHost");
                var overhaul = host.AddComponent<RpgLiveCombatJadeResonanceShieldOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.NormalizedProgress, 1e-4f);

                overhaul.TriggerShieldPulse(new Vector3(2.14f, 3.09f, 0f), 0.50f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.IsNotNull(overhaul.CoreShieldRenderer);
                Assert.IsTrue(overhaul.CoreShieldRenderer.enabled);
                Assert.IsNotNull(overhaul.CoreShieldRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.CoreShieldRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatJadeResonanceShieldOverhaul.PixelsPerUnit, overhaul.CoreShieldRenderer.sprite.pixelsPerUnit, 1e-3f);
                AssertQuantized(overhaul.CoreShieldRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatJadeResonanceShieldOverhaul.RippleCount, overhaul.RippleRenderers.Count);
                for (int i = 0; i < overhaul.RippleRenderers.Count; i++)
                {
                    var sr = overhaul.RippleRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                Assert.AreEqual(RpgLiveCombatJadeResonanceShieldOverhaul.ShardCount, overhaul.ShardRenderers.Count);
                for (int i = 0; i < overhaul.ShardRenderers.Count; i++)
                {
                    var sr = overhaul.ShardRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                float initialRippleScale = overhaul.RippleRenderers[0].transform.localScale.x;
                overhaul.StepEffect(0.25f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.50f, overhaul.NormalizedProgress, 1e-3f);
                Assert.Greater(overhaul.RippleRenderers[0].transform.localScale.x, initialRippleScale);
                AssertQuantized(overhaul.ShardRenderers[0].transform.position);

                overhaul.StepEffect(0.30f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.CoreShieldRenderer.enabled);
                for (int i = 0; i < overhaul.RippleRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.RippleRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.ShardRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.ShardRenderers[i].enabled);
                }
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveCombatJadeResonanceShieldOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveCombatJadeResonanceShieldOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveCombatJadeResonanceShieldOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
