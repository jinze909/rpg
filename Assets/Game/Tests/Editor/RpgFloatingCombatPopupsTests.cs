using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgFloatingCombatPopupsTests
    {
        private GameObject _host;
        private RpgFloatingCombatPopupsDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("FloatingCombatPopupsTestHost");
            _director = _host.AddComponent<RpgFloatingCombatPopupsDirector>();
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
        public void Curves_GuardAgainstNonFiniteInputsAndFollowElasticArcProfile()
        {
            Assert.That(RpgFloatingCombatPopupsDirector.EvaluatePopScale(float.NaN, false), Is.GreaterThan(0.5f));
            Assert.That(RpgFloatingCombatPopupsDirector.EvaluatePopScale(0.14f, true),
                Is.GreaterThan(RpgFloatingCombatPopupsDirector.EvaluatePopScale(0.14f, false)));
            Assert.That(RpgFloatingCombatPopupsDirector.EvaluatePopScale(0.5f, false), Is.EqualTo(1f).Within(0.001f));

            Vector2 peakOffset = RpgFloatingCombatPopupsDirector.EvaluateArcOffset(0.8f, 20f, 50f);
            Assert.That(peakOffset.y, Is.GreaterThan(45f));
            Assert.That(float.IsNaN(RpgFloatingCombatPopupsDirector.EvaluateArcOffset(float.PositiveInfinity, float.NaN, float.NaN).x),
                Is.False);

            Assert.That(RpgFloatingCombatPopupsDirector.EvaluateAlpha(0.5f), Is.EqualTo(1f));
            Assert.That(RpgFloatingCombatPopupsDirector.EvaluateAlpha(1.0f), Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void SpawnAndStepPopups_CreatesNonBlockingOutlinedLabelsAndCleansUpAfterLifetime()
        {
            _director.SpawnDamage(24, new Vector2(0.55f, 0.52f), isCritical: true);
            _director.SpawnHeal(15, new Vector2(0.32f, 0.45f));
            _director.SpawnStatus(CombatPopupKind.Guard, "格挡", new Vector2(0.35f, 0.48f));

            Assert.That(_director.PopupCanvas, Is.Not.Null);
            Assert.That(_director.PopupCanvas.sortingOrder, Is.EqualTo(72));
            Assert.That(_director.PopupCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.ActivePopupCount, Is.EqualTo(3));

            var graphics = _director.PopupCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(3));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
                Assert.That(graphics[i].GetComponent<Outline>(), Is.Not.Null);
            }

            _director.StepPopups(0.25f);
            Assert.That(_director.ActivePopupCount, Is.EqualTo(3));

            _director.StepPopups(1.2f);
            Assert.That(_director.ActivePopupCount, Is.EqualTo(0));

            _director.CleanupVisuals();
            Assert.That(_director.PopupCanvas, Is.Null);
        }
    }
}
