using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMemoryEchoFlashbackFrameDirectorTests
    {
        private GameObject _host;
        private RpgMemoryEchoFlashbackFrameDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("MemoryEchoFlashbackFrameTestHost");
            _director = _host.AddComponent<RpgMemoryEchoFlashbackFrameDirector>();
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
        public void EnterMemoryEcho_BuildsNonBlockingRootOverlayWithPointFilteredCornerBrackets()
        {
            _director.EnterMemoryEcho(MemoryEchoTone.SepiaArchive);
            _director.StepFrame(0.25f, 1280f, 720f);
            _director.StepFrame(0.25f, 1280f, 720f);

            Assert.That(_director.IsFrameVisible, Is.True);
            Assert.That(_director.FrameCanvas, Is.Not.Null);
            Assert.That(_director.FrameCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.FrameCanvas.isRootCanvas, Is.True);
            Assert.That(_director.FrameCanvas.sortingOrder, Is.EqualTo(142));
            Assert.That(_director.FrameCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.CornerBracketCount, Is.EqualTo(4));

            Graphic[] graphics = _director.FrameCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(7));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.BracketTexture, Is.Not.Null);
            Assert.That(_director.BracketTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.BracketTexture.width, Is.EqualTo(7));
            Assert.That(_director.BracketTexture.height, Is.EqualTo(7));
        }

        [Test]
        public void StepFrame_OpensLetterboxSwitchesToneAndExitsCleanly()
        {
            _director.EnterMemoryEcho(MemoryEchoTone.SepiaArchive);
            Color sepiaWash = _director.CurrentWashColor;

            _director.StepFrame(0.25f, 1280f, 720f);
            _director.StepFrame(0.25f, 1280f, 720f);
            Assert.That(_director.OpenRatio, Is.EqualTo(1f).Within(0.01f));
            Assert.That(_director.CurrentBarHeight, Is.GreaterThanOrEqualTo(14f));

            _director.EnterMemoryEcho(MemoryEchoTone.HarborMist);
            Assert.That(_director.CurrentWashColor, Is.Not.EqualTo(sepiaWash));

            _director.ExitMemoryEcho(immediate: false);
            _director.StepFrame(0.20f, 1280f, 720f);
            Assert.That(_director.IsFrameVisible, Is.True);
            Assert.That(_director.OpenRatio, Is.LessThan(0.6f));

            _director.StepFrame(0.25f, 1280f, 720f);
            Assert.That(_director.IsFrameVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void PortraitClampAndNonFiniteInputs_RemainSafe()
        {
            float portraitBar = RpgMemoryEchoFlashbackFrameDirector.ComputeTargetBarHeight(800f);
            Assert.That(portraitBar, Is.GreaterThanOrEqualTo(14f).And.LessThanOrEqualTo(44f));

            _director.EnterMemoryEcho(MemoryEchoTone.LanternEmber);
            _director.StepFrame(float.PositiveInfinity, float.NaN, float.NegativeInfinity);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);
            Assert.That(float.IsNaN(_director.CurrentBarHeight), Is.False);
        }

        [Test]
        public void CleanupVisuals_DisposesCanvasAndBracketTextureSafely()
        {
            _director.EnterMemoryEcho(MemoryEchoTone.SepiaArchive);
            _director.CleanupVisuals();

            Assert.That(_director.FrameCanvas, Is.Null);
            Assert.That(_director.BracketTexture, Is.Null);
            Assert.That(_director.CornerBracketCount, Is.EqualTo(0));
            Assert.That(_director.IsFrameVisible, Is.False);
        }
    }
}
