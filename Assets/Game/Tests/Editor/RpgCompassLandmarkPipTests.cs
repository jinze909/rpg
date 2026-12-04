using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCompassLandmarkPipTests
    {
        private GameObject _host;
        private RpgCompassLandmarkPipDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("CompassLandmarkPipTestHost");
            _director = _host.AddComponent<RpgCompassLandmarkPipDirector>();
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
        public void ComputeNormalizedBearingAndWidth_ClampCleanlyAndSanitizeNonFiniteInputs()
        {
            Assert.That(
                RpgCompassLandmarkPipDirector.ComputeNormalizedBearing(Vector3.zero, new Vector3(8f, 0f, 0f), 16f),
                Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(
                RpgCompassLandmarkPipDirector.ComputeNormalizedBearing(Vector3.zero, new Vector3(-40f, 0f, 0f), 16f),
                Is.EqualTo(-1f));
            Assert.That(
                RpgCompassLandmarkPipDirector.ComputeNormalizedBearing(new Vector3(float.NaN, 0f, 0f), Vector3.right, 16f),
                Is.EqualTo(0f));

            Assert.That(RpgCompassLandmarkPipDirector.LayoutStripWidth(320f), Is.EqualTo(160f));
            Assert.That(RpgCompassLandmarkPipDirector.LayoutStripWidth(200f), Is.EqualTo(136f));
            Assert.That(RpgCompassLandmarkPipDirector.LayoutStripWidth(1920f), Is.EqualTo(208f));
            Assert.That(RpgCompassLandmarkPipDirector.LayoutStripWidth(float.NaN), Is.EqualTo(160f));
        }

        [Test]
        public void SetTargetAndStep_BuildsNonBlockingPointFilteredCompassAndHidesOnArrival()
        {
            _director.SetTarget(new Vector3(12f, 2f, 0f), CompassPipKind.SideLandmark);
            _director.StepCompass(Vector3.zero, 0.05f);

            Assert.That(_director.CompassCanvas, Is.Not.Null);
            Assert.That(_director.CompassCanvas.sortingOrder, Is.EqualTo(155));
            Assert.That(_director.CompassCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsCompassVisible, Is.True);
            Assert.That(_director.CurrentKind, Is.EqualTo(CompassPipKind.SideLandmark));
            Assert.That(_director.NormalizedBearing, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(_director.IsLeftOverflowActive, Is.False);
            Assert.That(_director.IsRightOverflowActive, Is.False);

            var graphics = _director.CompassCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(5));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Assert.That(_director.TicksTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.TicksTexture.GetPixel(16, 1).a, Is.EqualTo(1f));
            Assert.That(_director.PipTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.PipTexture.GetPixel(3, 3).a, Is.EqualTo(1f));
            Assert.That(_director.PipTexture.GetPixel(0, 0).a, Is.EqualTo(0f));
            Assert.That(_director.ChevronTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.ChevronTexture.GetPixel(4, 3).a, Is.EqualTo(1f));
            Assert.That(_director.ChevronTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            // Arriving within hide radius automatically hides the compass strip.
            _director.StepCompass(new Vector3(11.8f, 2.0f, 0f), 0.05f);
            Assert.That(_director.IsCompassVisible, Is.False);

            _director.ClearTarget();
            _director.CleanupVisuals();
            Assert.That(_director.CompassCanvas, Is.Null);
            Assert.That(_director.TicksTexture, Is.Null);
            Assert.That(_director.PipTexture, Is.Null);
            Assert.That(_director.ChevronTexture, Is.Null);
        }

        [Test]
        public void TransformTargetAndOverflowChevrons_TrackDynamicTargetAndHideWhenDestroyed()
        {
            var landmark = new GameObject("DynamicHarborLandmark");
            try
            {
                landmark.transform.position = new Vector3(30f, 0f, 0f);
                _director.SetTarget(landmark.transform, CompassPipKind.MainObjective);
                _director.StepCompass(Vector3.zero, 0.05f);

                Assert.That(_director.IsCompassVisible, Is.True);
                Assert.That(_director.IsRightOverflowActive, Is.True);
                Assert.That(_director.IsLeftOverflowActive, Is.False);

                landmark.transform.position = new Vector3(-30f, 0f, 0f);
                _director.StepCompass(Vector3.zero, 0.05f);
                Assert.That(_director.IsLeftOverflowActive, Is.True);
                Assert.That(_director.IsRightOverflowActive, Is.False);

                UnityEngine.Object.DestroyImmediate(landmark);
                landmark = null;
                _director.StepCompass(Vector3.zero, 0.05f);
                Assert.That(_director.IsCompassVisible, Is.False);
                Assert.That(_director.IsLeftOverflowActive, Is.False);
                Assert.That(_director.IsRightOverflowActive, Is.False);
            }
            finally
            {
                if (landmark != null)
                {
                    UnityEngine.Object.DestroyImmediate(landmark);
                }
            }
        }
    }
}
