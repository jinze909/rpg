using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveLighthouseLensBeamMistOverhaulTests
    {
        [Test]
        public void LighthouseBeacon_ActivatesPixelSnappedBeamsAndDeactivatesCleanly()
        {
            GameObject host = null;
            try
            {
                host = new GameObject("LighthouseLensBeamTestHost");
                var overhaul = host.AddComponent<RpgLiveLighthouseLensBeamMistOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.SweepPhase, 1e-4f);

                overhaul.ActivateAt(new Vector3(4.09f, 7.14f, 0f), 4.0f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.IsNotNull(overhaul.LensCoreRenderer);
                Assert.IsTrue(overhaul.LensCoreRenderer.enabled);
                Assert.IsNotNull(overhaul.LensCoreRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.LensCoreRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveLighthouseLensBeamMistOverhaul.PixelsPerUnit, overhaul.LensCoreRenderer.sprite.pixelsPerUnit, 1e-3f);
                AssertQuantized(overhaul.LensCoreRenderer.transform.position);

                Assert.AreEqual(RpgLiveLighthouseLensBeamMistOverhaul.BeamCount, overhaul.BeamRenderers.Count);
                for (int i = 0; i < overhaul.BeamRenderers.Count; i++)
                {
                    var sr = overhaul.BeamRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                Assert.AreEqual(RpgLiveLighthouseLensBeamMistOverhaul.MistMoteCount, overhaul.MistMoteRenderers.Count);
                for (int i = 0; i < overhaul.MistMoteRenderers.Count; i++)
                {
                    var sr = overhaul.MistMoteRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                float initialBeamAngle = overhaul.BeamRenderers[0].transform.eulerAngles.z;
                overhaul.StepEffect(1.0f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.25f, overhaul.SweepPhase, 1e-3f);
                Assert.AreNotEqual(initialBeamAngle, overhaul.BeamRenderers[0].transform.eulerAngles.z);

                overhaul.Deactivate();
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.LensCoreRenderer.enabled);
                for (int i = 0; i < overhaul.BeamRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.BeamRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.MistMoteRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.MistMoteRenderers[i].enabled);
                }
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveLighthouseLensBeamMistOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveLighthouseLensBeamMistOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveLighthouseLensBeamMistOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
