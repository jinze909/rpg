using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBattleActionBannerDirectorTests
    {
        private GameObject _host;
        private RpgBattleActionBannerDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _host = new GameObject("BattleActionBannerTestHost");
            _director = _host.AddComponent<RpgBattleActionBannerDirector>();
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
        public void ShowAction_BuildsNonBlockingOverlayAndPointFilteredPixelEmblems()
        {
            _director.ShowAction(BattleActionBannerKind.Resonance);
            _director.StepBanner(0.2f, 1280f);

            Assert.That(_director.IsBannerVisible, Is.True);
            Assert.That(_director.BannerCanvas, Is.Not.Null);
            Assert.That(_director.BannerCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.BannerCanvas.isRootCanvas, Is.True);
            Assert.That(_director.BannerCanvas.sortingOrder, Is.EqualTo(175));
            Assert.That(_director.BannerCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.CachedTextureCount, Is.EqualTo(5));

            Graphic[] graphics = _director.BannerCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThan(0));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Texture2D bellTex = _director.GetIconTexture(BattleActionBannerKind.Resonance);
            Assert.That(bellTex, Is.Not.Null);
            Assert.That(bellTex.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void DefaultLabels_MatchSingleInterfaceLanguageAndSwitchLive()
        {
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.ShowAction(BattleActionBannerKind.EnemyTelegraph);
            _director.StepBanner(0.2f, 1280f);
            Assert.That(_director.CurrentLabelText, Is.EqualTo("敌势逼近"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _director.StepBanner(0.05f, 1280f);
            Assert.That(_director.CurrentLabelText, Is.EqualTo("Incoming Assault"));
        }

        [Test]
        public void StepBanner_FadesOutAndDismissesAtDurationEnd()
        {
            _director.ShowAction(BattleActionBannerKind.Strike, durationSeconds: 1.0f);
            _director.StepBanner(0.2f, 1280f);
            Assert.That(_director.IsBannerVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1f).Within(0.01f));

            _director.StepBanner(0.7f, 1280f);
            Assert.That(_director.IsBannerVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.LessThan(0.5f));

            _director.StepBanner(0.2f, 1280f);
            Assert.That(_director.IsBannerVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitWidthAndNonFiniteInputs_ClampSafelyAndCleanupDestroysResources()
        {
            Assert.That(RpgBattleActionBannerDirector.LayoutBannerWidth(320f), Is.LessThanOrEqualTo(296f));
            Assert.That(RpgBattleActionBannerDirector.LayoutBannerWidth(float.NaN), Is.LessThanOrEqualTo(296f));

            _director.ShowAction(BattleActionBannerKind.Guard, durationSeconds: float.NaN);
            _director.StepBanner(float.PositiveInfinity, float.NaN);
            Assert.That(_director.IsBannerVisible, Is.True);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.BannerCanvas, Is.Null);
            Assert.That(_director.CachedTextureCount, Is.EqualTo(0));
        }
    }
}
