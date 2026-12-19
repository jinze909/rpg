using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgAreaArrivalBannerTests
    {
        private GameObject _host;
        private RpgAreaArrivalBannerDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("AreaArrivalBannerTestHost");
            _director = _host.AddComponent<RpgAreaArrivalBannerDirector>();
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
        public void BannerOverlaysUseExpandFitReferenceArea()
        {
            var objectiveHost = new GameObject("ObjectiveBannerScalerTestHost");
            var plaqueHost = new GameObject("SceneTransitionPlaqueScalerTestHost");
            RpgObjectiveUpdateBannerDirector objective = null;
            try
            {
                _director.EnsureVisualsBuilt();
                CanvasScaler areaScaler = _director.BannerCanvas.GetComponent<CanvasScaler>();
                Assert.That(areaScaler, Is.Not.Null);
                Assert.That(areaScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(areaScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(areaScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));

                objective = objectiveHost.AddComponent<RpgObjectiveUpdateBannerDirector>();
                objective.EnsureVisualsBuilt();
                CanvasScaler objectiveScaler = objective.BannerCanvas.GetComponent<CanvasScaler>();
                Assert.That(objectiveScaler, Is.Not.Null);
                Assert.That(objectiveScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(objectiveScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(objectiveScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));

                var plaque = plaqueHost.AddComponent<RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul>();
                plaque.EnsureVisualHierarchy();
                CanvasScaler plaqueScaler = plaqueHost.GetComponentInChildren<CanvasScaler>(true);
                Assert.That(plaqueScaler, Is.Not.Null);
                Assert.That(plaqueScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(plaqueScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(plaqueScaler.referenceResolution, Is.EqualTo(new Vector2(1280f, 720f)));
            }
            finally
            {
                objective?.CleanupVisuals();
                UnityEngine.Object.DestroyImmediate(objectiveHost);
                UnityEngine.Object.DestroyImmediate(plaqueHost);
            }
        }

        [Test]
        public void TrialArrival_ClearsWhenRoleCombatClaimsPresentation()
        {
            var roleHost = new GameObject("Role encounter presentation");
            var plaqueHost = new GameObject("EchoWell transition presentation");
            OrkRoleEncounter roleEncounter = null;
            try
            {
                var trigger = typeof(RpgAreaArrivalBannerDirector).GetMethod("TryTriggerForScene",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(trigger, Is.Not.Null);
                trigger.Invoke(_director, new object[] { RpgDevTrialEntry.SceneName });
                Assert.That(_director.IsBannerVisible, Is.False, "Only the scene-transition plaque owns this arrival.");

                var plaque = plaqueHost.AddComponent<RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul>();
                plaque.TriggerSceneArrival(RpgDevTrialEntry.SceneName, true);
                plaque.StepAnimation(0.21f);
                Assert.That(plaque.PlaqueAlpha, Is.GreaterThan(0f));
                Assert.That(plaque.CurtainAlpha, Is.GreaterThan(0f));

                // EditMode does not invoke OnEnable; register the real source explicitly.
                roleEncounter = roleHost.AddComponent<OrkRoleEncounter>();
                RpgBattleActivity.Register(roleEncounter);
                Assert.That(RpgBattleActivity.HasResolvedActionPresenter, Is.True,
                    "The role encounter owns the arrival before its first ORK turn.");
                plaque.StepAnimation(0.01f);
                Assert.That(plaque.PlaqueAlpha, Is.Zero);
                Assert.That(plaque.CurtainAlpha, Is.Zero);
                Assert.That(plaque.IsAnimating, Is.False);
            }
            finally
            {
                RpgBattleActivity.Unregister(roleEncounter);
                UnityEngine.Object.DestroyImmediate(roleHost);
                UnityEngine.Object.DestroyImmediate(plaqueHost);
            }
        }

        [Test]
        public void StoryArea_AnnouncesLinchaoOnceWithoutLoadingAnotherScene()
        {
            var root = new GameObject("Linchao arrival test");
            LinchaoSquareWorld town = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var refresh = typeof(RpgAreaArrivalBannerDirector).GetMethod("RefreshStoryArea",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);
                refresh.Invoke(_director, null);
                Assert.That(_director.BannerCanvas, Is.Null);

                town = LinchaoSquareWorld.Attach(root.transform, root.transform);
                Assert.That(town, Is.Not.Null);
                refresh.Invoke(_director, null);
                Assert.That(_director.CurrentTitle, Is.EqualTo("LINCHAO SQUARE"));
                Assert.That(_director.CurtainAlpha, Is.Zero);

                _director.StepAnimation(0.4f);
                float visibleAlpha = _director.BannerAlpha;
                Assert.That(visibleAlpha, Is.GreaterThan(0.9f));
                refresh.Invoke(_director, null);
                Assert.That(_director.BannerAlpha, Is.EqualTo(visibleAlpha));

                town.Dispose();
                refresh.Invoke(_director, null);
                Assert.That(_director.IsBannerVisible, Is.False);
            }
            finally
            {
                town?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void TryResolveAreaTitle_MapsExplorationScenesAndSkipsTitleOrBattle()
        {
            Assert.That(RpgAreaArrivalBannerDirector.TryResolveAreaTitle("EchoWellTitle", out _, out _), Is.False);
            Assert.That(RpgAreaArrivalBannerDirector.TryResolveAreaTitle("OrkBattleScene", out _, out _), Is.False);

            Assert.That(
                RpgAreaArrivalBannerDirector.TryResolveAreaTitle("LinchaoSquareWorld", out string title, out string subtitle),
                Is.True);
            Assert.That(title, Is.EqualTo("临潮广场"));
            Assert.That(subtitle, Does.Contain("潮汐镇"));

            Assert.That(
                RpgAreaArrivalBannerDirector.TryResolveAreaTitle("OldGuardCampWalk", out string campTitle, out _),
                Is.True);
            Assert.That(campTitle, Is.EqualTo("旧守备营"));
            Assert.That(RpgAreaArrivalBannerDirector.TryResolveAreaTitle("EchoWellTrial", out string trialTitle, out _), Is.True);
            Assert.That(trialTitle, Is.EqualTo("鸣水关"));
        }

        [Test]
        public void ShowBannerAndStepAnimation_EnforcesNonBlockingUiAndCompletesLifecycle()
        {
            _director.ShowBanner("临潮广场", "潮汐镇 · 中心石阶", includeCurtain: true);

            Assert.That(_director.BannerCanvas, Is.Not.Null);
            Assert.That(_director.BannerCanvas.sortingOrder, Is.EqualTo(65));
            Assert.That(_director.BannerCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.CurrentTitle, Is.EqualTo("临潮广场"));
            Assert.That(_director.CurrentSubtitle, Is.EqualTo("潮汐镇 · 中心石阶"));
            Assert.That(_director.CurtainAlpha, Is.GreaterThan(0.5f));

            var graphics = _director.BannerCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(7));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            // Procedural textures must remain readable and have expected alpha profiles.
            Assert.That(_director.BackdropTexture.GetPixel(32, 8).a, Is.GreaterThan(0.9f));
            Assert.That(_director.BackdropTexture.GetPixel(0, 8).a, Is.LessThan(0.05f));
            Assert.That(_director.DiamondTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.DiamondTexture.GetPixel(2, 2).a, Is.EqualTo(1f));
            Assert.That(_director.DiamondTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            // Mid-hold: banner fully visible, entry curtain faded away.
            _director.StepAnimation(0.6f);
            Assert.That(_director.BannerAlpha, Is.EqualTo(1f).Within(0.01f));
            Assert.That(_director.CurtainAlpha, Is.EqualTo(0f).Within(0.001f));

            // After full duration: banner fades completely and hides canvas.
            _director.StepAnimation(3.0f);
            Assert.That(_director.IsBannerVisible, Is.False);
            Assert.That(_director.BannerCanvas.gameObject.activeSelf, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.BannerCanvas, Is.Null);
            Assert.That(_director.BackdropTexture, Is.Null);
            Assert.That(_director.DiamondTexture, Is.Null);
        }
    }
}
