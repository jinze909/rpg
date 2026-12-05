using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMenuSelectionCursorTests
    {
        private GameObject _host;
        private GameObject _mockCanvas;
        private RpgMenuSelectionCursorDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("MenuSelectionCursorTestHost");
            _director = _host.AddComponent<RpgMenuSelectionCursorDirector>();
            _mockCanvas = new GameObject("MockMenuCanvas", typeof(RectTransform), typeof(Canvas));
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
        public void CompactPointer_InsertsInsideTheSelectedControlRatherThanItsNeighbor()
        {
            float right = RpgMenuSelectionCursorDirector.LayoutCompactPointerPivotX(164f, -1f, 320f);
            Assert.That(right - 8f, Is.GreaterThan(164f));
            Assert.That(right, Is.LessThan(180f));
        }

        [Test]
        public void CompactPixelPointerStaysInItsButtonOnFractionalCanvasEdges()
        {
            foreach (float left in new[] { 163.33f, 52.67f })
                foreach (float bounce in new[] { -1f, 1f })
                {
                    float pivot = RpgMenuSelectionCursorDirector.LayoutCompactPointerPivotX(left, bounce, 320f);
                    string context = "left=" + left + ", bob=" + bounce;
                    Assert.That(pivot - 4f - left, Is.InRange(5.5f, 8.5f), context);
                    Assert.That(pivot - 8f, Is.GreaterThanOrEqualTo(left), context);
                }
        }

        [Test]
        public void PointerPivot_StaysInsidePortraitEdges()
        {
            Assert.That(RpgMenuSelectionCursorDirector.LayoutPointerPivotX(8f, -3f, 18f, 320f), Is.EqualTo(18f));
            Assert.That(RpgMenuSelectionCursorDirector.LayoutPointerPivotX(350f, 3f, 18f, 320f), Is.EqualTo(320f));
            Assert.That(RpgMenuSelectionCursorDirector.LayoutPointerPivotX(160f, 0f, 18f, 320f),
                Is.InRange(100f, 160f));
        }

        [Test]
        public void TrackTargetAndStep_DisplaysNonBlockingPointFilteredPointerAndHidesWhenCleared()
        {
            var buttonGo = new GameObject("TestActionButton", typeof(RectTransform), typeof(Button));
            buttonGo.transform.SetParent(_mockCanvas.transform, false);
            var buttonRect = buttonGo.GetComponent<RectTransform>();
            buttonRect.sizeDelta = new Vector2(180f, 44f);
            buttonRect.anchoredPosition = new Vector2(320f, 200f);

            _director.TrackTarget(buttonRect);

            Assert.That(_director.CursorCanvas, Is.Not.Null);
            Assert.That(_director.CursorCanvas.sortingOrder, Is.EqualTo(190));
            Assert.That(_director.CursorCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsCursorVisible, Is.True);

            var graphics = _director.CursorCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(1));
            Assert.That(graphics[0].raycastTarget, Is.False);

            // Point-filtered 9x9 pixel arrow must have solid center glint and transparent top-right corner.
            Assert.That(_director.CursorTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.CursorTexture.GetPixel(3, 4).a, Is.EqualTo(1f));
            Assert.That(_director.CursorTexture.GetPixel(8, 8).a, Is.EqualTo(0f));

            Vector2 initialPos = _director.CursorPosition;
            _director.StepCursor(0.25f);
            Assert.That(float.IsNaN(_director.CursorPosition.x), Is.False);
            Assert.That(float.IsNaN(_director.CursorPosition.y), Is.False);
            Assert.That(Vector2.Distance(initialPos, _director.CursorPosition), Is.LessThan(20f));

            _director.TrackTarget(null);
            Assert.That(_director.IsCursorVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.CursorCanvas, Is.Null);
            Assert.That(_director.CursorTexture, Is.Null);
        }
    }
}
