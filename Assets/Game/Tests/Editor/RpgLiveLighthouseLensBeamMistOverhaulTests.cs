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

        [Test]
        public void LighthouseBeacon_InvalidatesStaleAnchorsAndClearsOwnershipOnFixedOverride()
        {
            GameObject host = null;
            GameObject anchor = null;
            try
            {
                host = new GameObject("LighthouseAnchorLifecycleHost");
                anchor = new GameObject("LighthouseLanternAnchor");
                anchor.transform.position = new Vector3(2.0f, 3.0f, 0f);

                var overhaul = host.AddComponent<RpgLiveLighthouseLensBeamMistOverhaul>();

                overhaul.ActivateOnTransform(null);
                Assert.IsFalse(overhaul.IsActive);

                anchor.SetActive(false);
                overhaul.ActivateOnTransform(anchor.transform);
                Assert.IsFalse(overhaul.IsActive);

                anchor.SetActive(true);
                overhaul.ActivateOnTransform(anchor.transform, 4.0f);
                Assert.IsTrue(overhaul.IsActive);

                anchor.transform.position = new Vector3(5.0f, 6.0f, 0f);
                overhaul.StepEffect(0.25f);
                Assert.AreEqual(5.0f, overhaul.LensCoreRenderer.transform.position.x, 1e-3f);

                overhaul.ActivateAt(new Vector3(1.0f, 1.0f, 0f), 4.0f);
                anchor.transform.position = new Vector3(9.0f, 9.0f, 0f);
                anchor.SetActive(false);
                overhaul.StepEffect(0.25f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(1.0f, overhaul.LensCoreRenderer.transform.position.x, 1e-3f);

                anchor.SetActive(true);
                overhaul.ActivateOnTransform(anchor.transform, 4.0f);
                Assert.IsTrue(overhaul.IsActive);

                anchor.SetActive(false);
                overhaul.StepEffect(0.10f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.LensCoreRenderer.enabled);

                anchor.SetActive(true);
                overhaul.ActivateOnTransform(anchor.transform, 4.0f);
                Assert.IsTrue(overhaul.IsActive);

                Object.DestroyImmediate(anchor);
                anchor = null;
                overhaul.StepEffect(0.10f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.LensCoreRenderer.enabled);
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
