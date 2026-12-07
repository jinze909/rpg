using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborSignalFlagBreezeOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeActivation()
        {
            var go = new GameObject("SignalFlagTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborSignalFlagBreezeOverhaul>();

                Assert.IsFalse(overhaul.IsFlagActive);
                Assert.AreEqual(0f, overhaul.BreezeTimeSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborSignalFlagBreezeOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateSignalFlag_EnablesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("SignalFlagTest_Activate");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborSignalFlagBreezeOverhaul>();
                overhaul.ActivateSignalFlag(new Vector3(-0.73f, 2.19f, 0f));

                Assert.IsTrue(overhaul.IsFlagActive);
                Assert.IsNotNull(overhaul.PennantRenderer);
                Assert.IsTrue(overhaul.PennantRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.PennantRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.PennantRenderer.transform.position);

                Assert.IsNotNull(overhaul.FinialRenderer);
                Assert.IsTrue(overhaul.FinialRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.FinialRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.FinialRenderer.transform.position);

                Assert.AreEqual(RpgLiveHarborSignalFlagBreezeOverhaul.BreezeMoteCount, overhaul.BreezeMoteRendererCount);
                for (int i = 0; i < overhaul.BreezeMoteRendererCount; i++)
                {
                    var mote = overhaul.GetBreezeMoteRenderer(i);
                    Assert.IsNotNull(mote);
                    Assert.IsTrue(mote.enabled);
                    Assert.AreEqual(FilterMode.Point, mote.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(mote.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborSignalFlagBreezeOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceBreeze_UpdatesPennantAndMotesAndDeactivatesCleanly()
        {
            var go = new GameObject("SignalFlagTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborSignalFlagBreezeOverhaul>();
                overhaul.ActivateSignalFlag(new Vector3(1.0f, 2.0f, 0f));

                Vector3 initialScale = overhaul.PennantRenderer.transform.localScale;
                Vector3 initialMotePos = overhaul.GetBreezeMoteRenderer(0).transform.position;

                overhaul.AdvanceBreeze(0.45f);

                Assert.IsTrue(overhaul.IsFlagActive);
                Assert.AreNotEqual(initialScale, overhaul.PennantRenderer.transform.localScale);
                Assert.AreNotEqual(initialMotePos, overhaul.GetBreezeMoteRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.PennantRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.GetBreezeMoteRenderer(0).transform.position);

                overhaul.DeactivateSignalFlag();

                Assert.IsFalse(overhaul.IsFlagActive);
                Assert.IsFalse(overhaul.PennantRenderer.enabled);
                Assert.IsFalse(overhaul.FinialRenderer.enabled);
                for (int i = 0; i < overhaul.BreezeMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetBreezeMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborSignalFlagBreezeOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpAndRebuildsOnReactivation()
        {
            var go = new GameObject("SignalFlagTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborSignalFlagBreezeOverhaul>();
                overhaul.ActivateSignalFlag(Vector3.zero);
                overhaul.DeactivateSignalFlag();

                RpgLiveHarborSignalFlagBreezeOverhaul.ReleaseCachedSprites();

                overhaul.ActivateSignalFlag(new Vector3(0.31f, -0.47f, 0f));

                Assert.IsTrue(overhaul.IsFlagActive);
                Assert.IsNotNull(overhaul.PennantRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.PennantRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.PennantRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborSignalFlagBreezeOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateOnTransform_RejectsNullAndInactiveMastAnchors()
        {
            var go = new GameObject("SignalFlagTest_RejectInvalidMast");
            var inactiveMast = new GameObject("InactiveMastAnchor");
            inactiveMast.SetActive(false);
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborSignalFlagBreezeOverhaul>();

                overhaul.ActivateOnTransform(null);
                Assert.IsFalse(overhaul.IsFlagActive);
                Assert.IsNull(overhaul.MastAnchor);

                overhaul.ActivateOnTransform(inactiveMast.transform);
                Assert.IsFalse(overhaul.IsFlagActive);
                Assert.IsNull(overhaul.MastAnchor);
            }
            finally
            {
                Object.DestroyImmediate(inactiveMast);
                Object.DestroyImmediate(go);
                RpgLiveHarborSignalFlagBreezeOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateOnTransform_FollowsMovingMastAndDeactivatesWhenDisabled()
        {
            var go = new GameObject("SignalFlagTest_FollowMastDisable");
            var mast = new GameObject("LiveMastAnchor");
            mast.transform.position = new Vector3(1.13f, 2.37f, 0f);
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborSignalFlagBreezeOverhaul>();
                overhaul.ActivateOnTransform(mast.transform);

                Assert.IsTrue(overhaul.IsFlagActive);
                Assert.AreSame(mast.transform, overhaul.MastAnchor);
                Vector3 initialFinialPos = overhaul.FinialRenderer.transform.position;
                AssertSnappedToPixelGrid(initialFinialPos);

                mast.transform.position = new Vector3(4.29f, 3.81f, 0f);
                overhaul.AdvanceBreeze(0.25f);

                Assert.IsTrue(overhaul.IsFlagActive);
                Assert.AreNotEqual(initialFinialPos, overhaul.FinialRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.FinialRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.PennantRenderer.transform.position);

                mast.SetActive(false);
                overhaul.AdvanceBreeze(0.10f);

                Assert.IsFalse(overhaul.IsFlagActive);
                Assert.IsNull(overhaul.MastAnchor);
                Assert.IsFalse(overhaul.PennantRenderer.enabled);
                Assert.IsFalse(overhaul.FinialRenderer.enabled);
                for (int i = 0; i < overhaul.BreezeMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetBreezeMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(mast);
                Object.DestroyImmediate(go);
                RpgLiveHarborSignalFlagBreezeOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateOnTransform_DeactivatesWhenMastAnchorDestroyedMidBreeze()
        {
            var go = new GameObject("SignalFlagTest_DestroyMast");
            var mast = new GameObject("EphemeralMastAnchor");
            mast.transform.position = new Vector3(-2.15f, 1.44f, 0f);
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborSignalFlagBreezeOverhaul>();
                overhaul.ActivateOnTransform(mast.transform);

                Assert.IsTrue(overhaul.IsFlagActive);

                Object.DestroyImmediate(mast);
                mast = null;

                overhaul.AdvanceBreeze(0.15f);

                Assert.IsFalse(overhaul.IsFlagActive);
                Assert.IsNull(overhaul.MastAnchor);
                Assert.IsFalse(overhaul.PennantRenderer.enabled);
                Assert.IsFalse(overhaul.FinialRenderer.enabled);
            }
            finally
            {
                if (mast != null)
                {
                    Object.DestroyImmediate(mast);
                }

                Object.DestroyImmediate(go);
                RpgLiveHarborSignalFlagBreezeOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateSignalFlag_FixedPositionClearsMastAnchorOwnership()
        {
            var go = new GameObject("SignalFlagTest_FixedOverride");
            var mast = new GameObject("PriorMastAnchor");
            mast.transform.position = new Vector3(0.5f, 1.5f, 0f);
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborSignalFlagBreezeOverhaul>();
                overhaul.ActivateOnTransform(mast.transform);
                Assert.AreSame(mast.transform, overhaul.MastAnchor);

                overhaul.ActivateSignalFlag(new Vector3(3.0f, 4.0f, 0f));
                Assert.IsTrue(overhaul.IsFlagActive);
                Assert.IsNull(overhaul.MastAnchor);

                mast.SetActive(false);
                overhaul.AdvanceBreeze(0.20f);

                Assert.IsTrue(overhaul.IsFlagActive);
                Assert.IsTrue(overhaul.PennantRenderer.enabled);
                Assert.IsTrue(overhaul.FinialRenderer.enabled);
                AssertSnappedToPixelGrid(overhaul.PennantRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(mast);
                Object.DestroyImmediate(go);
                RpgLiveHarborSignalFlagBreezeOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveHarborSignalFlagBreezeOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveHarborSignalFlagBreezeOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
