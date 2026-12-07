using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveFerryWeathercockGlintOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeActivation()
        {
            var go = new GameObject("WeathercockGlintTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveFerryWeathercockGlintOverhaul>();

                Assert.IsFalse(overhaul.IsSkyActive);
                Assert.AreEqual(0f, overhaul.SkyTimeSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveFerryWeathercockGlintOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateWeathercockGlint_EnablesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("WeathercockGlintTest_Activate");
            try
            {
                var overhaul = go.AddComponent<RpgLiveFerryWeathercockGlintOverhaul>();
                overhaul.ActivateWeathercockGlint(new Vector3(1.43f, 3.17f, 0f));

                Assert.IsTrue(overhaul.IsSkyActive);
                Assert.IsNotNull(overhaul.GlintRenderer);
                Assert.IsTrue(overhaul.GlintRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.GlintRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.GlintRenderer.transform.position);

                Assert.AreEqual(RpgLiveFerryWeathercockGlintOverhaul.CloudWispCount, overhaul.CloudWispRendererCount);
                for (int i = 0; i < overhaul.CloudWispRendererCount; i++)
                {
                    var wisp = overhaul.GetCloudWispRenderer(i);
                    Assert.IsNotNull(wisp);
                    Assert.IsTrue(wisp.enabled);
                    Assert.AreEqual(FilterMode.Point, wisp.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(wisp.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveFerryWeathercockGlintOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceSkyDrift_UpdatesGlintAndWispsAndDeactivatesCleanly()
        {
            var go = new GameObject("WeathercockGlintTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveFerryWeathercockGlintOverhaul>();
                overhaul.ActivateWeathercockGlint(new Vector3(-0.5f, 2.5f, 0f));

                Vector3 initialGlintScale = overhaul.GlintRenderer.transform.localScale;
                Vector3 initialWispPos = overhaul.GetCloudWispRenderer(0).transform.position;

                overhaul.AdvanceSkyDrift(0.55f);

                Assert.IsTrue(overhaul.IsSkyActive);
                Assert.AreNotEqual(initialGlintScale, overhaul.GlintRenderer.transform.localScale);
                Assert.AreNotEqual(initialWispPos, overhaul.GetCloudWispRenderer(0).transform.position);
                AssertSnappedToPixelGrid(overhaul.GetCloudWispRenderer(0).transform.position);

                overhaul.DeactivateWeathercockGlint();

                Assert.IsFalse(overhaul.IsSkyActive);
                Assert.IsFalse(overhaul.GlintRenderer.enabled);
                for (int i = 0; i < overhaul.CloudWispRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetCloudWispRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveFerryWeathercockGlintOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpAndRebuildsOnReactivation()
        {
            var go = new GameObject("WeathercockGlintTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveFerryWeathercockGlintOverhaul>();
                overhaul.ActivateWeathercockGlint(Vector3.zero);
                overhaul.DeactivateWeathercockGlint();

                RpgLiveFerryWeathercockGlintOverhaul.ReleaseCachedSprites();

                overhaul.ActivateWeathercockGlint(new Vector3(-0.29f, 1.81f, 0f));

                Assert.IsTrue(overhaul.IsSkyActive);
                Assert.IsNotNull(overhaul.GlintRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.GlintRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.GlintRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveFerryWeathercockGlintOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateOnTransform_TracksActiveSpireRejectsInactiveAndClearsOwnershipOnFixedOverride()
        {
            GameObject host = null;
            GameObject spire = null;
            try
            {
                host = new GameObject("WeathercockLifecycleHost");
                spire = new GameObject("WeathercockSpireAnchor");
                spire.transform.position = new Vector3(2.0f, 5.0f, 0f);

                var overhaul = host.AddComponent<RpgLiveFerryWeathercockGlintOverhaul>();

                overhaul.ActivateOnTransform(null);
                Assert.IsFalse(overhaul.IsSkyActive);

                spire.SetActive(false);
                overhaul.ActivateOnTransform(spire.transform);
                Assert.IsFalse(overhaul.IsSkyActive);

                spire.SetActive(true);
                overhaul.ActivateOnTransform(spire.transform);
                Assert.IsTrue(overhaul.IsSkyActive);

                spire.transform.position = new Vector3(3.5f, 5.25f, 0f);
                overhaul.AdvanceSkyDrift(0.20f);
                Assert.IsTrue(overhaul.IsSkyActive);
                Assert.AreEqual(3.5f, overhaul.GlintRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(5.25f, overhaul.GlintRenderer.transform.position.y, 1e-3f);

                spire.SetActive(false);
                overhaul.AdvanceSkyDrift(0.20f);
                Assert.IsFalse(overhaul.IsSkyActive);
                Assert.IsFalse(overhaul.GlintRenderer.enabled);
                for (int i = 0; i < overhaul.CloudWispRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetCloudWispRenderer(i).enabled);
                }

                spire.SetActive(true);
                overhaul.ActivateOnTransform(spire.transform);
                overhaul.ActivateWeathercockGlint(new Vector3(1.0f, 4.0f, 0f));
                spire.SetActive(false);
                overhaul.AdvanceSkyDrift(0.20f);
                Assert.IsTrue(overhaul.IsSkyActive);
                Assert.AreEqual(1.0f, overhaul.GlintRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(4.0f, overhaul.GlintRenderer.transform.position.y, 1e-3f);
            }
            finally
            {
                if (spire != null)
                {
                    Object.DestroyImmediate(spire);
                }

                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveFerryWeathercockGlintOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveFerryWeathercockGlintOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveFerryWeathercockGlintOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
