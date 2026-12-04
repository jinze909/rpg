using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCombatFeedbackVignetteTests
    {
        private GameObject _host;
        private RpgCombatFeedbackVignetteDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("CombatFeedbackVignetteTestHost");
            _director = _host.AddComponent<RpgCombatFeedbackVignetteDirector>();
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
        public void PresentHeroHealth_TracksActualDamageAndStopsAfterRecoveryOrDefeat()
        {
            _director.PresentHeroHealth(5, 5, 5);
            Assert.That(_director.IsPulseActive, Is.False);
            Assert.That(_director.TrackedHealthRatio, Is.EqualTo(1f));

            _director.PresentHeroHealth(5, 1, 5);
            Assert.That(_director.IsPulseActive, Is.True);
            Assert.That(_director.TrackedHealthRatio, Is.EqualTo(0.2f).Within(0.001f));

            _director.CancelAll();
            _director.PresentHeroHealth(1, 3, 5);
            Assert.That(_director.IsPulseActive, Is.False);
            Assert.That(_director.TrackedHealthRatio, Is.EqualTo(0.6f).Within(0.001f));

            _director.PresentHeroHealth(1, 0, 5);
            Assert.That(_director.IsPulseActive, Is.True);
            Assert.That(_director.TrackedHealthRatio, Is.EqualTo(1f));
            _director.StepFeedback(1f);
            Assert.That(_director.FeedbackCanvas.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Curves_RemainBoundedAndSafeForNonFiniteValues()
        {
            Assert.That(RpgCombatFeedbackVignetteDirector.EvaluatePulseAlpha(float.NaN, 0.3f), Is.EqualTo(0f));
            Assert.That(RpgCombatFeedbackVignetteDirector.EvaluatePulseAlpha(0.18f, 0.3f), Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(RpgCombatFeedbackVignetteDirector.EvaluatePulseAlpha(1.0f, 0.3f), Is.EqualTo(0f).Within(0.001f));

            float lowHp = RpgCombatFeedbackVignetteDirector.EvaluateHeartbeatAlpha(0.4f, 0.8f);
            Assert.That(lowHp, Is.InRange(0.06f, 0.18f));
            Assert.That(float.IsNaN(RpgCombatFeedbackVignetteDirector.EvaluateHeartbeatAlpha(float.PositiveInfinity, float.NaN)),
                Is.False);
        }

        [Test]
        public void TriggerPulseAndLowHealth_UsesPerimeterStripsAndHidesWhenRecovered()
        {
            _director.TriggerPulse(CombatEdgePulseKind.DamageHit, 1.0f);

            Assert.That(_director.FeedbackCanvas, Is.Not.Null);
            Assert.That(_director.FeedbackCanvas.sortingOrder, Is.EqualTo(55));
            Assert.That(_director.FeedbackCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsPulseActive, Is.True);

            var graphics = _director.FeedbackCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(4));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
                float span = graphics[i].rectTransform.anchorMax.y - graphics[i].rectTransform.anchorMin.y;
                Assert.That(span, Is.LessThan(0.15f), "Feedback rim strips must never cover the center viewport.");
            }

            // Top rim texture fades from opaque outer edge to transparent inner edge.
            Assert.That(_director.RimTexture.GetPixel(4, 23).a, Is.GreaterThan(0.95f));
            Assert.That(_director.RimTexture.GetPixel(4, 0).a, Is.LessThan(0.01f));

            _director.StepFeedback(0.05f);
            Assert.That(_director.CurrentPulseAlpha, Is.GreaterThan(0.15f));

            _director.StepFeedback(0.30f);
            Assert.That(_director.IsPulseActive, Is.False);
            Assert.That(_director.FeedbackCanvas.gameObject.activeSelf, Is.False);

            // Low-HP heartbeat rim activates below 30% and clears via CancelAll.
            _director.SetLowHealthRatio(0.15f);
            _director.StepFeedback(0.25f);
            Assert.That(_director.CurrentLowHealthAlpha, Is.GreaterThan(0.05f));
            Assert.That(_director.FeedbackCanvas.gameObject.activeSelf, Is.True);

            _director.CancelAll();
            Assert.That(_director.CurrentLowHealthAlpha, Is.EqualTo(0f));
            Assert.That(_director.FeedbackCanvas.gameObject.activeSelf, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.FeedbackCanvas, Is.Null);
            Assert.That(_director.RimTexture, Is.Null);
        }
    }
}
