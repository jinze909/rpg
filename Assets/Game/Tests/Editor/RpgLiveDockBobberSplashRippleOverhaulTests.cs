using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveDockBobberSplashRippleOverhaulTests
    {
        [Test]
        public void TriggerBobberSplash_RendersPointFilteredBobberRipplesAndDroplets_AndExpiresCleanly()
        {
            var host = new GameObject("DockBobberSplashTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveDockBobberSplashRippleOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveDockBobberSplashRippleOverhaul.RippleCount, overhaul.RippleRendererCount);
                Assert.AreEqual(RpgLiveDockBobberSplashRippleOverhaul.DropletCount, overhaul.DropletRendererCount);

                Vector3 origin = new Vector3(4.0f, -1.5f, 0.0f);
                overhaul.TriggerBobberSplash(origin, 0.90f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.BobberRenderer);
                Assert.IsTrue(overhaul.BobberRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.BobberRenderer.sprite.texture.filterMode);

                float initialRipple0Scale = overhaul.GetRippleRenderer(0).transform.localScale.x;
                float initialDroplet1Y = overhaul.GetDropletRenderer(1).transform.position.y;

                overhaul.AdvanceEffect(0.25f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.GetRippleRenderer(0).transform.localScale.x, initialRipple0Scale);
                Assert.Greater(overhaul.GetDropletRenderer(1).transform.position.y, initialDroplet1Y);
                AssertQuantized(overhaul.BobberRenderer.transform.position);

                for (int i = 0; i < overhaul.RippleRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetRippleRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                for (int i = 0; i < overhaul.DropletRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetDropletRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.80f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.BobberRenderer.enabled);
                for (int i = 0; i < overhaul.RippleRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetRippleRenderer(i).enabled);
                }

                for (int i = 0; i < overhaul.DropletRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetDropletRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveDockBobberSplashRippleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesAllRenderers()
        {
            var host = new GameObject("DockBobberStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveDockBobberSplashRippleOverhaul>();

                overhaul.TriggerBobberSplash(Vector3.zero, 0.90f);
                overhaul.AdvanceEffect(0.20f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.BobberRenderer.enabled);
                for (int i = 0; i < overhaul.RippleRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetRippleRenderer(i).enabled);
                }

                for (int i = 0; i < overhaul.DropletRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetDropletRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveDockBobberSplashRippleOverhaul.ReleaseCachedSprites();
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
