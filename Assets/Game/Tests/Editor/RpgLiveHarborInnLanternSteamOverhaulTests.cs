using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborInnLanternSteamOverhaulTests
    {
        [Test]
        public void HarborInnLanternSteam_ActivatesPixelSnappedSwayAndDeactivatesCleanly()
        {
            GameObject host = null;
            try
            {
                host = new GameObject("HarborInnLanternSteamTestHost");
                var overhaul = host.AddComponent<RpgLiveHarborInnLanternSteamOverhaul>();

                Assert.IsFalse(overhaul.IsActive);
                Assert.AreEqual(0f, overhaul.SwayPhase, 1e-4f);

                overhaul.ActivateAt(new Vector3(5.07f, 4.11f, 0f), 4.0f);

                Assert.IsTrue(overhaul.IsActive);
                Assert.IsNotNull(overhaul.LanternBodyRenderer);
                Assert.IsTrue(overhaul.LanternBodyRenderer.enabled);
                Assert.IsNotNull(overhaul.LanternBodyRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.LanternBodyRenderer.sprite.texture.filterMode);
                Assert.AreEqual(RpgLiveHarborInnLanternSteamOverhaul.PixelsPerUnit, overhaul.LanternBodyRenderer.sprite.pixelsPerUnit, 1e-3f);
                AssertQuantized(overhaul.LanternBodyRenderer.transform.position);

                Assert.IsNotNull(overhaul.LanternGlowRenderer);
                Assert.IsTrue(overhaul.LanternGlowRenderer.enabled);
                Assert.IsNotNull(overhaul.LanternGlowRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.LanternGlowRenderer.sprite.texture.filterMode);
                AssertQuantized(overhaul.LanternGlowRenderer.transform.position);

                Assert.AreEqual(RpgLiveHarborInnLanternSteamOverhaul.SteamWispCount, overhaul.SteamWispRenderers.Count);
                for (int i = 0; i < overhaul.SteamWispRenderers.Count; i++)
                {
                    var sr = overhaul.SteamWispRenderers[i];
                    Assert.IsNotNull(sr);
                    Assert.IsNotNull(sr.sprite);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                float initialLanternAngle = overhaul.LanternBodyRenderer.transform.eulerAngles.z;
                overhaul.StepEffect(1.0f);
                Assert.IsTrue(overhaul.IsActive);
                Assert.AreEqual(0.25f, overhaul.SwayPhase, 1e-3f);
                Assert.AreNotEqual(initialLanternAngle, overhaul.LanternBodyRenderer.transform.eulerAngles.z);

                overhaul.Deactivate();
                Assert.IsFalse(overhaul.IsActive);
                Assert.IsFalse(overhaul.LanternBodyRenderer.enabled);
                Assert.IsFalse(overhaul.LanternGlowRenderer.enabled);
                for (int i = 0; i < overhaul.SteamWispRenderers.Count; i++)
                {
                    Assert.IsFalse(overhaul.SteamWispRenderers[i].enabled);
                }
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveHarborInnLanternSteamOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AnchorLifecycleDoesNotLeaveSteamAtOldSceneOrOverrideFixedPosition()
        {
            var host = new GameObject("Inn visual probe");
            var anchor = new GameObject("Inn anchor");
            try
            {
                var effect = host.AddComponent<RpgLiveHarborInnLanternSteamOverhaul>();
                anchor.transform.position = new Vector3(2f, 3f, 0f);
                effect.ActivateOnTransform(anchor.transform);
                anchor.transform.position = new Vector3(4f, 5f, 0f);
                effect.StepEffect(0.1f);
                Assert.AreEqual(anchor.transform.position, effect.LanternBodyRenderer.transform.position);

                Vector3 fixedPosition = new Vector3(7f, 8f, 0f);
                effect.ActivateAt(fixedPosition);
                anchor.transform.position = Vector3.zero;
                effect.StepEffect(0.1f);
                Assert.AreEqual(fixedPosition, effect.LanternBodyRenderer.transform.position);

                effect.ActivateOnTransform(anchor.transform);
                anchor.SetActive(false);
                effect.StepEffect(0.1f);
                Assert.IsFalse(effect.IsActive);
                Assert.IsFalse(effect.LanternBodyRenderer.enabled);
                Assert.IsFalse(effect.LanternGlowRenderer.enabled);
                foreach (var wisp in effect.SteamWispRenderers)
                    Assert.IsFalse(wisp.enabled);

                effect.ActivateOnTransform(anchor.transform);
                Assert.IsFalse(effect.IsActive);
                anchor.SetActive(true);
                effect.ActivateOnTransform(anchor.transform);
                Object.DestroyImmediate(anchor);
                effect.StepEffect(0.1f);
                Assert.IsFalse(effect.IsActive);
                Assert.IsFalse(effect.LanternBodyRenderer.enabled);

                effect.ActivateAt(fixedPosition);
                effect.ActivateOnTransform(null);
                Assert.IsFalse(effect.IsActive);
            }
            finally
            {
                if (anchor != null) Object.DestroyImmediate(anchor);
                Object.DestroyImmediate(host);
                RpgLiveHarborInnLanternSteamOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 position)
        {
            float scaledX = position.x * RpgLiveHarborInnLanternSteamOverhaul.PixelsPerUnit;
            float scaledY = position.y * RpgLiveHarborInnLanternSteamOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 1e-3f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 1e-3f);
        }
    }
}
