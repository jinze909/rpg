using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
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
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _host = new GameObject("BattleCinematicsOverlayTestHost");
            _director = _host.AddComponent<RpgBattleCinematicsOverlayDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            SoundwellUiLocalization.SetLanguage(_previousLanguage);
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

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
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
    }
}
