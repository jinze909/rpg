using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBattleResolutionBannerDirectorTests
    {
        private GameObject _host;
        private RpgBattleResolutionBannerDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _host = new GameObject("BattleResolutionBannerTestHost");
            _director = _host.AddComponent<RpgBattleResolutionBannerDirector>();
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
        public void ShowResolution_BuildsNonBlockingRootOverlayWithPointFilteredCrestAndDistinctPalettes()
        {
            _director.ShowResolution(BattleResolutionKind.Victory);
            _director.StepBanner(0.15f, 1280f);
            _director.StepBanner(0.15f, 1280f);

            Assert.That(_director.IsBannerVisible, Is.True);
            Assert.That(_director.BannerCanvas, Is.Not.Null);
            Assert.That(_director.BannerCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.BannerCanvas.isRootCanvas, Is.True);
            Assert.That(_director.BannerCanvas.sortingOrder, Is.EqualTo(166));
            Assert.That(_director.BannerCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.UnfurlRatio, Is.EqualTo(1f).Within(0.01f));

            Graphic[] graphics = _director.BannerCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThan(0));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.CrestTexture, Is.Not.Null);
            Assert.That(_director.CrestTexture.filterMode, Is.EqualTo(FilterMode.Point));

            Color victoryAccent = _director.CurrentAccentColor;
            _director.ShowResolution(BattleResolutionKind.ObjectiveResolved);
            Color objectiveAccent = _director.CurrentAccentColor;
            _director.ShowResolution(BattleResolutionKind.Retreat);
            Color retreatAccent = _director.CurrentAccentColor;

            Assert.That(objectiveAccent, Is.Not.EqualTo(victoryAccent));
            Assert.That(retreatAccent, Is.Not.EqualTo(objectiveAccent));
        }

        [Test]
        public void ResolutionCopy_FollowsSingleInterfaceLanguageWithoutMixing()
        {
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.ShowResolution(BattleResolutionKind.ObjectiveResolved);
            _director.StepBanner(0.10f, 1280f);
            Assert.That(_director.TitleLabelText, Is.EqualTo("局势平息"));
            Assert.That(_director.SubtitleLabelText, Is.EqualTo("以理止戈"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _director.StepBanner(0.05f, 1280f);
            Assert.That(_director.TitleLabelText, Is.EqualTo("TRUCE SECURED"));
            Assert.That(_director.SubtitleLabelText, Is.EqualTo("Resolved Without Bloodshed"));
        }

        [Test]
        public void StepBanner_SweepsShimmerFadesOutAndDismissesAtDurationEnd()
        {
            _director.ShowResolution(BattleResolutionKind.Victory, durationSeconds: 1.0f);
            _director.StepBanner(0.20f, 1280f);
            _director.StepBanner(0.20f, 1280f);
            Assert.That(_director.IsBannerVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1f).Within(0.01f));
            Assert.That(_director.ShimmerProgress, Is.GreaterThan(0.5f));

            _director.StepBanner(0.25f, 1280f);
            _director.StepBanner(0.25f, 1280f);
            Assert.That(_director.IsBannerVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.LessThan(0.5f));
            Assert.That(_director.ShimmerProgress, Is.EqualTo(1f).Within(0.001f));

            _director.StepBanner(0.20f, 1280f);
            Assert.That(_director.IsBannerVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitClampNonFiniteInputsAndCleanup_RemainSafe()
        {
            Assert.That(RpgBattleResolutionBannerDirector.LayoutBannerWidth(320f), Is.LessThanOrEqualTo(296f));
            Assert.That(RpgBattleResolutionBannerDirector.LayoutBannerWidth(float.NaN), Is.LessThanOrEqualTo(296f));

            _director.ShowResolution(BattleResolutionKind.Retreat, durationSeconds: float.NaN);
            _director.StepBanner(float.PositiveInfinity, float.NaN);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.BannerCanvas, Is.Null);
            Assert.That(_director.CrestTexture, Is.Null);
        }
    }
}
