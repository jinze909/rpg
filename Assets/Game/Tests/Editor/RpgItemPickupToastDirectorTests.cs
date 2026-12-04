using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgItemPickupToastDirectorTests
    {
        private GameObject _host;
        private RpgItemPickupToastDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _host = new GameObject("ItemPickupToastTestHost");
            _director = _host.AddComponent<RpgItemPickupToastDirector>();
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
        public void ShowPickup_BuildsNonBlockingRootOverlayWithPointFilteredPixelIcons()
        {
            _director.ShowPickup(ItemPickupToastKind.Relic);
            _director.StepToast(0.25f, 1280f);

            Assert.That(_director.IsToastVisible, Is.True);
            Assert.That(_director.ToastCanvas, Is.Not.Null);
            Assert.That(_director.ToastCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.ToastCanvas.isRootCanvas, Is.True);
            Assert.That(_director.ToastCanvas.sortingOrder, Is.EqualTo(165));
            Assert.That(_director.ToastCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.CachedTextureCount, Is.EqualTo(4));

            Graphic[] graphics = _director.ToastCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThan(0));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Texture2D relicTex = _director.GetIconTexture(ItemPickupToastKind.Relic);
            Assert.That(relicTex, Is.Not.Null);
            Assert.That(relicTex.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void Labels_FollowSingleInterfaceLanguageWithoutMixing()
        {
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.ShowPickup(ItemPickupToastKind.Clue);
            _director.StepToast(0.2f, 1280f);
            Assert.That(_director.CategoryLabelText, Is.EqualTo("获得线索"));
            Assert.That(_director.ItemNameLabelText, Is.EqualTo("断桥笔录"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _director.StepToast(0.05f, 1280f);
            Assert.That(_director.CategoryLabelText, Is.EqualTo("Clue Found"));
            Assert.That(_director.ItemNameLabelText, Is.EqualTo("Bridge Note"));
        }

        [Test]
        public void StepToast_FadesOutAndDismissesCleanlyAtDurationEnd()
        {
            _director.ShowPickup(ItemPickupToastKind.Supply, durationSeconds: 1.0f);
            _director.StepToast(0.25f, 1280f);
            Assert.That(_director.IsToastVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1f).Within(0.01f));

            _director.StepToast(0.25f, 1280f);
            _director.StepToast(0.20f, 1280f);
            _director.StepToast(0.20f, 1280f);
            Assert.That(_director.IsToastVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.LessThan(0.5f));

            _director.StepToast(0.20f, 1280f);
            Assert.That(_director.IsToastVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitClampNonFiniteInputsAndCleanup_RemainSafe()
        {
            Assert.That(RpgItemPickupToastDirector.LayoutToastWidth(320f), Is.LessThanOrEqualTo(288f));
            Assert.That(RpgItemPickupToastDirector.LayoutToastWidth(float.NaN), Is.LessThanOrEqualTo(288f));

            _director.ShowPickup(ItemPickupToastKind.Document, durationSeconds: float.NaN);
            _director.StepToast(float.PositiveInfinity, float.NaN);
            Assert.That(_director.IsToastVisible, Is.True);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.ToastCanvas, Is.Null);
            Assert.That(_director.CachedTextureCount, Is.EqualTo(0));
        }
    }
}
