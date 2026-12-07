using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveArchiveSunbeamShimmerOverhaulTests
    {
        [Test]
        public void ArchiveSunbeamShimmer_ActivatesPixelSnappedShaftsAndDeactivatesWhenAnchorDestroyed()
        {
            GameObject host = null;
            GameObject windowAnchor = null;
            try
            {
                host = new GameObject("ArchiveSunbeamTestHost");
                windowAnchor = new GameObject("ArchiveClerestoryAnchor");
                windowAnchor.transform.position = new Vector3(4.06f, 6.13f, 0f);

                var overhaul = host.AddComponent<RpgLiveArchiveSunbeamShimmerOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.ShimmerPhase, 1e-4f);

                overhaul.ActivateOnTransform(windowAnchor.transform, 4.0f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(RpgLiveArchiveSunbeamShimmerOverhaul.ShaftCount, overhaul.SunbeamRenderers.Count);
                for (int i = 0; i < overhaul.SunbeamRenderers.Count; i++)
                {
                    var sr = overhaul.SunbeamRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    Assert.AreEqual(RpgLiveArchiveSunbeamShimmerOverhaul.PixelsPerUnit, sr.sprite.pixelsPerUnit, 1e-3f);
                    AssertQuantized(sr.transform.position);
                }

                Assert.AreEqual(RpgLiveArchiveSunbeamShimmerOverhaul.MoteCount, overhaul.DustMoteRenderers.Count);
                for (int i = 0; i < overhaul.DustMoteRenderers.Count; i++)
                {
                    var sr = overhaul.DustMoteRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.StepEffect(1.0f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.25f, overhaul.ShimmerPhase, 1e-3f);

                Object.DestroyImmediate(windowAnchor);
                windowAnchor = null;

                overhaul.StepEffect(0.10f);
                Assert.IsFalse(overhaul.IsActive);
                for (int i = 0; i < overhaul.SunbeamRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.SunbeamRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.DustMoteRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.DustMoteRenderers[i].enabled);
                }
            }
            finally
            {
                if (windowAnchor != null)
                {
                    Object.DestroyImmediate(windowAnchor);
                }

                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveArchiveSunbeamShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveArchiveSunbeamShimmerOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveArchiveSunbeamShimmerOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
