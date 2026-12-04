using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBossBreakMeterDirectorTests
    {
        private GameObject _host;
        private RpgBossBreakMeterDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _host = new GameObject("BossBreakMeterTestHost");
            _director = _host.AddComponent<RpgBossBreakMeterDirector>();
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

            SoundwellUiLocalization.SetLanguage(
                string.IsNullOrEmpty(_previousLanguage) ? SoundwellUiLocalization.Chinese : _previousLanguage);
        }

        [Test]
        public void SetShields_BuildsNonBlockingRootOverlayWithPointFilteredShieldTextures()
        {
            _director.SetShields(3, 4);
            _director.StepMeter(0.05f, 1280f);

            Assert.That(_director.IsMeterVisible, Is.True);
            Assert.That(_director.IsBroken, Is.False);
            Assert.That(_director.MeterCanvas, Is.Not.Null);
            Assert.That(_director.MeterCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.MeterCanvas.isRootCanvas, Is.True);
            Assert.That(_director.MeterCanvas.sortingOrder, Is.EqualTo(162));
            Assert.That(_director.MeterCanvas.GetComponent<GraphicRaycaster>(), Is.Null);

            Graphic[] graphics = _director.MeterCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThan(0));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.IntactShieldTexture, Is.Not.Null);
            Assert.That(_director.IntactShieldTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.CrackedShieldTexture, Is.Not.Null);
            Assert.That(_director.CrackedShieldTexture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void ShieldBreakAndLocalization_SwitchCleanlyWithoutMixingLanguages()
        {
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.SetShields(2, 3);
            Assert.That(_director.StatusLabelText, Is.EqualTo("架势"));

            _director.SetShields(0, 3);
            Assert.That(_director.IsBroken, Is.True);
            Assert.That(_director.BreakFlashRemaining, Is.GreaterThan(0f));
            Assert.That(_director.StatusLabelText, Is.EqualTo("破防"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _director.StepMeter(0.10f, 1280f);
            Assert.That(_director.StatusLabelText, Is.EqualTo("BROKEN"));

            _director.SetShields(3, 3);
            Assert.That(_director.IsBroken, Is.False);
            Assert.That(_director.StatusLabelText, Is.EqualTo("GUARD"));
        }

        [Test]
        public void PortraitClampHideAndCleanup_RemainSafeAndDestroyResources()
        {
            Assert.That(RpgBossBreakMeterDirector.LayoutMeterWidth(320f), Is.LessThanOrEqualTo(296f));
            Assert.That(RpgBossBreakMeterDirector.LayoutMeterWidth(float.NaN), Is.LessThanOrEqualTo(296f));

            _director.SetShields(4, 12);
            Assert.That(_director.MaxShields, Is.EqualTo(RpgBossBreakMeterDirector.MaxShieldPips));
            _director.StepMeter(float.PositiveInfinity, float.NaN);

            _director.HideMeter();
            Assert.That(_director.IsMeterVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.MeterCanvas, Is.Null);
            Assert.That(_director.IntactShieldTexture, Is.Null);
            Assert.That(_director.CrackedShieldTexture, Is.Null);
        }
    }
}
