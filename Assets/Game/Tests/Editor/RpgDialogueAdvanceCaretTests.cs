using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgDialogueAdvanceCaretTests
    {
        private GameObject _host;
        private GameObject _mockCanvas;
        private RpgDialogueAdvanceCaretDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("DialogueAdvanceCaretTestHost");
            _director = _host.AddComponent<RpgDialogueAdvanceCaretDirector>();
            _mockCanvas = new GameObject("MockDialogueCanvas", typeof(RectTransform), typeof(Canvas));
            _mockCanvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [TearDown]
        public void TearDown()
        {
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
        public void AutoTarget_FindsTheActualQiQueDialogueButton()
        {
            var storyRoot = new GameObject("Qi Que dialogue caret test");
            M02QiQueNightView scene = null;
            try
            {
                scene = new M02QiQueNightView(storyRoot.transform, true, () => { }, onLocation: true);
                var type = typeof(RpgDialogueAdvanceCaretDirector);
                var refresh = type.GetMethod("RefreshAutoTarget", BindingFlags.Instance | BindingFlags.NonPublic);
                var target = type.GetField("_autoTarget", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);
                Assert.That(target, Is.Not.Null);
                Canvas.ForceUpdateCanvases();
                refresh.Invoke(_director, null);
                if (scene.Pager.IsReading)
                {
                    Assert.That(target.GetValue(_director), Is.Null);
                    scene.Pager.FinishAll();
                    Canvas.ForceUpdateCanvases();
                    refresh.Invoke(_director, null);
                }
                Assert.That(target.GetValue(_director), Is.SameAs(scene.ProgressButton.transform));
            }
            finally
            {
                scene?.Dispose();
                UnityEngine.Object.DestroyImmediate(storyRoot);
            }
        }

        [Test]
        public void LayoutCaretPosition_ClampsInsidePortraitAndSanitizesNonFiniteInputs()
        {
            Vector2 caretSize = new Vector2(22f, 22f);
            Vector2 portrait = new Vector2(320f, 800f);

            Vector2 leftClamped = RpgDialogueAdvanceCaretDirector.LayoutCaretPosition(
                new Vector2(4f, -40f), 0f, caretSize, portrait);
            Assert.That(leftClamped.x, Is.EqualTo(22f));
            Assert.That(leftClamped.y, Is.EqualTo(0f));

            Vector2 rightClamped = RpgDialogueAdvanceCaretDirector.LayoutCaretPosition(
                new Vector2(500f, 900f), 5f, caretSize, portrait);
            Assert.That(rightClamped.x, Is.EqualTo(320f));
            Assert.That(rightClamped.y, Is.EqualTo(778f));

            Vector2 sanitized = RpgDialogueAdvanceCaretDirector.LayoutCaretPosition(
                new Vector2(float.NaN, float.PositiveInfinity), float.NegativeInfinity, caretSize, portrait);
            Assert.That(float.IsNaN(sanitized.x), Is.False);
            Assert.That(float.IsNaN(sanitized.y), Is.False);
            Assert.That(sanitized.x, Is.InRange(22f, 320f));
            Assert.That(sanitized.y, Is.InRange(0f, 778f));
        }

        [Test]
        public void IsDialogueContinueButtonName_MatchesDialogueControlsAndRejectsExplorationButtons()
        {
            Assert.That(RpgDialogueAdvanceCaretDirector.IsDialogueContinueButtonName("DialogueContinueButton", "Canvas"), Is.True);
            Assert.That(RpgDialogueAdvanceCaretDirector.IsDialogueContinueButtonName("NextButton", "M00RollCallDialoguePanel"), Is.True);
            Assert.That(RpgDialogueAdvanceCaretDirector.IsDialogueContinueButtonName("EchoWell Ring button", "EchoWellHud"), Is.False);
            Assert.That(RpgDialogueAdvanceCaretDirector.IsDialogueContinueButtonName("EchoWell Back button", "EchoWellHud"), Is.False);
            Assert.That(RpgDialogueAdvanceCaretDirector.IsDialogueContinueButtonName("ContinueButton", "TitleScreen"), Is.False);
        }

        [Test]
        public void TrackDialogueBoxAndStep_CreatesNonBlockingPointFilteredCaretAndCleansUp()
        {
            var boxGo = new GameObject("DialoguePanelBox", typeof(RectTransform));
            boxGo.transform.SetParent(_mockCanvas.transform, false);
            var boxRect = boxGo.GetComponent<RectTransform>();
            boxRect.sizeDelta = new Vector2(420f, 120f);
            boxRect.anchoredPosition = new Vector2(260f, 110f);

            _director.TrackDialogueBox(boxRect);

            Assert.That(_director.CaretCanvas, Is.Not.Null);
            Assert.That(_director.CaretCanvas.sortingOrder, Is.EqualTo(185));
            Assert.That(_director.CaretCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsCaretVisible, Is.True);

            var graphics = _director.CaretCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(2));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Assert.That(_director.CaretTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.CaretTexture.GetPixel(5, 5).a, Is.EqualTo(1f));
            Assert.That(_director.CaretTexture.GetPixel(5, 1).a, Is.GreaterThan(0.9f));
            Assert.That(_director.CaretTexture.GetPixel(0, 0).a, Is.EqualTo(0f));
            Assert.That(_director.CaretTexture.GetPixel(10, 10).a, Is.EqualTo(0f));

            Assert.That(_director.ShadowTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.ShadowTexture.GetPixel(5, 1).a, Is.GreaterThan(0.5f));
            Assert.That(_director.ShadowTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            Vector2 initialPos = _director.CaretPosition;
            for (int step = 0; step < 12; step++)
            {
                _director.StepCaret(0.05f);
            }

            Assert.That(float.IsNaN(_director.CaretPosition.x), Is.False);
            Assert.That(float.IsNaN(_director.CaretPosition.y), Is.False);
            Assert.That(Vector2.Distance(initialPos, _director.CaretPosition), Is.LessThan(20f));

            _director.TrackDialogueBox(null);
            Assert.That(_director.IsCaretVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.CaretCanvas, Is.Null);
            Assert.That(_director.CaretTexture, Is.Null);
            Assert.That(_director.ShadowTexture, Is.Null);
        }
    }
}
