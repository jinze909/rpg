using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveHarborLanternFloatAndGlowOverhaulTests
    {
        [Test]
        public void IsLanternWaterZoneNameRecognizesWaterwaysAndIgnoresWallsAndUi()
        {
            Assert.That(RpgLiveHarborLanternFloatAndGlowOverhaul.IsLanternWaterZoneName("Linchao_HarborWater"), Is.True);
            Assert.That(RpgLiveHarborLanternFloatAndGlowOverhaul.IsLanternWaterZoneName("ST02_RiverChannel"), Is.True);
            Assert.That(RpgLiveHarborLanternFloatAndGlowOverhaul.IsLanternWaterZoneName("EastCanal"), Is.True);
            Assert.That(RpgLiveHarborLanternFloatAndGlowOverhaul.IsLanternWaterZoneName("TitleScreenCanvas"), Is.False);
            Assert.That(RpgLiveHarborLanternFloatAndGlowOverhaul.IsLanternWaterZoneName("HarborGate"), Is.False);
        }

        [Test]
        public void AttachLanternPoolCreatesPointFilteredLanternsAndReflectionsAndRespectsVisibilityToggle()
        {
            var waterGo = new GameObject("HarborWaterZone");
            try
            {
                var bounds = new Bounds(new Vector3(3f, -1f, 0f), new Vector3(8f, 4f, 0f));
                Assert.That(RpgLiveHarborLanternFloatAndGlowOverhaul.AttachLanternPool(waterGo.transform, bounds, 0, 5, 3), Is.True);
                Assert.That(RpgLiveHarborLanternFloatAndGlowOverhaul.AttachLanternPool(waterGo.transform, bounds, 0, 5, 3), Is.False);

                Transform poolTf = waterGo.transform.Find(RpgLiveHarborLanternFloatAndGlowOverhaul.LanternContainerName);
                Assert.That(poolTf, Is.Not.Null);

                var anim = poolTf.GetComponent<RpgLiveHarborLanternZoneAnimator>();
                Assert.That(anim, Is.Not.Null);
                Assert.That(anim.LanternCount, Is.EqualTo(3));
                Assert.That(anim.AreLanternsVisible, Is.True);

                SpriteRenderer[] renderers = poolTf.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(renderers.Length, Is.EqualTo(6));
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.That(renderers[i].sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                }

                // Recursion guard on generated child
                Assert.That(RpgLiveHarborLanternFloatAndGlowOverhaul.IsLanternWaterRenderer(renderers[0]), Is.False);

                anim.StepLanterns(0.65f);
                anim.SetLanternsVisible(false);
                Assert.That(anim.AreLanternsVisible, Is.False);
                anim.SetLanternsVisible(true);
                Assert.That(anim.AreLanternsVisible, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(waterGo);
                RpgLiveHarborLanternFloatAndGlowOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void LeavingExplorationHidesAlreadyAttachedLanternsAndReflections()
        {
            var water = new GameObject("HarborWaterVisibilityRegression");
            try
            {
                var bounds = new Bounds(Vector3.zero, new Vector3(8f, 4f, 0f));
                Assert.That(RpgLiveHarborLanternFloatAndGlowOverhaul.AttachLanternPool(
                    water.transform, bounds), Is.True);
                var animator = water.GetComponentInChildren<RpgLiveHarborLanternZoneAnimator>();
                Assert.That(animator.AreLanternsVisible, Is.True);

                var refresh = typeof(RpgLiveHarborLanternFloatAndGlowOverhaul).GetMethod(
                    "RefreshLanternVisibility", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);
                refresh.Invoke(null, new object[] { default(Scene), false });
                foreach (var renderer in animator.GetComponentsInChildren<SpriteRenderer>())
                    Assert.That(renderer.enabled, Is.False);

                refresh.Invoke(null, new object[] { default(Scene), true });
                Assert.That(animator.AreLanternsVisible, Is.False,
                    "Exploration in a different scene must not enable this scene's lanterns.");

                refresh.Invoke(null, new object[] { water.scene, true });
                foreach (var renderer in animator.GetComponentsInChildren<SpriteRenderer>())
                    Assert.That(renderer.enabled, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(water);
                RpgLiveHarborLanternFloatAndGlowOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void EvaluateQuantizedFlickerAlphaStaysInWarmVisibleRange()
        {
            for (float r = 0f; r <= 6.28f; r += 0.5f)
            {
                float alpha = RpgLiveHarborLanternZoneAnimator.EvaluateQuantizedFlickerAlpha(r);
                Assert.That(alpha, Is.GreaterThanOrEqualTo(0.40f).And.LessThanOrEqualTo(0.85f));
            }
        }
    }
}
