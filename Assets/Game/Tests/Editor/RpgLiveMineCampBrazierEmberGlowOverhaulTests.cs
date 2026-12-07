using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveMineCampBrazierEmberGlowOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeActivation()
        {
            var go = new GameObject("BrazierEmberTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveMineCampBrazierEmberGlowOverhaul>();

                Assert.IsFalse(overhaul.IsBrazierActive);
                Assert.AreEqual(0f, overhaul.BurnTimeSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveMineCampBrazierEmberGlowOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateBrazierGlow_EnablesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("BrazierEmberTest_Activate");
            try
            {
                var overhaul = go.AddComponent<RpgLiveMineCampBrazierEmberGlowOverhaul>();
                overhaul.ActivateBrazierGlow(new Vector3(0.43f, -1.21f, 0f));

                Assert.IsTrue(overhaul.IsBrazierActive);
                Assert.IsNotNull(overhaul.CoalBedRenderer);
                Assert.IsTrue(overhaul.CoalBedRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.CoalBedRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CoalBedRenderer.transform.position);

                Assert.IsNotNull(overhaul.ShimmerHaloRenderer);
                Assert.IsTrue(overhaul.ShimmerHaloRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.ShimmerHaloRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.ShimmerHaloRenderer.transform.position);

                Assert.AreEqual(RpgLiveMineCampBrazierEmberGlowOverhaul.EmberSparkCount, overhaul.EmberSparkRendererCount);
                for (int i = 0; i < overhaul.EmberSparkRendererCount; i++)
                {
                    var ember = overhaul.GetEmberSparkRenderer(i);
                    Assert.IsNotNull(ember);
                    Assert.IsTrue(ember.enabled);
                    Assert.AreEqual(FilterMode.Point, ember.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(ember.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveMineCampBrazierEmberGlowOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceEmbers_UpdatesFlickerAndEmbersAndDeactivatesCleanly()
        {
            var go = new GameObject("BrazierEmberTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveMineCampBrazierEmberGlowOverhaul>();
                overhaul.ActivateBrazierGlow(new Vector3(-1.0f, 0.5f, 0f));

                Color initialCoalColor = overhaul.CoalBedRenderer.color;
                Vector3 initialEmberPos = overhaul.GetEmberSparkRenderer(0).transform.position;

                overhaul.AdvanceEmbers(0.35f);

                Assert.IsTrue(overhaul.IsBrazierActive);
                Assert.AreNotEqual(initialCoalColor, overhaul.CoalBedRenderer.color);
                Assert.AreNotEqual(initialEmberPos, overhaul.GetEmberSparkRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetEmberSparkRenderer(0).transform.position);

                overhaul.DeactivateBrazierGlow();

                Assert.IsFalse(overhaul.IsBrazierActive);
                Assert.IsFalse(overhaul.CoalBedRenderer.enabled);
                Assert.IsFalse(overhaul.ShimmerHaloRenderer.enabled);
                for (int i = 0; i < overhaul.EmberSparkRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetEmberSparkRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveMineCampBrazierEmberGlowOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpAndRebuildsOnReactivation()
        {
            var go = new GameObject("BrazierEmberTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveMineCampBrazierEmberGlowOverhaul>();
                overhaul.ActivateBrazierGlow(Vector3.zero);
                overhaul.DeactivateBrazierGlow();

                RpgLiveMineCampBrazierEmberGlowOverhaul.ReleaseCachedSprites();

                overhaul.ActivateBrazierGlow(new Vector3(-0.37f, 0.53f, 0f));

                Assert.IsTrue(overhaul.IsBrazierActive);
                Assert.IsNotNull(overhaul.CoalBedRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.CoalBedRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.CoalBedRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveMineCampBrazierEmberGlowOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveMineCampBrazierEmberGlowOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveMineCampBrazierEmberGlowOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
