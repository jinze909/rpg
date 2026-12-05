using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveFoliageAndBannerWindSwayOverhaulTests
    {
        [Test]
        public void IsWindSwayNameClassifiesFoliageAndBannersAndIgnoresStoneAndUi()
        {
            Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.IsWindSwayName("WhiteReed_Cluster_01", out bool reedIsBanner), Is.True);
            Assert.That(reedIsBanner, Is.False);

            Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.IsWindSwayName("Harbor_Banner_East", out bool flagIsBanner), Is.True);
            Assert.That(flagIsBanner, Is.True);

            Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.IsWindSwayName("StonePillar", out _), Is.False);
            Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.IsWindSwayName("TitleScreenCanvas", out _), Is.False);
        }

        [Test]
        public void AttachWindSwayIsIdempotentAndRestoresExactBaselineOnReset()
        {
            var bannerGo = new GameObject("DockPennant");
            try
            {
                Vector3 initialPos = new Vector3(3.5f, -1.25f, 0f);
                Quaternion initialRot = Quaternion.Euler(0f, 0f, 5f);
                bannerGo.transform.localPosition = initialPos;
                bannerGo.transform.localRotation = initialRot;

                Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.AttachWindSway(bannerGo.transform, true), Is.True);
                Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.AttachWindSway(bannerGo.transform, true), Is.False);

                var sway = bannerGo.GetComponent<RpgLiveWindSwayTarget>();
                Assert.That(sway, Is.Not.Null);
                Assert.That(sway.IsBannerStyle, Is.True);

                sway.StepWind(0.75f);
                float angleDelta = Quaternion.Angle(initialRot, bannerGo.transform.localRotation);
                Assert.That(angleDelta, Is.LessThanOrEqualTo(sway.MaxAngleDegrees + 0.01f));

                sway.ResetToBaseline();
                Assert.That(Quaternion.Angle(initialRot, bannerGo.transform.localRotation), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(initialPos, bannerGo.transform.localPosition), Is.LessThan(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(bannerGo);
            }
        }

        [Test]
        public void PhysicsOrPartyAnchoredSpritesAreExcludedFromWindSway()
        {
            var heroGo = new GameObject("HeroReedCloak", typeof(SpriteRenderer), typeof(Rigidbody2D));
            try
            {
                var sr = heroGo.GetComponent<SpriteRenderer>();
                Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.IsWindSwayCandidate(sr, out _), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(heroGo);
            }
        }

        [Test]
        public void StaticFoliageCollisionNeverFollowsVisualSway()
        {
            var foliage = new GameObject("HarborReeds", typeof(SpriteRenderer), typeof(BoxCollider2D));
            var banner = new GameObject("HarborBanner", typeof(SpriteRenderer));
            try
            {
                var barrier = new GameObject("Static collision child", typeof(BoxCollider2D));
                barrier.transform.SetParent(banner.transform, false);
                var artwork = new GameObject("HarborBannerFabric", typeof(SpriteRenderer));
                artwork.transform.SetParent(banner.transform, false);
                Assert.That(foliage.GetComponent<Rigidbody2D>(), Is.Null);

                Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.IsWindSwayCandidate(
                    foliage.GetComponent<SpriteRenderer>(), out _), Is.False);
                Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.AttachWindSway(
                    foliage.transform, false), Is.False);
                Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.IsWindSwayCandidate(
                    banner.GetComponent<SpriteRenderer>(), out _), Is.False);
                Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.AttachWindSway(
                    banner.transform, true), Is.False);

                // The actual fabric has no physics children and can sway
                // without transforming the physically solid sibling.
                Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.IsWindSwayCandidate(
                    artwork.GetComponent<SpriteRenderer>(), out bool isBanner), Is.True);
                Assert.That(isBanner, Is.True);
                Assert.That(RpgLiveFoliageAndBannerWindSwayOverhaul.AttachWindSway(
                    artwork.transform, isBanner), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(foliage);
                Object.DestroyImmediate(banner);
            }
        }

        [Test]
        public void EvaluateQuantizedSwayAngleStaysWithinBoundsAndSnapsToQuarterSteps()
        {
            const float maxDeg = 2.0f;
            for (float r = 0f; r <= 6.28f; r += 0.4f)
            {
                float angle = RpgLiveWindSwayTarget.EvaluateQuantizedSwayAngle(r, maxDeg);
                Assert.That(Mathf.Abs(angle), Is.LessThanOrEqualTo(maxDeg + 0.001f));
                float stepUnits = angle / (maxDeg * 0.25f);
                Assert.That(Mathf.Abs(stepUnits - Mathf.Round(stepUnits)), Is.LessThan(0.001f));
            }
        }
    }
}
