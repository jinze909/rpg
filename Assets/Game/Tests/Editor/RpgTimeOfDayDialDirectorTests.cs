using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgTimeOfDayDialDirectorTests
    {
        private GameObject _host;
        private RpgTimeOfDayDialDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _host = new GameObject("TimeOfDayDialTestHost");
            _director = _host.AddComponent<RpgTimeOfDayDialDirector>();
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
        public void ShowDial_BuildsNonBlockingRootOverlayWithPointFilteredPhaseIcons()
        {
            float[] sampleMinutes = { 330f, 735f, 1100f, 1410f };
            foreach (float mins in sampleMinutes)
            {
                _director.ShowTime(mins, 1280f);
                Assert.That(_director.IsDialVisible, Is.True);
                Assert.That(_director.CurrentPhaseIcon, Is.Not.Null);
                Assert.That(_director.CurrentPhaseIcon.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(_director.CurrentPhaseIcon.width, Is.EqualTo(9));
                Assert.That(_director.CurrentPhaseIcon.height, Is.EqualTo(9));
            }

            Assert.That(_director.CachedIconCount, Is.EqualTo(4));
            Assert.That(_director.DialCanvas, Is.Not.Null);
            Assert.That(_director.DialCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.DialCanvas.isRootCanvas, Is.True);
            Assert.That(_director.DialCanvas.sortingOrder, Is.EqualTo(152));
            Assert.That(_director.DialCanvas.GetComponent<GraphicRaycaster>(), Is.Null);

            Graphic[] graphics = _director.DialCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThan(0));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }
        }

        [Test]
        public void PhaseResolutionAndClockFormatting_WrapAndLocalizeCleanly()
        {
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.ShowTime(330f, 1280f);
            Assert.That(_director.CurrentPhase, Is.EqualTo(TimeOfDayPhase.Dawn));
            Assert.That(_director.PhaseLabelText, Is.EqualTo("拂晓"));
            Assert.That(_director.ClockLabelText, Is.EqualTo("05:30"));

            _director.ShowTime(1425f, 1280f);
            Assert.That(_director.CurrentPhase, Is.EqualTo(TimeOfDayPhase.Night));
            Assert.That(_director.PhaseLabelText, Is.EqualTo("三更"));
            Assert.That(_director.ClockLabelText, Is.EqualTo("23:45"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _director.StepDial(0.05f, 1280f);
            Assert.That(_director.PhaseLabelText, Is.EqualTo("NIGHT"));

            Assert.That(RpgTimeOfDayDialDirector.FormatClock(1500f), Is.EqualTo("01:00"));
            Assert.That(RpgTimeOfDayDialDirector.FormatClock(-60f), Is.EqualTo("23:00"));
        }

        [Test]
        public void PhaseTransitionPulse_TriggersAndDecaysSmoothly()
        {
            _director.ShowTime(720f, 1280f);
            Assert.That(_director.TransitionPulseRatio, Is.EqualTo(0f).Within(0.001f));

            _director.ShowTime(1080f, 1280f);
            Assert.That(_director.CurrentPhase, Is.EqualTo(TimeOfDayPhase.Dusk));
            Assert.That(_director.TransitionPulseRatio, Is.EqualTo(1f).Within(0.01f));

            _director.StepDial(0.25f, 1280f);
            Assert.That(_director.TransitionPulseRatio, Is.GreaterThan(0.3f).And.LessThan(0.8f));

            _director.StepDial(0.25f, 1280f);
            _director.StepDial(0.15f, 1280f);
            Assert.That(_director.TransitionPulseRatio, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitClampNonFiniteInputsAndCleanup_RemainSafe()
        {
            Assert.That(RpgTimeOfDayDialDirector.LayoutDialWidth(320f), Is.LessThanOrEqualTo(122f));
            Assert.That(RpgTimeOfDayDialDirector.LayoutDialWidth(float.NaN), Is.LessThanOrEqualTo(122f));

            _director.ShowTime(float.NaN, float.PositiveInfinity);
            _director.StepDial(float.PositiveInfinity, float.NaN);
            Assert.That(_director.ClockLabelText, Is.EqualTo("08:00"));

            _director.HideDial();
            Assert.That(_director.IsDialVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.DialCanvas, Is.Null);
            Assert.That(_director.CurrentPhaseIcon, Is.Null);
            Assert.That(_director.CachedIconCount, Is.EqualTo(0));
        }
    }
}
