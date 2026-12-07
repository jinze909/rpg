using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCourtyardFountainRippleMistOverhaulTests
    {
        [Test]
        public void CourtyardFountain_ActivatesPixelSnappedRipplesAndDeactivatesWhenAnchorDestroyed()
        {
            GameObject host = null;
            GameObject anchor = null;
            try
            {
                host = new GameObject("CourtyardFountainTestHost");
                anchor = new GameObject("CourtyardFountainAnchor");
                anchor.transform.position = new Vector3(2.07f, 5.13f, 0f);

                var overhaul = host.AddComponent<RpgLiveCourtyardFountainRippleMistOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.CyclePhase, 1e-4f);

                overhaul.ActivateOnTransform(anchor.transform, 2.0f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.IsNotNull(overhaul.PlumeRenderer);
                Assert.IsTrue(overhaul.PlumeRenderer.enabled);
                Assert.IsNotNull(overhaul.PlumeRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.PlumeRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveCourtyardFountainRippleMistOverhaul.PixelsPerUnit, overhaul.PlumeRenderer.sprite.pixelsPerUnit, 1e-3f);
                AssertQuantized(overhaul.PlumeRenderer.transform.position);

                Assert.AreEqual(RpgLiveCourtyardFountainRippleMistOverhaul.RippleCount, overhaul.BasinRippleRenderers.Count);
                for (int i = 0; i < overhaul.BasinRippleRenderers.Count; i++)
                {
                    var sr = overhaul.BasinRippleRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                Assert.AreEqual(RpgLiveCourtyardFountainRippleMistOverhaul.DropletCount, overhaul.SprayDropletRenderers.Count);
                for (int i = 0; i < overhaul.SprayDropletRenderers.Count; i++)
                {
                    var sr = overhaul.SprayDropletRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.StepEffect(0.50f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.25f, overhaul.CyclePhase, 1e-3f);
                AssertQuantized(overhaul.PlumeRenderer.transform.position);

                Object.DestroyImmediate(anchor);
                anchor = null;

                overhaul.StepEffect(0.10f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.PlumeRenderer.enabled);
                for (int i = 0; i < overhaul.BasinRippleRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.BasinRippleRenderers[i].enabled);
                }

                for (int i = 0; i < overhaul.SprayDropletRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.SprayDropletRenderers[i].enabled);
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

                RpgLiveCourtyardFountainRippleMistOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void CourtyardFountain_RejectsInactiveAnchorAndClearsOwnershipOnFixedOverride()
        {
            GameObject host = null;
            GameObject anchor = null;
            try
            {
                host = new GameObject("CourtyardFountainLifecycleHost");
                anchor = new GameObject("CourtyardFountainLifecycleAnchor");
                anchor.transform.position = new Vector3(3.0f, 4.0f, 0f);

                var overhaul = host.AddComponent<RpgLiveCourtyardFountainRippleMistOverhaul>();

                overhaul.ActivateOnTransform(null);
                Assert.IsFalse(overhaul.IsActive);

                anchor.SetActive(false);
                overhaul.ActivateOnTransform(anchor.transform);
                Assert.IsFalse(overhaul.IsActive);

                anchor.SetActive(true);
                overhaul.ActivateOnTransform(anchor.transform, 2.0f);
                Assert.IsTrue(overhaul.IsActive);

                anchor.SetActive(false);
                overhaul.StepEffect(0.10f);
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.PlumeRenderer.enabled);

                anchor.SetActive(true);
                overhaul.ActivateOnTransform(anchor.transform, 2.0f);
                overhaul.ActivateAt(new Vector3(1.0f, 1.0f, 0f), 2.0f);
                anchor.transform.position = new Vector3(8.0f, 8.0f, 0f);
                anchor.SetActive(false);
                overhaul.StepEffect(0.10f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(1.0f, overhaul.PlumeRenderer.transform.position.x, 1e-3f);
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

                RpgLiveCourtyardFountainRippleMistOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveCourtyardFountainRippleMistOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveCourtyardFountainRippleMistOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
