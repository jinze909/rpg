using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatObsidianGravityWellOverhaulTests
    {
        [Test]
        public void ObsidianGravityWell_ContractsInwardPixelSnappedAndReturnsDormantOnExpiry()
        {
            GameObject host = null;
            GameObject target = null;
            try
            {
                host = new GameObject("ObsidianGravityWellTestHost");
                target = new GameObject("ObsidianGravityTarget");
                target.transform.position = new Vector3(3.13f, 2.08f, 0f);

                var overhaul = host.AddComponent<RpgLiveCombatObsidianGravityWellOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.NormalizedProgress, 1e-4f);

                overhaul.TriggerOnTransform(target.transform, 0.50f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.IsNotNull(overhaul.CoreWellRenderer);
                Assert.IsTrue(overhaul.CoreWellRenderer.enabled);
                Assert.IsNotNull(overhaul.CoreWellRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.CoreWellRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCombatObsidianGravityWellOverhaul.PixelsPerUnit, overhaul.CoreWellRenderer.sprite.pixelsPerUnit, 1e-3f);
                AssertQuantized(overhaul.CoreWellRenderer.transform.position);

                Assert.AreEqual(RpgLiveCombatObsidianGravityWellOverhaul.RingCount, overhaul.ImplosionRingRenderers.Count);
                for (int i = 0; i < overhaul.ImplosionRingRenderers.Count; i++)
                {
                    var sr = overhaul.ImplosionRingRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                Assert.AreEqual(RpgLiveCombatObsidianGravityWellOverhaul.ShardCount, overhaul.DebrisShardRenderers.Count);
                for (int i = 0; i < overhaul.DebrisShardRenderers.Count; i++)
                {
                    var sr = overhaul.DebrisShardRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                float initialRingScale = overhaul.ImplosionRingRenderers[0].transform.localScale.x;
                overhaul.StepEffect(0.25f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.50f, overhaul.NormalizedProgress, 1e-3f);
                Assert.Less(overhaul.ImplosionRingRenderers[0].transform.localScale.x, initialRingScale);
                AssertQuantized(overhaul.DebrisShardRenderers[0].transform.position);

                overhaul.StepEffect(0.30f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.CoreWellRenderer.enabled);
                for (int i = 0; i < overhaul.ImplosionRingRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.ImplosionRingRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.DebrisShardRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.DebrisShardRenderers[i].enabled);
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

                RpgLiveCombatObsidianGravityWellOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveCombatObsidianGravityWellOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveCombatObsidianGravityWellOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
