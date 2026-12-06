using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborTidepoolSeaGlassShimmerOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeActivation()
        {
            var go = new GameObject("TidepoolSeaGlassTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborTidepoolSeaGlassShimmerOverhaul>();

                Assert.IsFalse(overhaul.IsShimmerActive);
                Assert.AreEqual(0f, overhaul.ShimmerTimeSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateTidepoolShimmer_EnablesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("TidepoolSeaGlassTest_Activate");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborTidepoolSeaGlassShimmerOverhaul>();
                overhaul.ActivateTidepoolShimmer(new Vector3(2.33f, -0.61f, 0f));

                Assert.IsTrue(overhaul.IsShimmerActive);
                Assert.IsNotNull(overhaul.CausticRenderer);
                Assert.IsTrue(overhaul.CausticRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CausticRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CausticRenderer.transform.position);

                Assert.AreEqual(RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.SeaGlassGlintCount, overhaul.SeaGlassGlintRendererCount);
                for (int i = 0; i < overhaul.SeaGlassGlintRendererCount; i++)
                {
                    var glint = overhaul.GetSeaGlassGlintRenderer(i);
                    Assert.IsNotNull(glint);
                    Assert.IsTrue(glint.enabled);
                    Assert.AreEqual(FilterMode.Point, glint.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(glint.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceShimmer_UpdatesCausticAndGlintsAndDeactivatesCleanly()
        {
            var go = new GameObject("TidepoolSeaGlassTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborTidepoolSeaGlassShimmerOverhaul>();
                overhaul.ActivateTidepoolShimmer(new Vector3(0.5f, -0.5f, 0f));

                Vector3 initialScale = overhaul.CausticRenderer.transform.localScale;
                Color initialGlintColor = overhaul.GetSeaGlassGlintRenderer(0).color;

                overhaul.AdvanceShimmer(0.75f);

                Assert.IsTrue(overhaul.IsShimmerActive);
                Assert.AreNotEqual(initialScale, overhaul.CausticRenderer.transform.localScale);
                Assert.AreNotEqual(initialGlintColor, overhaul.GetSeaGlassGlintRenderer(0).color);
                AssertSnappedToPixelGrid(overhaul.GetSeaGlassGlintRenderer(0).transform.position);

                overhaul.DeactivateTidepoolShimmer();

                Assert.IsFalse(overhaul.IsShimmerActive);
                Assert.IsFalse(overhaul.CausticRenderer.enabled);
                for (int i = 0; i < overhaul.SeaGlassGlintRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSeaGlassGlintRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpAndRebuildsOnReactivation()
        {
            var go = new GameObject("TidepoolSeaGlassTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborTidepoolSeaGlassShimmerOverhaul>();
                overhaul.ActivateTidepoolShimmer(Vector3.zero);
                overhaul.DeactivateTidepoolShimmer();

                RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.ReleaseCachedSprites();

                overhaul.ActivateTidepoolShimmer(new Vector3(-0.27f, 0.89f, 0f));

                Assert.IsTrue(overhaul.IsShimmerActive);
                Assert.IsNotNull(overhaul.CausticRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.CausticRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CausticRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
