using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCoastalBreezeRibbonPetalOverhaulTests
    {
        [Test]
        public void TriggerBreezeGust_GlidesPointFilteredRibbonAndQuantizedPetals_AndExpiresCleanly()
        {
            var host = new GameObject("CoastalBreezeGustTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCoastalBreezeRibbonPetalOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveCoastalBreezeRibbonPetalOverhaul.PetalCount, overhaul.PetalRendererCount);

                Vector3 origin = new Vector3(-1.0f, 0.5f, 0.0f);
                overhaul.TriggerBreezeGust(origin, 1f, 1.10f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.BreezeRibbonRenderer);
                Assert.IsTrue(overhaul.BreezeRibbonRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.BreezeRibbonRenderer.sprite.texture.filterMode);

                float initialRibbonX = overhaul.BreezeRibbonRenderer.transform.position.x;
                float initialPetal0X = overhaul.GetPetalRenderer(0).transform.position.x;

                overhaul.AdvanceEffect(0.35f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.BreezeRibbonRenderer.transform.position.x, initialRibbonX);
                Assert.Greater(overhaul.GetPetalRenderer(0).transform.position.x, initialPetal0X);
                AssertQuantized(overhaul.BreezeRibbonRenderer.transform.position);

                for (int i = 0; i < overhaul.PetalRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetPetalRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.85f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.BreezeRibbonRenderer.enabled);
                for (int i = 0; i < overhaul.PetalRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetPetalRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCoastalBreezeRibbonPetalOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesRibbonAndPetals()
        {
            var host = new GameObject("CoastalBreezeStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCoastalBreezeRibbonPetalOverhaul>();

                overhaul.TriggerBreezeGust(Vector3.zero, -1f, 1.10f);
                overhaul.AdvanceEffect(0.25f);
                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.AreEqual(-1f, overhaul.GustDirectionX, 1e-4f);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.BreezeRibbonRenderer.enabled);
                for (int i = 0; i < overhaul.PetalRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetPetalRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveCoastalBreezeRibbonPetalOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertQuantized(Vector3 pos)
        {
            const float step = 1f / 16f;
            float snappedX = Mathf.Round(pos.x / step) * step;
            float snappedY = Mathf.Round(pos.y / step) * step;
            Assert.AreEqual(snappedX, pos.x, 1e-4f);
            Assert.AreEqual(snappedY, pos.y, 1e-4f);
        }
    }
}
