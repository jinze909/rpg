using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgDialogueSpeakerPlateDirectorTests
    {
        private GameObject _host;
        private RpgDialogueSpeakerPlateDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _host = new GameObject("DialogueSpeakerPlateTestHost");
            _director = _host.AddComponent<RpgDialogueSpeakerPlateDirector>();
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
        public void ShowSpeaker_BuildsNonBlockingRootOverlayWithPointFilteredCrests()
        {
            _director.ShowSpeaker(SpeakerCrestKind.HarborWatch);
            _director.StepPlate(0.20f, 1280f);

            Assert.That(_director.IsPlateVisible, Is.True);
            Assert.That(_director.PlateCanvas, Is.Not.Null);
            Assert.That(_director.PlateCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.PlateCanvas.isRootCanvas, Is.True);
            Assert.That(_director.PlateCanvas.sortingOrder, Is.EqualTo(158));
            Assert.That(_director.PlateCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.CachedTextureCount, Is.EqualTo(5));

            Graphic[] graphics = _director.PlateCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThan(0));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Texture2D crestTex = _director.GetCrestTexture(SpeakerCrestKind.HarborWatch);
            Assert.That(crestTex, Is.Not.Null);
            Assert.That(crestTex.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void DefaultLabels_MatchSingleInterfaceLanguageAndSwitchLive()
        {
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.ShowSpeaker(SpeakerCrestKind.HarborWatch);
            _director.StepPlate(0.20f, 1280f);
            Assert.That(_director.SpeakerLabelText, Is.EqualTo("韩峤"));
            Assert.That(_director.RoleLabelText, Is.EqualTo("渡口守望"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _director.StepPlate(0.05f, 1280f);
            Assert.That(_director.SpeakerLabelText, Is.EqualTo("Han Qiao"));
            Assert.That(_director.RoleLabelText, Is.EqualTo("Harbor Watch"));
        }

        [Test]
        public void HideSpeaker_FadesOutAndDeactivatesCanvasCleanly()
        {
            _director.ShowSpeaker(SpeakerCrestKind.Ferryfolk);
            _director.StepPlate(0.20f, 1280f);
            Assert.That(_director.IsPlateVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1f).Within(0.01f));

            _director.HideSpeaker();
            _director.StepPlate(0.20f, 1280f);
            Assert.That(_director.IsPlateVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitClampNonFiniteInputsAndCleanup_RemainSafe()
        {
            Assert.That(RpgDialogueSpeakerPlateDirector.LayoutPlateWidth(320f), Is.LessThanOrEqualTo(284f));
            Assert.That(RpgDialogueSpeakerPlateDirector.LayoutPlateWidth(float.NaN), Is.LessThanOrEqualTo(284f));

            _director.ShowSpeaker(SpeakerCrestKind.MineCamp);
            _director.StepPlate(float.PositiveInfinity, float.NaN);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.PlateCanvas, Is.Null);
            Assert.That(_director.CachedTextureCount, Is.EqualTo(0));
        }
    }
}
