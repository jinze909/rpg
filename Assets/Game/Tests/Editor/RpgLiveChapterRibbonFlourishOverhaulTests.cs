using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveChapterRibbonFlourishOverhaulTests
    {
        [Test]
        public void TriggerChapterFlourish_UnfurlsPointFilteredRibbonAndQuantizedStars_AndExpiresCleanly()
        {
            var host = new GameObject("ChapterRibbonFlourishTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveChapterRibbonFlourishOverhaul>();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.AreEqual(RpgLiveChapterRibbonFlourishOverhaul.StarlightCount, overhaul.StarlightRendererCount);

                Vector3 origin = new Vector3(0.0f, 2.0f, 0.0f);
                overhaul.TriggerChapterFlourish(origin, 1.20f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.IsNotNull(overhaul.RibbonRenderer);
                Assert.IsTrue(overhaul.RibbonRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.RibbonRenderer.sprite.texture.filterMode);

                float initialScaleX = overhaul.RibbonRenderer.transform.localScale.x;

                overhaul.AdvanceEffect(0.35f);

                Assert.IsTrue(overhaul.IsEffectActive);
                Assert.Greater(overhaul.RibbonRenderer.transform.localScale.x, initialScaleX);
                AssertQuantized(overhaul.RibbonRenderer.transform.position);

                for (int i = 0; i < overhaul.StarlightRendererCount; i++)
                {
                    SpriteRenderer sr = overhaul.GetStarlightRenderer(i);
                    Assert.IsNotNull(sr);
                    Assert.IsTrue(sr.enabled);
                    Assert.AreEqual(FilterMode.Point, sr.sprite.texture.filterMode);
                    AssertQuantized(sr.transform.position);
                }

                overhaul.AdvanceEffect(0.95f);

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.RibbonRenderer.enabled);
                for (int i = 0; i < overhaul.StarlightRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetStarlightRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveChapterRibbonFlourishOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void StopEffect_ImmediatelyDisablesRibbonAndStars()
        {
            var host = new GameObject("ChapterRibbonStopTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveChapterRibbonFlourishOverhaul>();

                overhaul.TriggerChapterFlourish(Vector3.zero, 1.20f);
                overhaul.AdvanceEffect(0.25f);
                Assert.IsTrue(overhaul.IsEffectActive);

                overhaul.StopEffect();

                Assert.IsFalse(overhaul.IsEffectActive);
                Assert.IsFalse(overhaul.RibbonRenderer.enabled);
                for (int i = 0; i < overhaul.StarlightRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetStarlightRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveChapterRibbonFlourishOverhaul.ReleaseCachedSprites();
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
