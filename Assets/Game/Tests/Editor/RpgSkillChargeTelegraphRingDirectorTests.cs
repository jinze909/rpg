using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgSkillChargeTelegraphRingDirectorTests
    {
        private GameObject _host;
        private RpgSkillChargeTelegraphRingDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("SkillChargeTelegraphRingTestHost");
            _director = _host.AddComponent<RpgSkillChargeTelegraphRingDirector>();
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
        public void ShowRing_BuildsNonBlockingRootOverlayWithPointFilteredRingAndDistinctPalettes()
        {
            _director.ShowRingAtViewport(SkillTelegraphKind.AllyChannel, new Vector2(0.5f, 0.5f));
            _director.StepRing(0.20f, 1280f, 720f);

            Assert.That(_director.IsRingVisible, Is.True);
            Assert.That(_director.RingCanvas, Is.Not.Null);
            Assert.That(_director.RingCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.RingCanvas.isRootCanvas, Is.True);
            Assert.That(_director.RingCanvas.sortingOrder, Is.EqualTo(154));
            Assert.That(_director.RingCanvas.GetComponent<GraphicRaycaster>(), Is.Null);

            Graphic[] graphics = _director.RingCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(2));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.RingTexture, Is.Not.Null);
            Assert.That(_director.RingTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.RingTexture.width, Is.EqualTo(15));
            Assert.That(_director.RingTexture.height, Is.EqualTo(15));

            Color allyColor = _director.CurrentRingColor;
            _director.ShowRingAtViewport(SkillTelegraphKind.EnemyWindup, new Vector2(0.5f, 0.5f));
            Color enemyColor = _director.CurrentRingColor;
            _director.ShowRingAtViewport(SkillTelegraphKind.TruceResonance, new Vector2(0.5f, 0.5f));
            Color truceColor = _director.CurrentRingColor;

            Assert.That(enemyColor, Is.Not.EqualTo(allyColor));
            Assert.That(truceColor, Is.Not.EqualTo(enemyColor));
        }

        [Test]
        public void StepRing_AnimatesChargeProgressScaleFadesAndDismisses()
        {
            _director.ShowRingAtViewport(SkillTelegraphKind.TruceResonance, new Vector2(0.5f, 0.5f), durationSeconds: 1.0f);
            float initialScale = _director.CurrentScale;

            _director.StepRing(0.25f, 1280f, 720f);
            _director.StepRing(0.25f, 1280f, 720f);
            Assert.That(_director.IsRingVisible, Is.True);
            Assert.That(_director.ChargeProgress, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(_director.CurrentScale, Is.GreaterThan(initialScale));
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1f).Within(0.01f));

            _director.StepRing(0.25f, 1280f, 720f);
            _director.StepRing(0.15f, 1280f, 720f);
            Assert.That(_director.IsRingVisible, Is.True);
            Assert.That(_director.CurrentAlpha, Is.LessThan(0.6f));

            _director.StepRing(0.15f, 1280f, 720f);
            Assert.That(_director.IsRingVisible, Is.False);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void ViewportClampAndNonFiniteInputs_RemainWithinSafeBounds()
        {
            Vector2 portraitLow = RpgSkillChargeTelegraphRingDirector.ClampRingScreenPosition(
                new Vector2(-1f, -1f), 320f, 800f);
            Vector2 portraitHigh = RpgSkillChargeTelegraphRingDirector.ClampRingScreenPosition(
                new Vector2(2f, 2f), 320f, 800f);

            Assert.That(portraitLow.x, Is.GreaterThanOrEqualTo(24f));
            Assert.That(portraitLow.y, Is.GreaterThanOrEqualTo(24f));
            Assert.That(portraitHigh.x, Is.LessThanOrEqualTo(296f));
            Assert.That(portraitHigh.y, Is.LessThanOrEqualTo(776f));

            _director.ShowRingAtViewport(
                SkillTelegraphKind.EnemyWindup,
                new Vector2(float.NaN, float.PositiveInfinity),
                durationSeconds: float.NaN);
            _director.StepRing(float.PositiveInfinity, float.NaN, float.NegativeInfinity);
            Assert.That(float.IsNaN(_director.CurrentAlpha), Is.False);
            Assert.That(float.IsNaN(_director.CurrentScale), Is.False);
        }

        [Test]
        public void CleanupVisuals_DisposesCanvasAndRingTextureSafely()
        {
            _director.ShowRingAtViewport(SkillTelegraphKind.AllyChannel, new Vector2(0.5f, 0.5f));
            _director.CleanupVisuals();

            Assert.That(_director.RingCanvas, Is.Null);
            Assert.That(_director.RingTexture, Is.Null);
            Assert.That(_director.IsRingVisible, Is.False);
        }
    }
}
