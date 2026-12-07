using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborLampPostSeaMothOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeActivation()
        {
            var go = new GameObject("LampSeaMothTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborLampPostSeaMothOverhaul>();

                Assert.IsFalse(overhaul.IsLampActive);
                Assert.AreEqual(0f, overhaul.FlutterTimeSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborLampPostSeaMothOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateLampMoths_EnablesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("LampSeaMothTest_Activate");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborLampPostSeaMothOverhaul>();
                overhaul.ActivateLampMoths(new Vector3(1.19f, 2.33f, 0f));

                Assert.IsTrue(overhaul.IsLampActive);
                Assert.IsNotNull(overhaul.HaloRenderer);
                Assert.IsTrue(overhaul.HaloRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.HaloRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.HaloRenderer.transform.position);

                Assert.AreEqual(RpgLiveHarborLampPostSeaMothOverhaul.SeaMothCount, overhaul.SeaMothRendererCount);
                for (int i = 0; i < overhaul.SeaMothRendererCount; i++)
                {
                    var moth = overhaul.GetSeaMothRenderer(i);
                    Assert.IsNotNull(moth);
                    Assert.IsTrue(moth.enabled);
                    Assert.AreEqual(FilterMode.Point, moth.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(moth.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborLampPostSeaMothOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceFlutter_UpdatesHaloAndMothsAndDeactivatesCleanly()
        {
            var go = new GameObject("LampSeaMothTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborLampPostSeaMothOverhaul>();
                overhaul.ActivateLampMoths(new Vector3(-0.5f, 1.5f, 0f));

                Vector3 initialHaloScale = overhaul.HaloRenderer.transform.localScale;
                Vector3 initialMothPos = overhaul.GetSeaMothRenderer(0).transform.position;

                overhaul.AdvanceFlutter(0.55f);

                Assert.IsTrue(overhaul.IsLampActive);
                Assert.AreNotEqual(initialHaloScale, overhaul.HaloRenderer.transform.localScale);
                Assert.AreNotEqual(initialMothPos, overhaul.GetSeaMothRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetSeaMothRenderer(0).transform.position);

                overhaul.DeactivateLampMoths();

                Assert.IsFalse(overhaul.IsLampActive);
                Assert.IsFalse(overhaul.HaloRenderer.enabled);
                for (int i = 0; i < overhaul.SeaMothRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSeaMothRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborLampPostSeaMothOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpAndRebuildsOnReactivation()
        {
            var go = new GameObject("LampSeaMothTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveHarborLampPostSeaMothOverhaul>();
                overhaul.ActivateLampMoths(Vector3.zero);
                overhaul.DeactivateLampMoths();

                RpgLiveHarborLampPostSeaMothOverhaul.ReleaseCachedSprites();

                overhaul.ActivateLampMoths(new Vector3(-0.43f, 0.27f, 0f));

                Assert.IsTrue(overhaul.IsLampActive);
                Assert.IsNotNull(overhaul.HaloRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.HaloRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.HaloRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveHarborLampPostSeaMothOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateOnTransform_TracksActiveLampHandlesDisableDestroyAndFixedOverride()
        {
            GameObject host = null;
            GameObject lamp = null;
            try
            {
                host = new GameObject("LampSeaMothLifecycleHost");
                lamp = new GameObject("LampSeaMothPostAnchor");
                lamp.transform.position = new Vector3(1.25f, 3.0f, 0f);

                var overhaul = host.AddComponent<RpgLiveHarborLampPostSeaMothOverhaul>();

                overhaul.ActivateOnTransform(null);
                Assert.IsFalse(overhaul.IsLampActive);

                lamp.SetActive(false);
                overhaul.ActivateOnTransform(lamp.transform);
                Assert.IsFalse(overhaul.IsLampActive);

                lamp.SetActive(true);
                overhaul.ActivateOnTransform(lamp.transform);
                Assert.IsTrue(overhaul.IsLampActive);

                lamp.transform.position = new Vector3(2.75f, 3.5f, 0f);
                overhaul.AdvanceFlutter(0.15f);
                Assert.IsTrue(overhaul.IsLampActive);
                Assert.AreEqual(2.75f, overhaul.HaloRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(3.5f, overhaul.HaloRenderer.transform.position.y, 1e-3f);

                lamp.SetActive(false);
                overhaul.AdvanceFlutter(0.15f);
                Assert.IsFalse(overhaul.IsLampActive);
                Assert.IsFalse(overhaul.HaloRenderer.enabled);
                for (int i = 0; i < overhaul.SeaMothRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSeaMothRenderer(i).enabled);
                }

                lamp.SetActive(true);
                overhaul.ActivateOnTransform(lamp.transform);
                overhaul.ActivateLampMoths(new Vector3(0.5f, 2.0f, 0f));
                lamp.SetActive(false);
                overhaul.AdvanceFlutter(0.15f);
                Assert.IsTrue(overhaul.IsLampActive);
                Assert.AreEqual(0.5f, overhaul.HaloRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(2.0f, overhaul.HaloRenderer.transform.position.y, 1e-3f);

                lamp.SetActive(true);
                overhaul.ActivateOnTransform(lamp.transform);
                Assert.IsTrue(overhaul.IsLampActive);
                Object.DestroyImmediate(lamp);
                lamp = null;
                overhaul.AdvanceFlutter(0.15f);
                Assert.IsFalse(overhaul.IsLampActive);
                Assert.IsFalse(overhaul.HaloRenderer.enabled);
                for (int i = 0; i < overhaul.SeaMothRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetSeaMothRenderer(i).enabled);
                }
            }
            finally
            {
                if (lamp != null)
                {
                    Object.DestroyImmediate(lamp);
                }

                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveHarborLampPostSeaMothOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveHarborLampPostSeaMothOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveHarborLampPostSeaMothOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
