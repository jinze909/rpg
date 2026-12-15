using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgChapterTitleCardDirectorTests
    {
        private GameObject _host;
        private RpgChapterTitleCardDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            _host = new GameObject("ChapterTitleCardTestHost");
            _director = _host.AddComponent<RpgChapterTitleCardDirector>();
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

            RpgUiLocalization.SetLanguage(
                string.IsNullOrEmpty(_previousLanguage) ? RpgUiLocalization.Chinese : _previousLanguage);
        }

        [Test]
        public void ShowChapterCard_BuildsNonBlockingRootOverlayWithPointFilteredSeal()
        {
            _director.ShowChapterCard(ChapterTitleCardKind.BellridgeEchoWell);
            _director.StepCard(0.20f, 1280f);
            _director.StepCard(0.15f, 1280f);

            Assert.That(_director.IsCardVisible, Is.True);
            Assert.That(_director.CardCanvas, Is.Not.Null);
            Assert.That(_director.CardCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.CardCanvas.isRootCanvas, Is.True);
            Assert.That(_director.CardCanvas.sortingOrder, Is.EqualTo(172));
            Assert.That(_director.CardCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.RuleUnfurlRatio, Is.EqualTo(1f).Within(0.01f));

            Graphic[] graphics = _director.CardCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThan(0));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.SealTexture, Is.Not.Null);
            Assert.That(_director.SealTexture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void ChapterCopy_FollowsSingleInterfaceLanguageWithoutMixing()
        {
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            _director.ShowChapterCard(ChapterTitleCardKind.BellridgeEchoWell);
            _director.StepCard(0.15f, 1280f);
            Assert.That(_director.ActLabelText, Is.EqualTo("第一章"));
            Assert.That(_director.TitleLabelText, Is.EqualTo("钟岭声井"));

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            _director.StepCard(0.05f, 1280f);
            Assert.That(_director.ActLabelText, Is.EqualTo("CHAPTER I"));
            Assert.That(_director.TitleLabelText, Is.EqualTo("Bellridge Echo Well"));
        }

        [Test]
        public void StepCard_FadesOutAndDismissesAtDurationEnd()
        {
            _director.ShowChapterCard(ChapterTitleCardKind.PrologueReturnTide, durationSeconds: 1.0f);
            _director.StepCard(0.20f, 1280f);
            _director.StepCard(0.20f, 1280f);
            Assert.That(_director.IsCardVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1f).Within(0.01f));

            _director.StepCard(0.25f, 1280f);
            _director.StepCard(0.25f, 1280f);
            Assert.That(_director.IsCardVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.LessThan(0.5f));

            _director.StepCard(0.20f, 1280f);
            Assert.That(_director.IsCardVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitClampNonFiniteInputsAndCleanup_RemainSafe()
        {
            Assert.That(RpgChapterTitleCardDirector.LayoutCardWidth(320f), Is.LessThanOrEqualTo(296f));
            Assert.That(RpgChapterTitleCardDirector.LayoutCardWidth(float.NaN), Is.LessThanOrEqualTo(296f));

            _director.ShowChapterCard(ChapterTitleCardKind.SouthernMineCamp, durationSeconds: float.NaN);
            _director.StepCard(float.PositiveInfinity, float.NaN);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.CardCanvas, Is.Null);
            Assert.That(_director.SealTexture, Is.Null);
        }
    }
}
