using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCombatHitSparkDirectorTests
    {
        private GameObject _host;
        private RpgCombatHitSparkDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("CombatHitSparkTestHost");
            _director = _host.AddComponent<RpgCombatHitSparkDirector>();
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
        public void TriggerBurst_CreatesNonBlockingOverlayAndPointFilteredTextures()
        {
            _director.TriggerBurst(CombatHitSparkKind.Critical, new Vector2(0.55f, 0.45f), 1280f, 720f);

            Assert.That(_director.SparkCanvas, Is.Not.Null);
            Assert.That(_director.SparkCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(_director.SparkCanvas.isRootCanvas, Is.True);
            Assert.That(_director.SparkCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsOverlayActive, Is.True);
            Assert.That(_director.IsFlashActive, Is.True);
            Assert.That(_director.ActiveSparkCount, Is.EqualTo(12));

            Graphic[] graphics = _director.SparkCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.EqualTo(RpgCombatHitSparkDirector.MaxPooledSparks + 1));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }

            Assert.That(_director.StarburstTexture, Is.Not.Null);
            Assert.That(_director.StarburstTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.PixelDotTexture, Is.Not.Null);
            Assert.That(_director.PixelDotTexture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void HealthLossTriggersSparksButHealingAndOffscreenHitsDoNot()
        {
            var eye = new GameObject("Hit spark test camera", typeof(Camera));
            try
            {
                var view = eye.GetComponent<Camera>();
                view.orthographic = true;
                view.transform.position = new Vector3(0f, 0f, -10f);
                view.rect = new Rect(0.1f, 0.2f, 0.8f, 0.6f);
                Assert.That(_director.TryTriggerHealthLoss(12, 12, view, Vector3.zero), Is.False);
                Assert.That(_director.TryTriggerHealthLoss(12, 15, view, Vector3.zero), Is.False);
                Assert.That(_director.TryTriggerHealthLoss(12, 8, view, new Vector3(100f, 100f, 0f)), Is.False);
                Assert.That(_director.IsOverlayActive, Is.False);
                Assert.That(_director.TryTriggerHealthLoss(12, 8, view, Vector3.zero), Is.True);
                Assert.That(_director.ActiveSparkCount, Is.EqualTo(6));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(eye);
            }
        }

        [Test]
        public void StepBursts_ExpiresFlashAndParticlesAndDeactivatesCanvas()
        {
            _director.TriggerBurst(CombatHitSparkKind.Hit, new Vector2(0.5f, 0.5f));
            Assert.That(_director.ActiveSparkCount, Is.EqualTo(6));

            _director.StepBursts(0.20f);
            Assert.That(_director.IsFlashActive, Is.False);
            Assert.That(_director.ActiveSparkCount, Is.GreaterThan(0));

            for (int i = 0; i < 6; i++)
            {
                _director.StepBursts(0.10f);
            }

            Assert.That(_director.ActiveSparkCount, Is.EqualTo(0));
            Assert.That(_director.IsOverlayActive, Is.False);
        }

        [Test]
        public void NonFiniteInputsAndPoolCap_RemainBoundedAndCleanupDestroysResources()
        {
            _director.TriggerBurst(CombatHitSparkKind.Critical, new Vector2(float.NaN, float.PositiveInfinity), float.NaN, float.NegativeInfinity);
            _director.TriggerBurst(CombatHitSparkKind.Critical, new Vector2(0.4f, 0.4f));
            _director.TriggerBurst(CombatHitSparkKind.Critical, new Vector2(0.6f, 0.6f));

            Assert.That(_director.ActiveSparkCount, Is.LessThanOrEqualTo(RpgCombatHitSparkDirector.MaxPooledSparks));

            _director.StepBursts(float.NaN);
            _director.ClearBursts();
            Assert.That(_director.ActiveSparkCount, Is.EqualTo(0));
            Assert.That(_director.IsOverlayActive, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.SparkCanvas, Is.Null);
            Assert.That(_director.StarburstTexture, Is.Null);
            Assert.That(_director.PixelDotTexture, Is.Null);
        }
    }
}
