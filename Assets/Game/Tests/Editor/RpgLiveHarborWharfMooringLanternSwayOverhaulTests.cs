using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborWharfMooringLanternSwayOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeActivation()
        {
            var go = new GameObject("WharfLanternTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborWharfMooringLanternSwayOverhaul>();

                Assert.IsFalse(overhaul.IsLanternActive);
                Assert.AreEqual(0f, overhaul.SwayPhaseSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborWharfMooringLanternSwayOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateWharfLantern_EnablesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("WharfLanternTest_Activate");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborWharfMooringLanternSwayOverhaul>();
                overhaul.ActivateWharfLantern(new Vector3(-1.37f, 2.41f, 0f));

                Assert.IsTrue(overhaul.IsLanternActive);
                Assert.IsNotNull(overhaul.LanternRenderer);
                Assert.IsTrue(overhaul.LanternRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.LanternRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.LanternRenderer.transform.position);

                Assert.IsNotNull(overhaul.HaloRenderer);
                Assert.IsTrue(overhaul.HaloRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.HaloRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.HaloRenderer.transform.position);

                Assert.AreEqual(RpgLiveHarborWharfMooringLanternSwayOverhaul.MistMoteCount, overhaul.MistMoteRendererCount);
                for (int i = 0; i < overhaul.MistMoteRendererCount; i++)
                {
                    var mote = overhaul.GetMistMoteRenderer(i);
                    Assert.IsNotNull(mote);
                    Assert.IsTrue(mote.enabled);
                    Assert.AreEqual(FilterMode.Point, mote.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(mote.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborWharfMooringLanternSwayOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceSway_UpdatesPendulumAndMotesAndDeactivatesCleanly()
        {
            var go = new GameObject("WharfLanternTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborWharfMooringLanternSwayOverhaul>();
                overhaul.ActivateWharfLantern(new Vector3(0.5f, 1.0f, 0f));

                Vector3 initialLanternPos = overhaul.LanternRenderer.transform.position;
                Vector3 initialMotePos = overhaul.GetMistMoteRenderer(0).transform.position;

                overhaul.AdvanceSway(0.85f);

                Assert.IsTrue(overhaul.IsLanternActive);
                Assert.AreNotEqual(initialLanternPos, overhaul.LanternRenderer.transform.position);
                Assert.AreNotEqual(initialMotePos, overhaul.GetMistMoteRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.LanternRenderer.transform.position);
                AssertSnappedToPixelGrid(overhaul.GetMistMoteRenderer(0).transform.position);

                overhaul.DeactivateWharfLantern();

                Assert.IsFalse(overhaul.IsLanternActive);
                Assert.IsFalse(overhaul.LanternRenderer.enabled);
                Assert.IsFalse(overhaul.HaloRenderer.enabled);
                for (int i = 0; i < overhaul.MistMoteRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetMistMoteRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborWharfMooringLanternSwayOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpAndRebuildsOnReactivation()
        {
            var go = new GameObject("WharfLanternTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborWharfMooringLanternSwayOverhaul>();
                overhaul.ActivateWharfLantern(Vector3.zero);
                overhaul.DeactivateWharfLantern();

                RpgLiveHarborWharfMooringLanternSwayOverhaul.ReleaseCachedSprites();

                overhaul.ActivateWharfLantern(new Vector3(0.19f, -0.83f, 0f));

                Assert.IsTrue(overhaul.IsLanternActive);
                Assert.IsNotNull(overhaul.LanternRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.LanternRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.LanternRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborWharfMooringLanternSwayOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveHarborWharfMooringLanternSwayOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveHarborWharfMooringLanternSwayOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
