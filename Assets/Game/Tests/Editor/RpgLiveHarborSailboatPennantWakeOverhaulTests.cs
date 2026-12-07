using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborSailboatPennantWakeOverhaulTests
    {
        [Test]
        public void HarborSailboatPennantWake_ActivatesPixelSnappedAndDeactivatesWhenAnchorDisabled()
        {
            GameObject host = null;
            GameObject anchor = null;
            try
            {
                host = new GameObject("HarborSailboatPennantTestHost");
                anchor = new GameObject("HarborSailboatMastAnchor");
                anchor.transform.position = new Vector3(3.08f, 6.14f, 0f);

                var overhaul = host.AddComponent<RpgLiveHarborSailboatPennantWakeOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.FlutterPhase, 1e-4f);

                overhaul.ActivateOnTransform(anchor.transform, 2.0f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.IsNotNull(overhaul.PennantRenderer);
                Assert.IsTrue(overhaul.PennantRenderer.enabled);
                Assert.IsNotNull(overhaul.PennantRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.PennantRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborSailboatPennantWakeOverhaul.PixelsPerUnit, overhaul.PennantRenderer.sprite.pixelsPerUnit, 1e-3f);
                AssertQuantized(overhaul.PennantRenderer.transform.position);

                Assert.AreEqual(RpgLiveHarborSailboatPennantWakeOverhaul.WakeGlintCount, overhaul.WakeGlintRenderers.Count);
                for (int i = 0; i < overhaul.WakeGlintRenderers.Count; i++)
                {
                    var sr = overhaul.WakeGlintRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                Assert.AreEqual(RpgLiveHarborSailboatPennantWakeOverhaul.SpraySparkleCount, overhaul.SpraySparkleRenderers.Count);
                for (int i = 0; i < overhaul.SpraySparkleRenderers.Count; i++)
                {
                    var sr = overhaul.SpraySparkleRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.StepEffect(0.50f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.25f, overhaul.FlutterPhase, 1e-3f);

                anchor.SetActive(false);
                overhaul.StepEffect(0.10f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.PennantRenderer.enabled);
                for (int i = 0; i < overhaul.WakeGlintRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.WakeGlintRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.SpraySparkleRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.SpraySparkleRenderers[i].enabled);
                }
            }
            finally
            {
                if (anchor != null)
                {
                    Object.DestroyImmediate(anchor);
                }

                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveHarborSailboatPennantWakeOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveHarborSailboatPennantWakeOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveHarborSailboatPennantWakeOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
