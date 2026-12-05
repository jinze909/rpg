using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWaterRippleAndShoreFoamDirectorTests
    {
        private GameObject _host;
        private RpgWaterRippleAndShoreFoamDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("WaterRippleShoreFoamTestHost");
            _director = _host.AddComponent<RpgWaterRippleAndShoreFoamDirector>();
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
        public void ShowWaterSurface_BuildsNonBlockingRootOverlayWithPointFilteredTextures()
        {
            _director.ShowWaterSurface(WaterSurfaceMood.HarborMoonlight);
            _director.StepWater(0.25f, 1280f, 720f);
            _director.StepWater(0.25f, 1280f, 720f);

            Assert.That(_director.IsWaterVisible, Is.True);
            Assert.That(_director.WaterCanvas, Is.Not.Null);
            Assert.That(_director.WaterCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.WaterCanvas.isRootCanvas, Is.True);
            Assert.That(_director.WaterCanvas.sortingOrder, Is.EqualTo(138));
            Assert.That(_director.WaterCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.GlintCount, Is.EqualTo(6));
            Assert.That(_director.RippleCount, Is.EqualTo(3));

            Graphic[] graphics = _director.WaterCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(9));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.GlintTexture, Is.Not.Null);
            Assert.That(_director.GlintTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.RippleTexture, Is.Not.Null);
            Assert.That(_director.RippleTexture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void StepWater_AnimatesGlintsAndRipplesSwitchesMoodAndFadesOutCleanly()
        {
            _director.ShowWaterSurface(WaterSurfaceMood.HarborMoonlight, intensity: 1f);
            Color harborGlint = _director.CurrentGlintColor;
            Vector2 startGlint = _director.GetGlintAnchoredPosition(0);
            float startScale = _director.GetRippleScale(0);

            _director.StepWater(0.25f, 1280f, 720f);
            _director.StepWater(0.25f, 1280f, 720f);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1f).Within(0.01f));
            Assert.That(_director.GetGlintAnchoredPosition(0), Is.Not.EqualTo(startGlint));
            Assert.That(_director.GetRippleScale(0), Is.GreaterThan(startScale));

            _director.ShowWaterSurface(WaterSurfaceMood.DawnTide, intensity: 0.9f);
            Assert.That(_director.CurrentGlintColor, Is.Not.EqualTo(harborGlint));

            _director.HideWaterSurface(immediate: false);
            _director.StepWater(0.20f, 1280f, 720f);
            Assert.That(_director.IsWaterVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.LessThan(0.6f));

            _director.StepWater(0.25f, 1280f, 720f);
            Assert.That(_director.IsWaterVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitViewportAndNonFiniteInputs_RemainSafe()
        {
            _director.ShowWaterSurface(WaterSurfaceMood.SoundwellPool, intensity: float.NaN);
            _director.StepWater(float.PositiveInfinity, float.NaN, float.NegativeInfinity);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);

            _director.StepWater(0.20f, 320f, 800f);
            Vector2 glint = _director.GetGlintAnchoredPosition(0);
            Assert.That(glint.x, Is.GreaterThanOrEqualTo(16f).And.LessThanOrEqualTo(304f));
            Assert.That(glint.y, Is.GreaterThanOrEqualTo(8f).And.LessThanOrEqualTo(792f));
        }

        [Test]
        public void CleanupVisuals_DisposesCanvasAndProceduralTexturesSafely()
        {
            _director.ShowWaterSurface(WaterSurfaceMood.HarborMoonlight);
            _director.CleanupVisuals();

            Assert.That(_director.WaterCanvas, Is.Null);
            Assert.That(_director.GlintTexture, Is.Null);
            Assert.That(_director.RippleTexture, Is.Null);
            Assert.That(_director.GlintCount, Is.EqualTo(0));
            Assert.That(_director.RippleCount, Is.EqualTo(0));
            Assert.That(_director.IsWaterVisible, Is.False);
        }
    }
}
