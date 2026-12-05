using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveWorldStreetlampLight2DOverhaulTests
    {
        [Test]
        public void TryClassifyLightProp_MatchesStreetlampsCampfiresAndBeacons_AndSkipsRegularProps()
        {
            var lampGo = new GameObject("HarborStreetLantern_01", typeof(SpriteRenderer));
            var campGo = new GameObject("DockCampfireBrazier", typeof(SpriteRenderer));
            var beaconGo = new GameObject("SoundwellSignalBeacon", typeof(SpriteRenderer));
            var crateGo = new GameObject("WoodenSupplyCrate", typeof(SpriteRenderer));
            try
            {
                Assert.That(RpgLiveWorldStreetlampLight2DOverhaul.TryClassifyLightProp(lampGo.GetComponent<SpriteRenderer>(), out var lampKind), Is.True);
                Assert.That(lampKind, Is.EqualTo(RpgLiveLightSourceKind.StreetLantern));

                Assert.That(RpgLiveWorldStreetlampLight2DOverhaul.TryClassifyLightProp(campGo.GetComponent<SpriteRenderer>(), out var campKind), Is.True);
                Assert.That(campKind, Is.EqualTo(RpgLiveLightSourceKind.CampfireBrazier));

                Assert.That(RpgLiveWorldStreetlampLight2DOverhaul.TryClassifyLightProp(beaconGo.GetComponent<SpriteRenderer>(), out var beaconKind), Is.True);
                Assert.That(beaconKind, Is.EqualTo(RpgLiveLightSourceKind.HarborBeacon));

                Assert.That(RpgLiveWorldStreetlampLight2DOverhaul.TryClassifyLightProp(crateGo.GetComponent<SpriteRenderer>(), out _), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(lampGo);
                Object.DestroyImmediate(campGo);
                Object.DestroyImmediate(beaconGo);
                Object.DestroyImmediate(crateGo);
            }
        }

        [Test]
        public void AttachLightFixture_AddsUrpPointLight2DAndPointFilteredHalo_AndIsIdempotent()
        {
            var lampGo = new GameObject("LinchaoStreetLamp", typeof(SpriteRenderer));
            try
            {
                var sr = lampGo.GetComponent<SpriteRenderer>();
                sr.sortingOrder = 5;

                bool attached = RpgLiveWorldStreetlampLight2DOverhaul.AttachLightFixture(sr, RpgLiveLightSourceKind.StreetLantern);
                Assert.That(attached, Is.True);

                Transform rig = lampGo.transform.Find(RpgLiveWorldStreetlampLight2DOverhaul.LightRigName);
                Assert.That(rig, Is.Not.Null);

                var light2D = rig.GetComponent<Light2D>();
                Assert.That(light2D, Is.Not.Null);
                Assert.That(light2D.lightType, Is.EqualTo(Light2D.LightType.Point));
                Assert.That(light2D.pointLightOuterRadius, Is.GreaterThan(2.5f));
                Assert.That(light2D.intensity, Is.GreaterThan(0.5f));

                Transform haloTf = rig.Find(RpgLiveWorldStreetlampLight2DOverhaul.GlowHaloName);
                Assert.That(haloTf, Is.Not.Null);
                var haloSr = haloTf.GetComponent<SpriteRenderer>();
                Assert.That(haloSr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(haloSr.sortingOrder, Is.EqualTo(6));

                // Second call must be idempotent.
                Assert.That(RpgLiveWorldStreetlampLight2DOverhaul.AttachLightFixture(sr, RpgLiveLightSourceKind.StreetLantern), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(lampGo);
            }
        }

        [Test]
        public void FlickerComponent_ModulatesLightIntensityDeterministically()
        {
            var lampGo = new GameObject("FlickerTestLantern", typeof(SpriteRenderer));
            try
            {
                var sr = lampGo.GetComponent<SpriteRenderer>();
                RpgLiveWorldStreetlampLight2DOverhaul.AttachLightFixture(sr, RpgLiveLightSourceKind.CampfireBrazier);

                Transform rig = lampGo.transform.Find(RpgLiveWorldStreetlampLight2DOverhaul.LightRigName);
                var light2D = rig.GetComponent<Light2D>();
                var flicker = rig.GetComponent<RpgLiveLanternLightFlicker>();

                flicker.EvaluateAt(0f);
                float i0 = light2D.intensity;
                flicker.EvaluateAt(0.32f);
                float i1 = light2D.intensity;

                Assert.That(Mathf.Abs(i1 - i0), Is.GreaterThan(0.01f));
                Assert.That(i1, Is.GreaterThan(0.75f));
            }
            finally
            {
                Object.DestroyImmediate(lampGo);
            }
        }

        [Test]
        public void AttachHeroTravelLight_AddsWarmPointLight2DToHeroRoot()
        {
            var heroGo = new GameObject("HeroRoot");
            try
            {
                Assert.That(RpgLiveWorldStreetlampLight2DOverhaul.AttachHeroTravelLight(heroGo.transform), Is.True);
                Transform aura = heroGo.transform.Find(RpgLiveWorldStreetlampLight2DOverhaul.HeroAuraName);
                Assert.That(aura, Is.Not.Null);

                var light2D = aura.GetComponent<Light2D>();
                Assert.That(light2D, Is.Not.Null);
                Assert.That(light2D.lightType, Is.EqualTo(Light2D.LightType.Point));
                Assert.That(light2D.pointLightOuterRadius, Is.GreaterThan(2.0f));

                Assert.That(RpgLiveWorldStreetlampLight2DOverhaul.AttachHeroTravelLight(heroGo.transform), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(heroGo);
            }
        }
    }
}
