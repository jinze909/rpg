using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgAmbientLightShaftsDirectorTests
    {
        private GameObject _host;
        private RpgAmbientLightShaftsDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("AmbientLightShaftsTestHost");
            _director = _host.AddComponent<RpgAmbientLightShaftsDirector>();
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
        public void ShowLightShafts_BuildsNonBlockingRootOverlayWithPointFilteredBeamsAndMotes()
        {
            _director.ShowLightShafts(LightShaftPreset.LinchaoDawnSunbeams);
            _director.StepShafts(0.25f, 1280f, 720f);
            _director.StepShafts(0.25f, 1280f, 720f);

            Assert.That(_director.IsShaftsVisible, Is.True);
            Assert.That(_director.ShaftsCanvas, Is.Not.Null);
            Assert.That(_director.ShaftsCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.ShaftsCanvas.isRootCanvas, Is.True);
            Assert.That(_director.ShaftsCanvas.sortingOrder, Is.EqualTo(140));
            Assert.That(_director.ShaftsCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.ActiveBeamCount, Is.EqualTo(3));
            Assert.That(_director.ActiveMoteCount, Is.EqualTo(8));

            Graphic[] graphics = _director.ShaftsCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(11));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.BeamTexture, Is.Not.Null);
            Assert.That(_director.BeamTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.MoteTexture, Is.Not.Null);
            Assert.That(_director.MoteTexture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void StepShafts_DriftsMotesSwitchesPresetsAndFadesOutCleanly()
        {
            _director.ShowLightShafts(LightShaftPreset.LinchaoDawnSunbeams, intensity: 1f);
            Color dawnBeam = _director.CurrentBeamColor;
            Vector2 startMote = _director.GetMoteAnchoredPosition(0);

            _director.StepShafts(0.25f, 1280f, 720f);
            _director.StepShafts(0.25f, 1280f, 720f);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1f).Within(0.01f));
            Assert.That(_director.GetMoteAnchoredPosition(0), Is.Not.EqualTo(startMote));

            _director.ShowLightShafts(LightShaftPreset.SoundwellSkylightShafts, intensity: 0.9f);
            Assert.That(_director.CurrentBeamColor, Is.Not.EqualTo(dawnBeam));

            _director.HideLightShafts(immediate: false);
            _director.StepShafts(0.22f, 1280f, 720f);
            Assert.That(_director.IsShaftsVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.LessThan(0.6f));

            _director.StepShafts(0.25f, 1280f, 720f);
            Assert.That(_director.IsShaftsVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitViewportAndNonFiniteInputs_RemainSafe()
        {
            _director.ShowLightShafts(LightShaftPreset.HarborLanternBeams, intensity: float.NaN);
            _director.StepShafts(float.PositiveInfinity, float.NaN, float.NegativeInfinity);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);

            _director.StepShafts(0.20f, 320f, 800f);
            Vector2 mote = _director.GetMoteAnchoredPosition(0);
            Assert.That(mote.x, Is.GreaterThanOrEqualTo(8f).And.LessThanOrEqualTo(312f));
            Assert.That(mote.y, Is.GreaterThanOrEqualTo(8f).And.LessThanOrEqualTo(792f));
        }

        [Test]
        public void CleanupVisuals_DisposesCanvasAndProceduralTexturesSafely()
        {
            _director.ShowLightShafts(LightShaftPreset.ArchiveDustBeams);
            _director.CleanupVisuals();

            Assert.That(_director.ShaftsCanvas, Is.Null);
            Assert.That(_director.BeamTexture, Is.Null);
            Assert.That(_director.MoteTexture, Is.Null);
            Assert.That(_director.ActiveBeamCount, Is.EqualTo(0));
            Assert.That(_director.ActiveMoteCount, Is.EqualTo(0));
            Assert.That(_director.IsShaftsVisible, Is.False);
        }
    }
}
