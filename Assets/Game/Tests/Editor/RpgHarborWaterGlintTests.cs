using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgHarborWaterGlintTests
    {
        private GameObject _host;
        private RpgHarborWaterGlintDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("HarborWaterGlintTestHost");
            _director = _host.AddComponent<RpgHarborWaterGlintDirector>();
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
        public void SceneGlints_TrackOpenWaterInsteadOfDryGround()
        {
            var owner = new GameObject("Linchao water glint test");
            LinchaoSquareWorld town = null;
            try
            {
                town = LinchaoSquareWorld.Attach(owner.transform, owner.transform);
                Assert.That(town, Is.Not.Null);
                var refresh = typeof(RpgHarborWaterGlintDirector).GetMethod("RefreshSceneGlints",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                var waterUnder = typeof(RpgHarborWaterGlintDirector).GetMethod("HasWaterUnderGlint",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);
                Assert.That(waterUnder, Is.Not.Null);
                refresh.Invoke(_director, null);
                Assert.That(_director.CurrentMood, Is.EqualTo(WaterGlintMood.SunlitHarbor));

                Camera camera = town.WorldCamera;
                camera.rect = new Rect(0f, 0f, 1f, 1f);
                bool sawWet = false, sawDry = false;
                for (int y = 1; y < town.Map.Height - 1 && (!sawWet || !sawDry); y++)
                for (int x = 1; x < town.Map.Width - 1 && (!sawWet || !sawDry); x++)
                {
                    if (town.Map.IsBridge(x, y))
                        continue;
                    bool wet = town.Map.IsWater(x, y);
                    if ((wet && sawWet) || (!wet && sawDry))
                        continue;
                    Vector3 cell = town.WorldRoot.TransformPoint(new Vector3(x + 0.5f, y + 0.5f, 0f));
                    camera.transform.position = new Vector3(cell.x, cell.y, camera.transform.position.z);
                    bool shown = (bool)waterUnder.Invoke(_director, new object[] { new Vector2(0.5f, 0.5f) });
                    Assert.That(shown, Is.EqualTo(wet), "The same screen point can move from water to land.");
                    sawWet |= wet;
                    sawDry |= !wet;
                }
                Assert.That(sawWet && sawDry, Is.True);

                town.Dispose();
                refresh.Invoke(_director, null);
                Assert.That(_director.CurrentMood, Is.EqualTo(WaterGlintMood.Hidden));
            }
            finally
            {
                town?.Dispose();
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void ResolveMoodFromContext_DistinguishesSunlitMoonlitAndHidden()
        {
            Assert.That(
                RpgHarborWaterGlintDirector.ResolveMoodFromContext("LinchaoTavernHall", "Indoor"),
                Is.EqualTo(WaterGlintMood.Hidden));
            Assert.That(
                RpgHarborWaterGlintDirector.ResolveMoodFromContext("LinchaoSquareWorld", "RpgStageWorld"),
                Is.EqualTo(WaterGlintMood.SunlitHarbor));
            Assert.That(
                RpgHarborWaterGlintDirector.ResolveMoodFromContext("OldGuardCampWalk", "NightBridge"),
                Is.EqualTo(WaterGlintMood.MoonlitTide));
        }

        [Test]
        public void SetGlintMoodAndStep_CreatesNonBlockingPointFilteredGlintsAndCleansUp()
        {
            _director.SetGlintMood(WaterGlintMood.MoonlitTide);

            Assert.That(_director.GlintCanvas, Is.Not.Null);
            Assert.That(_director.GlintCanvas.sortingOrder, Is.EqualTo(12));
            Assert.That(_director.GlintCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsGlintVisible, Is.True);
            Assert.That(_director.GlintPoolCount, Is.EqualTo(12));
            Assert.That(_director.FireflyPoolCount, Is.EqualTo(6));

            var graphics = _director.GlintCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(18));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Assert.That(_director.GlintBarTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.GlintBarTexture.GetPixel(3, 1).a, Is.EqualTo(1f));
            Assert.That(_director.FireflyTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.FireflyTexture.GetPixel(1, 1).a, Is.EqualTo(1f));
            Assert.That(_director.FireflyTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            for (int step = 0; step < 25; step++)
            {
                _director.StepGlints(0.06f);
            }

            _director.SetGlintMood(WaterGlintMood.Hidden);
            Assert.That(_director.IsGlintVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.GlintCanvas, Is.Null);
            Assert.That(_director.GlintBarTexture, Is.Null);
            Assert.That(_director.FireflyTexture, Is.Null);
        }
    }
}
