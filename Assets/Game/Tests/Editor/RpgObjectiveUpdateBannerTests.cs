using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgObjectiveUpdateBannerTests
    {
        private GameObject _host;
        private RpgObjectiveUpdateBannerDirector _director;
        private string _priorLanguage;

        [SetUp]
        public void SetUp()
        {
            _priorLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _host = new GameObject("ObjectiveUpdateBannerTestHost");
            _director = _host.AddComponent<RpgObjectiveUpdateBannerDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            SoundwellUiLocalization.SetLanguage(_priorLanguage);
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
        public void ConfirmedM02Route_AnnouncesTheNextObjectiveInChinese()
        {
            var instance = typeof(RpgObjectiveUpdateBannerDirector).GetField("_instance",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(instance, Is.Not.Null);
            object before = instance.GetValue(null);
            LinchaoTownWalk walk = null;
            try
            {
                instance.SetValue(null, _director);
                SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                walk = LinchaoTownWalk.Begin(_host.transform, "M02 objective test",
                    M02HarborTown.StartMarker, M02HarborTown.HarborOfficeDoorMarker,
                    "Reach the harbor office", "前往港务署", () => { }, holdWorldOnArrival: true);
                Assert.That(walk, Is.Not.Null);
                Assert.That(_director.IsShowingBanner, Is.False, "The initial chapter does not announce twice.");
                walk.PlaceAtTarget();
                Assert.That(walk.TryArrive(), Is.True);

                Assert.That(M02HarborTown.ContinueTo(walk, M02HarborPlace.QiQueWarehouse, () => { }), Is.True);
                Assert.That(_director.CurrentTag, Is.EqualTo("目标更新"));
                Assert.That(_director.CurrentMessage, Is.EqualTo(M02HarborTown.GoalChinese(M02HarborPlace.QiQueWarehouse)));
            }
            finally
            {
                walk?.Release();
                instance.SetValue(null, before);
            }
        }

        [Test]
        public void EnqueueAndStepBanner_QueuesUpdatesWithoutBlockingRaycastsAndCleansUp()
        {
            _director.EnqueueBanner(ObjectiveBannerKind.ObjectiveUpdated, "前往听潮井查明回声");
            _director.EnqueueBanner(ObjectiveBannerKind.ClueDiscovered, "拾获测绘员的铜牌");

            Assert.That(_director.BannerCanvas, Is.Not.Null);
            Assert.That(_director.BannerCanvas.sortingOrder, Is.EqualTo(66));
            Assert.That(_director.BannerCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsShowingBanner, Is.True);
            Assert.That(_director.QueuedCount, Is.EqualTo(1));
            Assert.That(_director.CurrentMessage, Is.EqualTo("前往听潮井查明回声"));

            var graphics = _director.BannerCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(5));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            // Point-filtered 7x7 compass star has solid center and transparent corner.
            Assert.That(_director.StarIconTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.StarIconTexture.GetPixel(3, 3).a, Is.EqualTo(1f));
            Assert.That(_director.StarIconTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            // Hold phase shows full opacity.
            _director.StepBanner(0.5f);
            Assert.That(_director.CurrentAlpha, Is.EqualTo(1f).Within(0.01f));

            // Completing first banner advances cleanly to queued clue banner.
            _director.StepBanner(2.8f);
            Assert.That(_director.IsShowingBanner, Is.True);
            Assert.That(_director.QueuedCount, Is.EqualTo(0));
            Assert.That(_director.CurrentMessage, Is.EqualTo("拾获测绘员的铜牌"));
            Assert.That(_director.CurrentTag, Does.Contain("CLUE"));

            // Completing second banner hides canvas.
            _director.StepBanner(3.2f);
            Assert.That(_director.IsShowingBanner, Is.False);
            Assert.That(_director.BannerCanvas.gameObject.activeSelf, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.BannerCanvas, Is.Null);
            Assert.That(_director.StarIconTexture, Is.Null);
        }
    }
}
