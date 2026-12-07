using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCampfireEmbersAndHearthGlowOverhaulTests
    {
        [Test]
        public void IsHearthLightSourceNameRecognizesFireTokensAndIgnoresUiAndStoneNames()
        {
            Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.IsHearthLightSourceName("OldGuard_Campfire"), Is.True);
            Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.IsHearthLightSourceName("Harbor_Brazier_02"), Is.True);
            Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.IsHearthLightSourceName("InnHearth"), Is.True);
            Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.IsHearthLightSourceName("TitleScreenCanvas"), Is.False);
            Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.IsHearthLightSourceName("StoneWall"), Is.False);
        }

        [Test]
        public void ScaledGeneratedEmberCannotBecomeAnotherHearthSource()
        {
            var hearth = new GameObject("ScaledCampfire");
            try
            {
                hearth.transform.localScale = new Vector3(4f, 4f, 1f);
                var bounds = new Bounds(Vector3.zero, new Vector3(2f, 2f, 1f));
                Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.AttachEmberPool(
                    hearth.transform, bounds, emberCount: 3), Is.True);

                Transform pool = hearth.transform.Find(RpgLiveCampfireEmbersAndHearthGlowOverhaul.EmberContainerName);
                var ember = pool.Find("CampfireEmber_0").GetComponent<SpriteRenderer>();
                Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.IsHearthLightSourceName(ember.name), Is.True);
                Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.IsHearthLightSourceRenderer(ember), Is.False);
                Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.AttachEmberPool(
                    ember.transform, ember.bounds), Is.False);
                Assert.That(pool.childCount, Is.EqualTo(4));
            }
            finally
            {
                Object.DestroyImmediate(hearth);
                RpgLiveCampfireEmbersAndHearthGlowOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void AttachEmberPoolCreatesPointFilteredEmbersAndHaloAndIsIdempotent()
        {
            var hearthGo = new GameObject("DockBrazier");
            try
            {
                var bounds = new Bounds(new Vector3(2f, 1f, 0f), new Vector3(1.2f, 1.2f, 0f));
                Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.AttachEmberPool(hearthGo.transform, bounds, 0, 5, 6), Is.True);
                Assert.That(RpgLiveCampfireEmbersAndHearthGlowOverhaul.AttachEmberPool(hearthGo.transform, bounds, 0, 5, 6), Is.False);

                Transform poolTf = hearthGo.transform.Find(RpgLiveCampfireEmbersAndHearthGlowOverhaul.EmberContainerName);
                Assert.That(poolTf, Is.Not.Null);

                var animator = poolTf.GetComponent<RpgLiveCampfireEmberZoneAnimator>();
                Assert.That(animator, Is.Not.Null);
                Assert.That(animator.EmberCount, Is.EqualTo(6));
                Assert.That(animator.HasHearthGlow, Is.True);

                SpriteRenderer[] renderers = poolTf.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(renderers.Length, Is.EqualTo(7));
                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.That(renderers[i].sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                }

                Transform firstEmber = poolTf.Find("CampfireEmber_0");
                float startY = firstEmber.position.y;
                animator.StepEmbers(0.45f);
                Assert.That(firstEmber.position.y, Is.GreaterThan(startY));

                var glow = poolTf.Find("HearthWarmGlow").GetComponent<SpriteRenderer>();
                Assert.That(glow.color.a, Is.GreaterThanOrEqualTo(0.36f).And.LessThanOrEqualTo(0.70f));

                // A zero-time step isolates anchoring from animation phase.
                Vector3 previousEmber = firstEmber.position;
                Vector3 previousGlow = glow.transform.position;
                var translation = new Vector3(3f, -2f, 0f);
                hearthGo.transform.position += translation;
                animator.StepEmbers(0f);
                Assert.That(Vector3.Distance(firstEmber.position, previousEmber + translation), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(glow.transform.position, previousGlow + translation), Is.LessThan(0.001f));

                // Scaling the hearth moves the base anchor, but the already
                // sampled world-space rise/sway must not be scaled with it.
                Vector3 localCenter = hearthGo.transform.InverseTransformPoint(glow.transform.position);
                Vector3 initialBase = bounds.center + new Vector3(
                    -Mathf.Clamp(bounds.extents.x * 0.55f, 0.14f, 0.42f),
                    Mathf.Max(0.06f, bounds.extents.y * 0.25f), 0f);
                Vector3 animationOffset = previousEmber - initialBase;
                hearthGo.transform.localScale = new Vector3(2f, 3f, 1f);
                animator.StepEmbers(0f);
                Assert.That(Vector3.Distance(glow.transform.position, hearthGo.transform.TransformPoint(localCenter)), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(firstEmber.position,
                    hearthGo.transform.TransformPoint(initialBase) + animationOffset), Is.LessThan(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(hearthGo);
                RpgLiveCampfireEmbersAndHearthGlowOverhaul.ReleaseCachedSprites();
            }
        }

        [Test]
        public void EvaluateEmberColorAndAlphaFadeOutCleanlyAcrossNormalizedLife()
        {
            Color early = RpgLiveCampfireEmberZoneAnimator.EvaluateEmberColor(0.25f);
            Color late = RpgLiveCampfireEmberZoneAnimator.EvaluateEmberColor(0.95f);

            Assert.That(early.a, Is.EqualTo(1.0f));
            Assert.That(early.g, Is.GreaterThan(late.g));
            Assert.That(late.a, Is.LessThanOrEqualTo(0.25f));
        }
    }
}
