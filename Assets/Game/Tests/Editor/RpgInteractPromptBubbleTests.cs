using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgInteractPromptBubbleTests
    {
        private GameObject _host;
        private GameObject _mockCanvas;
        private RpgInteractPromptBubbleDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _host = new GameObject("InteractPromptBubbleTestHost");
            _director = _host.AddComponent<RpgInteractPromptBubbleDirector>();
            _mockCanvas = new GameObject("MockPromptCanvas", typeof(RectTransform), typeof(Canvas));
            _mockCanvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [TearDown]
        public void TearDown()
        {
            SoundwellUiLocalization.SetLanguage(_previousLanguage);
            if (_director != null)
            {
                _director.CleanupVisuals();
            }

            if (_mockCanvas != null)
            {
                UnityEngine.Object.DestroyImmediate(_mockCanvas);
            }

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public void ResolvePromptStyle_MatchesSelectedLanguageWithoutMixingCopy()
        {
            RpgInteractPromptBubbleDirector.ResolvePromptStyle(InteractPromptKind.Talk, out string enTalk, out _);
            RpgInteractPromptBubbleDirector.ResolvePromptStyle(InteractPromptKind.Inspect, out string enInspect, out _);
            RpgInteractPromptBubbleDirector.ResolvePromptStyle(InteractPromptKind.Enter, out string enEnter, out _);
            RpgInteractPromptBubbleDirector.ResolvePromptStyle(InteractPromptKind.Activate, out string enActivate, out _);
            Assert.That(enTalk, Is.EqualTo("TALK"));
            Assert.That(enInspect, Is.EqualTo("INSPECT"));
            Assert.That(enEnter, Is.EqualTo("ENTER"));
            Assert.That(enActivate, Is.EqualTo("ACTIVATE"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            RpgInteractPromptBubbleDirector.ResolvePromptStyle(InteractPromptKind.Talk, out string zhTalk, out _);
            RpgInteractPromptBubbleDirector.ResolvePromptStyle(InteractPromptKind.Inspect, out string zhInspect, out _);
            RpgInteractPromptBubbleDirector.ResolvePromptStyle(InteractPromptKind.Enter, out string zhEnter, out _);
            RpgInteractPromptBubbleDirector.ResolvePromptStyle(InteractPromptKind.Activate, out string zhActivate, out _);
            Assert.That(zhTalk, Is.EqualTo("对话"));
            Assert.That(zhInspect, Is.EqualTo("调查"));
            Assert.That(zhEnter, Is.EqualTo("进入"));
            Assert.That(zhActivate, Is.EqualTo("启动"));
        }

        [Test]
        public void LayoutPromptPosition_ClampsInsidePortraitAndSanitizesNonFiniteInputs()
        {
            Vector2 size = new Vector2(116f, 28f);
            Vector2 portrait = new Vector2(320f, 800f);

            Vector2 leftClamped = RpgInteractPromptBubbleDirector.LayoutPromptPosition(
                new Vector2(4f, -30f), 0f, size, portrait);
            Assert.That(leftClamped.x, Is.EqualTo(58f));
            Assert.That(leftClamped.y, Is.EqualTo(10f));

            Vector2 rightClamped = RpgInteractPromptBubbleDirector.LayoutPromptPosition(
                new Vector2(420f, 900f), 4f, size, portrait);
            Assert.That(rightClamped.x, Is.EqualTo(262f));
            Assert.That(rightClamped.y, Is.EqualTo(772f));

            Vector2 sanitized = RpgInteractPromptBubbleDirector.LayoutPromptPosition(
                new Vector2(float.NaN, float.PositiveInfinity), float.NegativeInfinity, size, portrait);
            Assert.That(float.IsNaN(sanitized.x), Is.False);
            Assert.That(float.IsNaN(sanitized.y), Is.False);
            Assert.That(sanitized.x, Is.InRange(58f, 262f));
            Assert.That(sanitized.y, Is.InRange(10f, 772f));
        }

        [Test]
        public void ShowForUiTargetAndStep_BuildsNonBlockingPointFilteredBubbleRefreshesLanguageAndCleansUp()
        {
            var targetGo = new GameObject("HarborNpcInteractTarget", typeof(RectTransform));
            targetGo.transform.SetParent(_mockCanvas.transform, false);
            var targetRect = targetGo.GetComponent<RectTransform>();
            targetRect.sizeDelta = new Vector2(64f, 64f);
            targetRect.anchoredPosition = new Vector2(180f, 220f);

            _director.ShowForUiTarget(targetRect, InteractPromptKind.Talk);

            Assert.That(_director.PromptCanvas, Is.Not.Null);
            Assert.That(_director.PromptCanvas.sortingOrder, Is.EqualTo(170));
            Assert.That(_director.PromptCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsPromptVisible, Is.True);
            Assert.That(_director.CurrentLabel, Is.EqualTo("TALK"));

            var graphics = _director.PromptCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(5));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Assert.That(_director.TailTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.TailTexture.GetPixel(4, 0).a, Is.GreaterThan(0.9f));
            Assert.That(_director.TailTexture.GetPixel(0, 0).a, Is.EqualTo(0f));
            Assert.That(_director.TrimTexture.filterMode, Is.EqualTo(FilterMode.Point));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.StepPrompt(0.06f);
            Assert.That(_director.CurrentLabel, Is.EqualTo("对话"));

            _director.HidePrompt();
            Assert.That(_director.IsPromptVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.PromptCanvas, Is.Null);
            Assert.That(_director.TailTexture, Is.Null);
            Assert.That(_director.TrimTexture, Is.Null);
        }
    }
}
