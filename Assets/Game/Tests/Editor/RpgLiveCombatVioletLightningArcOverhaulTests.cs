using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatVioletLightningArcOverhaulTests
    {
        [Test]
        public void VioletLightningArc_ActivatesPixelSnappedSegmentsAndReturnsDormantOnExpiry()
        {
            GameObject host = null;
            try
            {
                host = new GameObject("VioletLightningArcTestHost");
                var overhaul = host.AddComponent<RpgLiveCombatVioletLightningArcOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.NormalizedProgress, 1e-4f);

                overhaul.TriggerLightningArc(
                    new Vector3(1.07f, 2.04f, 0f),
                    new Vector3(4.12f, 2.53f, 0f),
                    0.40f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(RpgLiveCombatVioletLightningArcOverhaul.NodeCount, overhaul.NodeRenderers.Count);
                Assert.AreEqual(RpgLiveCombatVioletLightningArcOverhaul.ArcSegmentCount, overhaul.ArcSegmentRenderers.Count);
                Assert.AreEqual(RpgLiveCombatVioletLightningArcOverhaul.SparkCount, overhaul.SparkRenderers.Count);

                for (int i = 0; i < overhaul.NodeRenderers.Count; i++)
                {
                    var sr = overhaul.NodeRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    Assert.AreEqual(RpgLiveCombatVioletLightningArcOverhaul.PixelsPerUnit, sr.sprite.pixelsPerUnit, 1e-3f);
                    AssertQuantized(sr.transform.position);
                }

                for (int i = 0; i < overhaul.ArcSegmentRenderers.Count; i++)
                {
                    var sr = overhaul.ArcSegmentRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                for (int i = 0; i < overhaul.SparkRenderers.Count; i++)
                {
                    var sr = overhaul.SparkRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.StepEffect(0.20f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.50f, overhaul.NormalizedProgress, 1e-3f);
                AssertQuantized(overhaul.ArcSegmentRenderers[1].transform.position);

                overhaul.StepEffect(0.25f);
                Assert.IsFalse(overhaul.IsActive);
                for (int i = 0; i < overhaul.NodeRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.NodeRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.ArcSegmentRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.ArcSegmentRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.SparkRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.SparkRenderers[i].enabled);
                }
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveCombatVioletLightningArcOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveCombatVioletLightningArcOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveCombatVioletLightningArcOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
