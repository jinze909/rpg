using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgPartyResonancePipGaugeDirectorTests
    {
        private GameObject _host;
        private RpgPartyResonancePipGaugeDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _host = new GameObject("PartyResonancePipGaugeTestHost");
            _director = _host.AddComponent<RpgPartyResonancePipGaugeDirector>();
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
        public void ShowGauge_BuildsNonBlockingRootOverlayWithPointFilteredPipTextures()
        {
            _director.ShowGauge(currentPips: 3, maxPips: 5, viewportWidth: 1280f);

            Assert.That(_director.IsGaugeVisible, Is.True);
            Assert.That(_director.GaugeCanvas, Is.Not.Null);
            Assert.That(_director.GaugeCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.GaugeCanvas.isRootCanvas, Is.True);
            Assert.That(_director.GaugeCanvas.sortingOrder, Is.EqualTo(156));
            Assert.That(_director.GaugeCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.TotalPipCount, Is.EqualTo(5));

            Graphic[] graphics = _director.GaugeCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(7));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.EmptyPipTexture, Is.Not.Null);
            Assert.That(_director.EmptyPipTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.LitPipTexture, Is.Not.Null);
            Assert.That(_director.LitPipTexture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void SetResonancePips_ClampsTriggersPulseAndDetectsFullCharge()
        {
            _director.ShowGauge(currentPips: 2, maxPips: 4, viewportWidth: 1280f);
            Assert.That(_director.CurrentPips, Is.EqualTo(2));
            Assert.That(_director.MaxPips, Is.EqualTo(4));
            Assert.That(_director.IsResonanceFull, Is.False);
            Assert.That(_director.ChangePulseRatio, Is.EqualTo(0f).Within(0.001f));

            _director.ShowGauge(currentPips: 9, maxPips: 4, viewportWidth: 1280f);
            Assert.That(_director.CurrentPips, Is.EqualTo(4));
            Assert.That(_director.IsResonanceFull, Is.True);
            Assert.That(_director.ChangePulseRatio, Is.EqualTo(1f).Within(0.01f));

            _director.StepGauge(0.24f, 1280f);
            Assert.That(_director.ChangePulseRatio, Is.GreaterThan(0.35f).And.LessThan(0.65f));

            _director.StepGauge(0.25f, 1280f);
            Assert.That(_director.ChangePulseRatio, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void CaptionLocalization_FollowsSingleInterfaceLanguageWithoutMixing()
        {
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.ShowGauge(currentPips: 1, maxPips: 5, viewportWidth: 1280f);
            Assert.That(_director.CaptionLabelText, Is.EqualTo("共鸣"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _director.StepGauge(0.05f, 1280f);
            Assert.That(_director.CaptionLabelText, Is.EqualTo("RESONANCE"));
        }

        [Test]
        public void PortraitClampNonFiniteInputsAndCleanup_RemainSafe()
        {
            Assert.That(RpgPartyResonancePipGaugeDirector.LayoutGaugeWidth(320f), Is.LessThanOrEqualTo(148f));
            Assert.That(RpgPartyResonancePipGaugeDirector.LayoutGaugeWidth(float.NaN), Is.LessThanOrEqualTo(148f));

            _director.ShowGauge(currentPips: -2, maxPips: 0, viewportWidth: float.NaN);
            _director.StepGauge(float.PositiveInfinity, float.NegativeInfinity);
            Assert.That(_director.CurrentPips, Is.EqualTo(0));
            Assert.That(_director.MaxPips, Is.EqualTo(1));

            _director.HideGauge();
            Assert.That(_director.IsGaugeVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.GaugeCanvas, Is.Null);
            Assert.That(_director.EmptyPipTexture, Is.Null);
            Assert.That(_director.LitPipTexture, Is.Null);
            Assert.That(_director.TotalPipCount, Is.EqualTo(0));
        }
    }
}
