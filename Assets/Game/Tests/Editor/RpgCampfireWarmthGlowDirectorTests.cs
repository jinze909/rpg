using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCampfireWarmthGlowDirectorTests
    {
        private GameObject _host;
        private RpgCampfireWarmthGlowDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("CampfireWarmthGlowTestHost");
            _director = _host.AddComponent<RpgCampfireWarmthGlowDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null)
            {
                _director.CleanupVisuals();
            }

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public void ShowHearthGlow_BuildsNonBlockingRootOverlayWithPointFilteredTexturesAndEmbers()
        {
            _director.ShowHearthGlow(HearthGlowMood.CampfireRest);
            _director.StepGlow(0.25f, 1280f, 720f);
            _director.StepGlow(0.25f, 1280f, 720f);

            Assert.That(_director.IsGlowVisible, Is.True);
            Assert.That(_director.GlowCanvas, Is.Not.Null);
            Assert.That(_director.GlowCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.GlowCanvas.isRootCanvas, Is.True);
            Assert.That(_director.GlowCanvas.sortingOrder, Is.EqualTo(144));
            Assert.That(_director.GlowCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.EmberCount, Is.EqualTo(6));

            Graphic[] graphics = _director.GlowCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(7));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.RadialWashTexture, Is.Not.Null);
            Assert.That(_director.RadialWashTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.EmberTexture, Is.Not.Null);
            Assert.That(_director.EmberTexture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void StepGlow_FadesInMovesEmbersSwitchesMoodAndFadesOutCleanly()
        {
            _director.ShowHearthGlow(HearthGlowMood.CampfireRest, intensity: 1f);
            Color campfireWash = _director.CurrentWashColor;
            Vector2 startEmberPos = _director.GetEmberAnchoredPosition(0);

            _director.StepGlow(0.25f, 1280f, 720f);
            _director.StepGlow(0.25f, 1280f, 720f);
            Assert.That(_director.CurrentAlpha, Is.GreaterThan(0.8f));
            Assert.That(_director.GetEmberAnchoredPosition(0).y, Is.GreaterThan(startEmberPos.y));

            _director.ShowHearthGlow(HearthGlowMood.LanternShelter, intensity: 0.85f);
            Assert.That(_director.CurrentWashColor, Is.Not.EqualTo(campfireWash));

            _director.HideHearthGlow(immediate: false);
            _director.StepGlow(0.20f, 1280f, 720f);
            Assert.That(_director.IsGlowVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.LessThan(0.6f));

            _director.StepGlow(0.25f, 1280f, 720f);
            Assert.That(_director.IsGlowVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitViewportAndNonFiniteInputs_RemainSafe()
        {
            _director.ShowHearthGlow(HearthGlowMood.HarborBrazier, intensity: float.NaN);
            _director.StepGlow(float.PositiveInfinity, float.NaN, float.NegativeInfinity);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);
            Assert.That(float.IsNaN(_director.FlickerFactor), Is.False);

            _director.StepGlow(0.20f, 320f, 800f);
            Vector2 portraitEmber = _director.GetEmberAnchoredPosition(0);
            Assert.That(portraitEmber.x, Is.GreaterThanOrEqualTo(8f).And.LessThanOrEqualTo(312f));
        }

        [Test]
        public void CleanupVisuals_DisposesCanvasAndProceduralTexturesSafely()
        {
            _director.ShowHearthGlow(HearthGlowMood.CampfireRest);
            _director.CleanupVisuals();

            Assert.That(_director.GlowCanvas, Is.Null);
            Assert.That(_director.RadialWashTexture, Is.Null);
            Assert.That(_director.EmberTexture, Is.Null);
            Assert.That(_director.EmberCount, Is.EqualTo(0));
            Assert.That(_director.IsGlowVisible, Is.False);
        }
    }
}
