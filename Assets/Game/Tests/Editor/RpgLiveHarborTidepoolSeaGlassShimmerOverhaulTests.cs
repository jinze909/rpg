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

        [Test]
        public void ActivateOnTransform_RejectsNullAndInactiveTidepoolAnchors()
        {
            var go = new GameObject("TidepoolSeaGlassTest_RejectInvalidAnchor");
            var inactiveAnchor = new GameObject("InactiveTidepoolAnchor");
            inactiveAnchor.SetActive(false);
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborTidepoolSeaGlassShimmerOverhaul>();

                overhaul.ActivateOnTransform(null);
                Assert.IsFalse(overhaul.IsShimmerActive);
                Assert.IsNull(overhaul.TidepoolAnchor);

                overhaul.ActivateOnTransform(inactiveAnchor.transform);
                Assert.IsFalse(overhaul.IsShimmerActive);
                Assert.IsNull(overhaul.TidepoolAnchor);
            }
            finally
            {
                Object.DestroyImmediate(inactiveAnchor);
                Object.DestroyImmediate(go);
                RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateOnTransform_FollowsMovingTidepoolAndDeactivatesWhenDisabled()
        {
            var go = new GameObject("TidepoolSeaGlassTest_FollowDisable");
            var anchor = new GameObject("LiveTidepoolAnchor");
            anchor.transform.position = new Vector3(1.11f, -0.73f, 0f);
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborTidepoolSeaGlassShimmerOverhaul>();
                overhaul.ActivateOnTransform(anchor.transform);

                Assert.IsTrue(overhaul.IsShimmerActive);
                Assert.AreSame(anchor.transform, overhaul.TidepoolAnchor);
                Vector3 initialCausticPos = overhaul.CausticRenderer.transform.position;
                AssertSnappedToPixelGrid(initialCausticPos);

                anchor.transform.position = new Vector3(3.41f, 1.29f, 0f);
                overhaul.AdvanceShimmer(0.25f);

                Assert.IsTrue(overhaul.IsShimmerActive);
                Assert.AreNotEqual(initialCausticPos, overhaul.CausticRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.CausticRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.GetSeaGlassGlintRenderer(0).transform.position);

                anchor.SetActive(false);
                overhaul.AdvanceShimmer(0.10f);

                Assert.IsFalse(overhaul.IsShimmerActive);
                Assert.IsNull(overhaul.TidepoolAnchor);
                Assert.IsFalse(overhaul.CausticRenderer.enabled);
                for (int i = 0; i < overhaul.SeaGlassGlintRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSeaGlassGlintRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(anchor);
                Object.DestroyImmediate(go);
                RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateOnTransform_DeactivatesWhenTidepoolAnchorDestroyedMidShimmer()
        {
            var go = new GameObject("TidepoolSeaGlassTest_DestroyAnchor");
            var anchor = new GameObject("EphemeralTidepoolAnchor");
            anchor.transform.position = new Vector3(-2.09f, 0.53f, 0f);
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborTidepoolSeaGlassShimmerOverhaul>();
                overhaul.ActivateOnTransform(anchor.transform);

                Assert.IsTrue(overhaul.IsShimmerActive);

                Object.DestroyImmediate(anchor);
                anchor = null;

                overhaul.AdvanceShimmer(0.15f);

                Assert.IsFalse(overhaul.IsShimmerActive);
                Assert.IsNull(overhaul.TidepoolAnchor);
                Assert.IsFalse(overhaul.CausticRenderer.enabled);
                for (int i = 0; i < overhaul.SeaGlassGlintRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSeaGlassGlintRenderer(i).enabled);
                }
            }
            finally
            {
                if (anchor != null)
                {
                    Object.DestroyImmediate(anchor);
                }

                Object.DestroyImmediate(go);
                RpgLiveHarborTidepoolSeaGlassShimmerOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateTidepoolShimmer_FixedPositionClearsTidepoolAnchorOwnership()
        {
            var go = new GameObject("TidepoolSeaGlassTest_FixedOverride");
            var anchor = new GameObject("PriorTidepoolAnchor");
            anchor.transform.position = new Vector3(0.5f, 1.5f, 0f);
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborTidepoolSeaGlassShimmerOverhaul>();
                overhaul.ActivateOnTransform(anchor.transform);
                Assert.AreSame(anchor.transform, overhaul.TidepoolAnchor);

                overhaul.ActivateTidepoolShimmer(new Vector3(2.0f, -1.0f, 0f));
                Assert.IsTrue(overhaul.IsShimmerActive);
                Assert.IsNull(overhaul.TidepoolAnchor);

                anchor.SetActive(false);
                overhaul.AdvanceShimmer(0.20f);

                Assert.IsTrue(overhaul.IsShimmerActive);
                Assert.IsTrue(overhaul.CausticRenderer.enabled);
                AssertSnappedToPixelGrid(overhaul.CausticRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(anchor);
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
