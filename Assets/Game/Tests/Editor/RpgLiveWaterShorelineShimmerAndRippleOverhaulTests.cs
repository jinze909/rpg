using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveWaterShorelineShimmerAndRippleOverhaulTests
    {
        [Test]
        public void IsWaterSurfaceNameRecognizesWaterTokensAndIgnoresUiAndBuildingNames()
        {
            Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.IsWaterSurfaceName("Linchao_HarborWater"), Is.True);
            Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.IsWaterSurfaceName("Soundwell_TidePool"), Is.True);
            Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.IsWaterSurfaceName("HarborGate"), Is.False);
            Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.IsWaterSurfaceName("TitleScreenCanvas"), Is.False);
            Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.IsWaterSurfaceName("StoneWall"), Is.False);
        }

        [Test]
        public void ScaledGeneratedGlintCannotBecomeAnotherWaterSurface()
        {
            var water = new GameObject("ScaledWaterSurface");
            try
            {
                water.transform.localScale = new Vector3(12f, 12f, 1f);
                var bounds = new Bounds(Vector3.zero, new Vector3(16f, 12f, 1f));
                Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.AttachShimmerPool(
                    water.transform, bounds, glintCount: 2), Is.True);
                Transform pool = water.transform.Find(RpgLiveWaterShorelineShimmerAndRippleOverhaul.ShimmerContainerName);
                var glint = pool.Find("WaterGlint_1").GetComponent<SpriteRenderer>();
                Assert.That(glint.bounds.size.x, Is.GreaterThanOrEqualTo(1.5f));
                Assert.That(glint.bounds.size.y, Is.GreaterThanOrEqualTo(1f));
                Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.IsWaterSurfaceName(glint.name), Is.True);

                Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.IsWaterSurfaceRenderer(glint), Is.False);
                Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.AttachShimmerPool(
                    glint.transform, glint.bounds), Is.False);
                Assert.That(pool.childCount, Is.EqualTo(2));
            }
            finally
            {
                Object.DestroyImmediate(water);
                RpgLiveWaterShorelineShimmerAndRippleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AttachShimmerPoolCreatesPointFilteredGlintsAndIsIdempotent()
        {
            var waterGo = new GameObject("HarborWaterSurface");
            try
            {
                var bounds = new Bounds(new Vector3(4f, -2f, 0f), new Vector3(8f, 4f, 0f));
                Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.AttachShimmerPool(waterGo.transform, bounds, 0, 3, 6), Is.True);
                Assert.That(RpgLiveWaterShorelineShimmerAndRippleOverhaul.AttachShimmerPool(waterGo.transform, bounds, 0, 3, 6), Is.False);

                Transform poolTf = waterGo.transform.Find(RpgLiveWaterShorelineShimmerAndRippleOverhaul.ShimmerContainerName);
                Assert.That(poolTf, Is.Not.Null);

                var animator = poolTf.GetComponent<RpgLiveWaterShimmerZoneAnimator>();
                Assert.That(animator, Is.Not.Null);
                Assert.That(animator.ParticleCount, Is.EqualTo(6));

                SpriteRenderer[] renderers = poolTf.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(renderers.Length, Is.EqualTo(6));
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.That(renderers[i].sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                    Assert.That(renderers[i].sortingOrder, Is.EqualTo(3));
                }

                Vector3 before = renderers[0].transform.position;
                animator.StepWaterEffects(0.65f);
                Assert.That(renderers[0].color.a, Is.GreaterThan(0.10f).And.LessThanOrEqualTo(1f));
                Assert.That(Mathf.Abs(renderers[0].transform.position.x - before.x), Is.LessThanOrEqualTo(0.25f));
            }
            finally
            {
                Object.DestroyImmediate(waterGo);
                RpgLiveWaterShorelineShimmerAndRippleOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void EvaluateQuantizedSparkleAlphaStaysInCrispVisibleRange()
        {
            for (float r = 0f; r <= 6.28f; r += 0.5f)
            {
                float alpha = RpgLiveWaterShimmerZoneAnimator.EvaluateQuantizedSparkleAlpha(r);
                Assert.That(alpha, Is.GreaterThanOrEqualTo(0.15f).And.LessThanOrEqualTo(1.0f));
            }
        }
    }
}
