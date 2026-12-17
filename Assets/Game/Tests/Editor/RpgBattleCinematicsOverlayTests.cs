using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBattleCinematicsOverlayTests
    {
        private GameObject _host;
        private RpgBattleCinematicsOverlayDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            _host = new GameObject("BattleCinematicsOverlayTestHost");
            _director = _host.AddComponent<RpgBattleCinematicsOverlayDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            RpgUiLocalization.SetLanguage(_previousLanguage);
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
        public void BattleStinger_UsesThePlayersLanguageWithoutMixingCopy()
        {
            _director.TriggerStinger(BattleStingerKind.BattleStart);
            Assert.That(_director.CurrentTitle, Is.EqualTo("BATTLE ENGAGED"));
            Assert.That(_director.CurrentSubtitle, Is.EqualTo("Ready your party"));

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            _director.TriggerStinger(BattleStingerKind.BattleStart);
            Assert.That(_director.CurrentTitle, Is.EqualTo("遭遇战"));
            Assert.That(_director.CurrentSubtitle, Is.EqualTo("迎敌戒备"));
        }

        [Test]
        public void BattlePoll_DoesNotShowStingerForAnIdleEncounterComponent()
        {
            var placeholder = new GameObject("Idle rescue encounter");
            try
            {
                var encounter = placeholder.AddComponent<OrkRoleEncounter>();
                Assert.That(encounter.IsActive, Is.False);
                var poll = typeof(RpgBattleCinematicsOverlayDirector).GetMethod("PollBattleState",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(poll, Is.Not.Null);
                poll.Invoke(_director, null);
                Assert.That(_director.IsPlayingStinger, Is.False);
                Assert.That(_director.CinematicsCanvas, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(placeholder);
            }
        }

        [Test]
        public void TriggerStingerAndStepAnimation_EnforcesNonBlockingCinematicsAndRetractsCleanly()
        {
            _director.TriggerStinger(BattleStingerKind.GuardBreak);

            Assert.That(_director.CinematicsCanvas, Is.Not.Null);
            Assert.That(_director.CinematicsCanvas.sortingOrder, Is.EqualTo(68));
            Assert.That(_director.CinematicsCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsPlayingStinger, Is.True);
            Assert.That(_director.ActiveKind, Is.EqualTo(BattleStingerKind.GuardBreak));
            Assert.That(_director.CurrentTitle, Is.EqualTo("GUARD BROKEN"));
            Assert.That(_director.CurrentSubtitle, Is.EqualTo("Press the advantage"));

            var graphics = _director.CinematicsCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.GreaterThanOrEqualTo(9));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Assert.That(_director.RibbonTexture.GetPixel(32, 8).a, Is.GreaterThan(0.9f));
            Assert.That(_director.RibbonTexture.GetPixel(0, 8).a, Is.LessThan(0.05f));

            // Hold phase: full slim letterbox height and full ribbon opacity
            _director.StepAnimation(0.32f);
            Assert.That(_director.CurrentBarHeight, Is.EqualTo(28f).Within(0.1f));
            Assert.That(_director.CurrentRibbonAlpha, Is.EqualTo(1f).Within(0.01f));

            // CancelStinger immediately clears active playback
            _director.CancelStinger();
            Assert.That(_director.IsPlayingStinger, Is.False);
            Assert.That(_director.CurrentBarHeight, Is.EqualTo(0f).Within(0.001f));
            Assert.That(_director.CurrentRibbonAlpha, Is.EqualTo(0f).Within(0.001f));
            Assert.That(_director.CinematicsCanvas.gameObject.activeSelf, Is.False);

            // Re-trigger victory stinger and verify natural completion
            _director.TriggerStinger(BattleStingerKind.Victory);
            _director.StepAnimation(1.0f);
            Assert.That(_director.IsPlayingStinger, Is.False);
            Assert.That(_director.CinematicsCanvas.gameObject.activeSelf, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.CinematicsCanvas, Is.Null);
            Assert.That(_director.RibbonTexture, Is.Null);
        }

        [Test]
        public void CombatOverlaysUseExpandFitReferenceArea()
        {
            _director.TriggerStinger(BattleStingerKind.BattleStart);
            CanvasScaler cinematicsScaler = _director.CinematicsCanvas.GetComponent<CanvasScaler>();
            Assert.That(cinematicsScaler, Is.Not.Null);
            Assert.That(cinematicsScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(cinematicsScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            Assert.That(cinematicsScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));

            var vignetteHost = new GameObject("CombatVignetteScalerTestHost");
            var popupsHost = new GameObject("FloatingPopupsScalerTestHost");
            var damageHost = new GameObject("LiveDamageNumbersScalerTestHost");
            var lowHpHost = new GameObject("LiveLowHpPulseScalerTestHost");
            RpgCombatFeedbackVignetteDirector vignette = null;
            RpgFloatingCombatPopupsDirector popups = null;
            try
            {
                vignette = vignetteHost.AddComponent<RpgCombatFeedbackVignetteDirector>();
                vignette.PresentHeroHealth(5, 1, 5);
                CanvasScaler vignetteScaler = vignetteHost.GetComponentInChildren<CanvasScaler>(true);
                Assert.That(vignetteScaler, Is.Not.Null);
                Assert.That(vignetteScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(vignetteScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(vignetteScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));

                popups = popupsHost.AddComponent<RpgFloatingCombatPopupsDirector>();
                popups.EnsureCanvasBuilt();
                CanvasScaler popupsScaler = popupsHost.GetComponentInChildren<CanvasScaler>(true);
                Assert.That(popupsScaler, Is.Not.Null);
                Assert.That(popupsScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(popupsScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(popupsScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));

                var damageNumbers = damageHost.AddComponent<RpgLiveCombatFloatingDamageNumbersOverhaul>();
                Assert.That(damageNumbers.SpawnNumber(new Vector3(1f, 2f, 0f), 28, RpgLiveCombatNumberKind.Damage), Is.True);
                CanvasScaler damageScaler = damageHost.GetComponentInChildren<CanvasScaler>(true);
                Assert.That(damageScaler, Is.Not.Null);
                Assert.That(damageScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(damageScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(damageScaler.referenceResolution, Is.EqualTo(new Vector2(1280f, 720f)));

                var lowHp = lowHpHost.AddComponent<RpgLiveLowHpEdgePulseWarningOverhaul>();
                lowHp.SetHpRatio(0.15f);
                CanvasScaler lowHpScaler = lowHpHost.GetComponentInChildren<CanvasScaler>(true);
                Assert.That(lowHpScaler, Is.Not.Null);
                Assert.That(lowHpScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(lowHpScaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(lowHpScaler.referenceResolution, Is.EqualTo(new Vector2(1280f, 720f)));
            }
            finally
            {
                if (vignette != null) vignette.CleanupVisuals();
                if (popups != null) popups.CleanupVisuals();
                UnityEngine.Object.DestroyImmediate(vignetteHost);
                UnityEngine.Object.DestroyImmediate(popupsHost);
                UnityEngine.Object.DestroyImmediate(damageHost);
                UnityEngine.Object.DestroyImmediate(lowHpHost);
                RpgLiveLowHpEdgePulseWarningOverhaul.ReleaseCachedSprites();
            }
        }
    }
}
