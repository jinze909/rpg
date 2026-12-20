using System.Collections;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    public sealed class RpgSceneTransitionCurtainTests
    {
        private GameObject _host;
        private RpgSceneTransitionCurtainDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("SceneTransitionCurtainTestHost");
            _director = _host.AddComponent<RpgSceneTransitionCurtainDirector>();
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
        public void ResolvePalette_ProvidesDistinctColorsForEachMood()
        {
            RpgSceneTransitionCurtainDirector.ResolvePalette(
                TransitionCurtainMood.InkScroll, out Color inkScroll, out Color inkTrim);
            RpgSceneTransitionCurtainDirector.ResolvePalette(
                TransitionCurtainMood.TideMist, out Color tideInk, out Color tideTrim);
            RpgSceneTransitionCurtainDirector.ResolvePalette(
                TransitionCurtainMood.EmberClash, out Color emberInk, out Color emberTrim);

            Assert.That(inkTrim, Is.Not.EqualTo(tideTrim));
            Assert.That(tideTrim, Is.Not.EqualTo(emberTrim));
            Assert.That(inkScroll.a, Is.GreaterThan(0.9f));
            Assert.That(tideInk.b, Is.GreaterThan(tideInk.r));
            Assert.That(emberInk.r, Is.GreaterThan(emberInk.b));
        }

        [Test]
        public void TriggerAndStep_EnforcesNonBlockingPointFilteredShuttersAndCompletesCleanly()
        {
            _director.TriggerTransition(TransitionCurtainMood.InkScroll, 0.20f, 0.10f, 0.20f);

            Assert.That(_director.CurtainCanvas, Is.Not.Null);
            Assert.That(_director.CurtainCanvas.sortingOrder, Is.EqualTo(210));
            var scaler = _director.CurtainCanvas.GetComponent<CanvasScaler>();
            Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            Assert.That(_director.CurtainCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsTransitioning, Is.True);
            Assert.That(_director.IsCanvasActive, Is.True);
            Assert.That(_director.Phase, Is.EqualTo(TransitionCurtainPhase.Closing));

            var graphics = _director.CurtainCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(7));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            // Point-filtered dither fringe and brass crest textures.
            Assert.That(_director.DitherFringeTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.DitherFringeTexture.GetPixel(0, 3).a, Is.EqualTo(1f));
            Assert.That(_director.DitherFringeTexture.GetPixel(0, 0).a, Is.EqualTo(0f));
            Assert.That(_director.CrestTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.CrestTexture.GetPixel(5, 5).a, Is.EqualTo(1f));
            Assert.That(_director.CrestTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            // Non-finite deltaTime must not corrupt progress.
            _director.StepTransition(float.NaN);
            Assert.That(float.IsNaN(_director.ClosedProgress), Is.False);

            // Halfway through close.
            _director.StepTransition(0.10f);
            Assert.That(_director.Phase, Is.EqualTo(TransitionCurtainPhase.Closing));
            Assert.That(_director.ClosedProgress, Is.InRange(0.5f, 0.95f));

            // Advance into hold peak.
            _director.StepTransition(0.12f);
            Assert.That(_director.Phase, Is.EqualTo(TransitionCurtainPhase.Holding));
            Assert.That(_director.ClosedProgress, Is.EqualTo(1f).Within(0.001f));

            // Advance into opening phase.
            _director.StepTransition(0.12f);
            Assert.That(_director.Phase, Is.EqualTo(TransitionCurtainPhase.Opening));
            Assert.That(_director.ClosedProgress, Is.LessThan(1f));

            // Finish opening and verify idle deactivation.
            _director.StepTransition(0.30f);
            Assert.That(_director.Phase, Is.EqualTo(TransitionCurtainPhase.Idle));
            Assert.That(_director.IsTransitioning, Is.False);
            Assert.That(_director.IsCanvasActive, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.CurtainCanvas, Is.Null);
            Assert.That(_director.DitherFringeTexture, Is.Null);
            Assert.That(_director.CrestTexture, Is.Null);
        }

        [UnityTest]
        public IEnumerator ReflowTrimInSameTransitionAndRestoreWideThickness()
        {
            yield return new EnterPlayMode(expectDomainReload: true);
            var director = RpgSceneTransitionCurtainDirector.Instance;
            Assert.That(director, Is.Not.Null);
            director.TriggerTransition(TransitionCurtainMood.TideMist, 0.20f, 0.40f, 0.20f);
            director.StepTransition(0.20f);
            var canvas = director.CurtainCanvas;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var scaleWas = canvas.scaleFactor;
            bool enabledWas = scaler.enabled;
            try
            {
                scaler.enabled = false;
                var trims = System.Array.FindAll(canvas.GetComponentsInChildren<Image>(true),
                    img => img.name.EndsWith("_BrassTrim", System.StringComparison.Ordinal));
                Assert.That(trims.Length, Is.EqualTo(2));
                float position = director.ClosedProgress;
                var c = new[] { 0.5f, 320f / 1920f, 0.5f };
                var wanted = new[] { 2f, 6f, 2f };
                for (int i = 0; i < c.Length; i++)
                {
                    canvas.scaleFactor = c[i];
                    Canvas.ForceUpdateCanvases();
                    foreach (var trim in trims)
                    {
                        Assert.That(trim.rectTransform.rect.height, Is.EqualTo(wanted[i]).Within(0.03f));
                        Assert.That(trim.rectTransform.rect.height * c[i], Is.GreaterThanOrEqualTo(0.99f));
                        Assert.That(trim.raycastTarget, Is.False);
                    }
                    Assert.That(director.ClosedProgress, Is.EqualTo(position));
                    Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Null);
                }
            }
            finally
            {
                scaler.enabled = enabledWas;
                canvas.scaleFactor = scaleWas;
                director.CancelTransition();
            }
            yield return new ExitPlayMode();
        }

        [Test]
        public void CancelTransition_DeactivatesCurtainImmediatelyAndResetsProgress()
        {
            _director.TriggerTransition(TransitionCurtainMood.EmberClash, 0.20f, 0.10f, 0.20f);
            _director.StepTransition(0.15f);
            Assert.That(_director.IsTransitioning, Is.True);
            Assert.That(_director.IsCanvasActive, Is.True);

            _director.CancelTransition();
            Assert.That(_director.Phase, Is.EqualTo(TransitionCurtainPhase.Idle));
            Assert.That(_director.ClosedProgress, Is.EqualTo(0f));
            Assert.That(_director.IsTransitioning, Is.False);
            Assert.That(_director.IsCanvasActive, Is.False);
        }

        [Test]
        public void RefreshWorldTransition_TriggersOnlyOnActualStageWorldSwap()
        {
            var firstOwner = new GameObject("FirstTransitionStage");
            var secondOwner = new GameObject("SecondTransitionStage");
            LinchaoSquareWorld first = null;
            LinchaoSquareWorld second = null;
            try
            {
                first = LinchaoSquareWorld.Attach(firstOwner.transform, firstOwner.transform);
                Assert.That(first, Is.Not.Null);
                first.WorldCamera.depth = 3f;

                // Initial world observation seeds tracking without firing a boot curtain.
                _director.RefreshWorldTransition();
                Assert.That(_director.IsTransitioning, Is.False);

                // Swapping to a higher-depth front world triggers the TideMist transition curtain.
                second = LinchaoSquareWorld.Attach(secondOwner.transform, secondOwner.transform);
                Assert.That(second, Is.Not.Null);
                second.WorldCamera.depth = 5f;

                _director.RefreshWorldTransition();
                Assert.That(_director.IsTransitioning, Is.True);
                Assert.That(_director.ActiveMood, Is.EqualTo(TransitionCurtainMood.TideMist));
                Assert.That(_director.Phase, Is.EqualTo(TransitionCurtainPhase.Closing));
            }
            finally
            {
                second?.Dispose();
                first?.Dispose();
                UnityEngine.Object.DestroyImmediate(secondOwner);
                UnityEngine.Object.DestroyImmediate(firstOwner);
            }
        }
    }
}
