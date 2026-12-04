using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgSaveSealToastTests
    {
        private GameObject _host;
        private RpgSaveSealToastDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _host = new GameObject("SaveSealToastTestHost");
            _director = _host.AddComponent<RpgSaveSealToastDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            SoundwellUiLocalization.SetLanguage(_previousLanguage);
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
        public void ResolveSealStyle_MatchesSelectedLanguageWithoutMixingCopy()
        {
            RpgSaveSealToastDirector.ResolveSealStyle(SaveSealKind.Saving, out string enSaving, out _);
            RpgSaveSealToastDirector.ResolveSealStyle(SaveSealKind.Saved, out string enSaved, out _);
            RpgSaveSealToastDirector.ResolveSealStyle(SaveSealKind.Checkpoint, out string enCheck, out _);
            Assert.That(enSaving, Is.EqualTo("SAVING..."));
            Assert.That(enSaved, Is.EqualTo("SAVED"));
            Assert.That(enCheck, Is.EqualTo("CHECKPOINT"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            RpgSaveSealToastDirector.ResolveSealStyle(SaveSealKind.Saving, out string zhSaving, out _);
            RpgSaveSealToastDirector.ResolveSealStyle(SaveSealKind.Saved, out string zhSaved, out _);
            RpgSaveSealToastDirector.ResolveSealStyle(SaveSealKind.Checkpoint, out string zhCheck, out _);
            Assert.That(zhSaving, Is.EqualTo("正在存档…"));
            Assert.That(zhSaved, Is.EqualTo("已存档"));
            Assert.That(zhCheck, Is.EqualTo("已记录节点"));
        }

        [Test]
        public void LayoutToastWidth_ClampsCleanlyForPortraitAndSanitizesNonFiniteInputs()
        {
            Assert.That(RpgSaveSealToastDirector.LayoutToastWidth(320f), Is.EqualTo(160f));
            Assert.That(RpgSaveSealToastDirector.LayoutToastWidth(240f), Is.EqualTo(124f));
            Assert.That(RpgSaveSealToastDirector.LayoutToastWidth(1920f), Is.EqualTo(168f));
            Assert.That(RpgSaveSealToastDirector.LayoutToastWidth(float.NaN), Is.EqualTo(160f));
            Assert.That(RpgSaveSealToastDirector.LayoutToastWidth(float.PositiveInfinity), Is.EqualTo(160f));
        }

        [Test]
        public void ShowToastAndStep_BuildsNonBlockingPointFilteredSealAndExpiresCleanly()
        {
            _director.ShowToast(SaveSealKind.Checkpoint, holdSeconds: 0.5f);

            Assert.That(_director.ToastCanvas, Is.Not.Null);
            Assert.That(_director.ToastCanvas.sortingOrder, Is.EqualTo(195));
            Assert.That(_director.ToastCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsToastVisible, Is.True);
            Assert.That(_director.CurrentKind, Is.EqualTo(SaveSealKind.Checkpoint));
            Assert.That(_director.CurrentLabel, Is.EqualTo("CHECKPOINT"));

            var graphics = _director.ToastCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(5));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Assert.That(_director.SealTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.SealTexture.GetPixel(4, 4).a, Is.EqualTo(1f));
            Assert.That(_director.SealTexture.GetPixel(0, 0).a, Is.EqualTo(0f));
            Assert.That(_director.TrimTexture.filterMode, Is.EqualTo(FilterMode.Point));

            // Mid-hold stays visible, then full duration expires and hides cleanly.
            _director.StepToast(0.35f);
            Assert.That(_director.IsToastVisible, Is.True);

            _director.StepToast(0.80f);
            Assert.That(_director.IsToastVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.ToastCanvas, Is.Null);
            Assert.That(_director.SealTexture, Is.Null);
            Assert.That(_director.TrimTexture, Is.Null);
        }
    }
}
