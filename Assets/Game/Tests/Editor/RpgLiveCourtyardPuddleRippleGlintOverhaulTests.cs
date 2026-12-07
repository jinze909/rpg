using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCourtyardPuddleRippleGlintOverhaulTests
    {
        [Test]
        public void DormantByDefault_BeforeActivation()
        {
            var go = new GameObject("CourtyardPuddleTest_Dormant");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCourtyardPuddleRippleGlintOverhaul>();

                Assert.IsFalse(overhaul.IsPuddleActive);
                Assert.AreEqual(0f, overhaul.RippleTimeSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCourtyardPuddleRippleGlintOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivatePuddleRipples_EnablesPointFilteredSnappedVisuals()
        {
            var go = new GameObject("CourtyardPuddleTest_Activate");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCourtyardPuddleRippleGlintOverhaul>();
                overhaul.ActivatePuddleRipples(new Vector3(-1.41f, 0.87f, 0f));

                Assert.IsTrue(overhaul.IsPuddleActive);
                Assert.IsNotNull(overhaul.ReflectionRenderer);
                Assert.IsTrue(overhaul.ReflectionRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.ReflectionRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.ReflectionRenderer.transform.position);

                Assert.AreEqual(RpgLiveCourtyardPuddleRippleGlintOverhaul.RippleRingCount, overhaul.RippleRingRendererCount);
                for (int i = 0; i < overhaul.RippleRingRendererCount; i++)
                {
                    var ripple = overhaul.GetRippleRingRenderer(i);
                    Assert.IsNotNull(ripple);
                    Assert.IsTrue(ripple.enabled);
                    Assert.AreEqual(FilterMode.Point, ripple.sprite.texture.filterMode);
                    AssertSnappedToPixelGrid(ripple.transform.position);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCourtyardPuddleRippleGlintOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AdvanceRipples_UpdatesRingsAndReflectionAndDeactivatesCleanly()
        {
            var go = new GameObject("CourtyardPuddleTest_Advance");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCourtyardPuddleRippleGlintOverhaul>();
                overhaul.ActivatePuddleRipples(new Vector3(0.5f, -0.5f, 0f));

                Color initialReflectionColor = overhaul.ReflectionRenderer.color;
                Vector3 initialRippleScale = overhaul.GetRippleRingRenderer(0).transform.localScale;

                overhaul.AdvanceRipples(0.40f);

                Assert.IsTrue(overhaul.IsPuddleActive);
                Assert.AreNotEqual(initialReflectionColor, overhaul.ReflectionRenderer.color);
                Assert.AreNotEqual(initialRippleScale, overhaul.GetRippleRingRenderer(0).transform.localScale);
                AssertSnappedToPixelGrid(overhaul.GetRippleRingRenderer(0).transform.position);

                overhaul.DeactivatePuddleRipples();

                Assert.IsFalse(overhaul.IsPuddleActive);
                Assert.IsFalse(overhaul.ReflectionRenderer.enabled);
                for (int i = 0; i < overhaul.RippleRingRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetRippleRingRenderer(i).enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCourtyardPuddleRippleGlintOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ReleaseCachedSprites_CleansUpAndRebuildsOnReactivation()
        {
            var go = new GameObject("CourtyardPuddleTest_Release");
            try
            {
                var overhaul = go.AddComponent<RpgLiveCourtyardPuddleRippleGlintOverhaul>();
                overhaul.ActivatePuddleRipples(Vector3.zero);
                overhaul.DeactivatePuddleRipples();

                RpgLiveCourtyardPuddleRippleGlintOverhaul.ReleaseCachedSprites();

                overhaul.ActivatePuddleRipples(new Vector3(0.33f, -0.71f, 0f));

                Assert.IsTrue(overhaul.IsPuddleActive);
                Assert.IsNotNull(overhaul.ReflectionRenderer.sprite);
                Assert.AreEqual(FilterMode.Point, overhaul.ReflectionRenderer.sprite.texture.filterMode);
                AssertSnappedToPixelGrid(overhaul.ReflectionRenderer.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(go);
                RpgLiveCourtyardPuddleRippleGlintOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void ActivateOnTransform_TracksActivePuddleHandlesDisableDestroyAndFixedOverride()
        {
            GameObject host = null;
            GameObject puddle = null;
            try
            {
                host = new GameObject("CourtyardPuddleLifecycleHost");
                puddle = new GameObject("CourtyardPuddleAnchor");
                puddle.transform.position = new Vector3(1.5f, -0.5f, 0f);

                var overhaul = host.AddComponent<RpgLiveCourtyardPuddleRippleGlintOverhaul>();

                overhaul.ActivateOnTransform(null);
                Assert.IsFalse(overhaul.IsPuddleActive);

                puddle.SetActive(false);
                overhaul.ActivateOnTransform(puddle.transform);
                Assert.IsFalse(overhaul.IsPuddleActive);

                puddle.SetActive(true);
                overhaul.ActivateOnTransform(puddle.transform);
                Assert.IsTrue(overhaul.IsPuddleActive);

                puddle.transform.position = new Vector3(2.75f, -1.0f, 0f);
                overhaul.AdvanceRipples(0.15f);
                Assert.IsTrue(overhaul.IsPuddleActive);
                Assert.AreEqual(2.75f, overhaul.ReflectionRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(-1.0f, overhaul.ReflectionRenderer.transform.position.y, 1e-3f);

                puddle.SetActive(false);
                overhaul.AdvanceRipples(0.15f);
                Assert.IsFalse(overhaul.IsPuddleActive);
                Assert.IsFalse(overhaul.ReflectionRenderer.enabled);
                for (int i = 0; i < overhaul.RippleRingRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetRippleRingRenderer(i).enabled);
                }

                puddle.SetActive(true);
                overhaul.ActivateOnTransform(puddle.transform);
                overhaul.ActivatePuddleRipples(new Vector3(0.5f, 1.0f, 0f));
                puddle.SetActive(false);
                overhaul.AdvanceRipples(0.15f);
                Assert.IsTrue(overhaul.IsPuddleActive);
                Assert.AreEqual(0.5f, overhaul.ReflectionRenderer.transform.position.x, 1e-3f);
                Assert.AreEqual(1.0f, overhaul.ReflectionRenderer.transform.position.y, 1e-3f);

                puddle.SetActive(true);
                overhaul.ActivateOnTransform(puddle.transform);
                Assert.IsTrue(overhaul.IsPuddleActive);
                Object.DestroyImmediate(puddle);
                puddle = null;
                overhaul.AdvanceRipples(0.15f);
                Assert.IsFalse(overhaul.IsPuddleActive);
                Assert.IsFalse(overhaul.ReflectionRenderer.enabled);
                for (int i = 0; i < overhaul.RippleRingRendererCount; i++)
                {
                    Assert.IsFalse(overhaul.GetRippleRingRenderer(i).enabled);
                }
            }
            finally
            {
                if (puddle != null)
                {
                    Object.DestroyImmediate(puddle);
                }

                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveCourtyardPuddleRippleGlintOverhaul.ReleaseCachedSprites();
            }
        }

        private static void AssertSnappedToPixelGrid(Vector3 pos)
        {
            float scaledX = pos.x * RpgLiveCourtyardPuddleRippleGlintOverhaul.PixelsPerUnit;
            float scaledY = pos.y * RpgLiveCourtyardPuddleRippleGlintOverhaul.PixelsPerUnit;
            Assert.AreEqual(Mathf.Round(scaledX), scaledX, 0.0001f);
            Assert.AreEqual(Mathf.Round(scaledY), scaledY, 0.0001f);
        }
    }
}
