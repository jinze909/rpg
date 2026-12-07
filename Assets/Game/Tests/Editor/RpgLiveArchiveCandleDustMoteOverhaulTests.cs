using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveArchiveCandleDustMoteOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeActivation()
        {
            var go = new GameObject("ArchiveCandleTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveArchiveCandleDustMoteOverhaul>();

                Assert.IsFalse(overhaul.IsCandleActive);
                Assert.AreEqual(0f, overhaul.CandleTimeSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveArchiveCandleDustMoteOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateArchiveCandle_EnablesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("ArchiveCandleTest_Activate");
            try
            {
                var overhaul = go.AddComponent<RpgLiveArchiveCandleDustMoteOverhaul>();
                overhaul.ActivateArchiveCandle(new Vector3(-0.67f, 1.43f, 0f));

                Assert.IsTrue(overhaul.IsCandleActive);
                Assert.IsNotNull(overhaul.FlameRenderer);
                Assert.IsTrue(overhaul.FlameRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.FlameRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.FlameRenderer.transform.position);

                Assert.IsNotNull(overhaul.GlowRenderer);
                Assert.IsTrue(overhaul.GlowRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.GlowRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.GlowRenderer.transform.position);

                Assert.AreEqual(RpgLiveArchiveCandleDustMoteOverhaul.ParchmentDustCount, overhaul.ParchmentDustRendererCount);
                for (int i = 0; i < overhaul.ParchmentDustRendererCount; i++)
                {
                    var mote = overhaul.GetParchmentDustRenderer(i);
                    Assert.IsNotNull(mote);
                    Assert.IsTrue(mote.enabled);
                    Assert.AreEqual(FilterMode.Point, mote.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(mote.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveArchiveCandleDustMoteOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceCandlelight_UpdatesFlickerAndMotesAndDeactivatesCleanly()
        {
            var go = new GameObject("ArchiveCandleTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveArchiveCandleDustMoteOverhaul>();
                overhaul.ActivateArchiveCandle(new Vector3(0.5f, 1.0f, 0f));

                Vector3 initialFlameScale = overhaul.FlameRenderer.transform.localScale;
                Vector3 initialMotePos = overhaul.GetParchmentDustRenderer(0).transform.position;

                overhaul.AdvanceCandlelight(0.45f);

                Assert.IsTrue(overhaul.IsCandleActive);
                Assert.AreNotEqual(initialFlameScale, overhaul.FlameRenderer.transform.localScale);
                Assert.AreNotEqual(initialMotePos, overhaul.GetParchmentDustRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetParchmentDustRenderer(0).transform.position);

                overhaul.DeactivateArchiveCandle();

                Assert.IsFalse(overhaul.IsCandleActive);
                Assert.IsFalse(overhaul.FlameRenderer.enabled);
                Assert.IsFalse(overhaul.GlowRenderer.enabled);
                for (int i = 0; i < overhaul.ParchmentDustRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetParchmentDustRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveArchiveCandleDustMoteOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpAndRebuildsOnReactivation()
        {
            var go = new GameObject("ArchiveCandleTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveArchiveCandleDustMoteOverhaul>();
                overhaul.ActivateArchiveCandle(Vector3.zero);
                overhaul.DeactivateArchiveCandle();

                RpgLiveArchiveCandleDustMoteOverhaul.ReleaseCachedSprites();

                overhaul.ActivateArchiveCandle(new Vector3(0.29f, -0.63f, 0f));

                Assert.IsTrue(overhaul.IsCandleActive);
                Assert.IsNotNull(overhaul.FlameRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.FlameRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.FlameRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveArchiveCandleDustMoteOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveArchiveCandleDustMoteOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveArchiveCandleDustMoteOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
