using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBattleTurnIndicatorTests
    {
        private GameObject _host;
        private RpgBattleTurnIndicatorDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _host = new GameObject("BattleTurnIndicatorTestHost");
            _director = _host.AddComponent<RpgBattleTurnIndicatorDirector>();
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
        public void ResolveLivePhase_DistinguishesActualChoosersFromAnimations()
        {
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(false, false, false), Is.EqualTo(BattleTurnPhase.Hidden));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(false, true, false), Is.EqualTo(BattleTurnPhase.PlayerPhase));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(true, false, false), Is.EqualTo(BattleTurnPhase.EnemyPhase));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(false, true, true), Is.EqualTo(BattleTurnPhase.GuardBreakPhase));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(true, false, true), Is.EqualTo(BattleTurnPhase.EnemyPhase));
        }

        [Test]
        public void ResolvePhaseStyle_MatchesSelectedLanguageWithoutMixingCopy()
        {
            RpgBattleTurnIndicatorDirector.ResolvePhaseStyle(BattleTurnPhase.PlayerPhase, out string enPlayer, out _);
            RpgBattleTurnIndicatorDirector.ResolvePhaseStyle(BattleTurnPhase.EnemyPhase, out string enEnemy, out _);
            RpgBattleTurnIndicatorDirector.ResolvePhaseStyle(BattleTurnPhase.GuardBreakPhase, out string enBreak, out _);
            Assert.That(enPlayer, Is.EqualTo("PLAYER PHASE"));
            Assert.That(enEnemy, Is.EqualTo("ENEMY PHASE"));
            Assert.That(enBreak, Is.EqualTo("GUARD BREAK"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            RpgBattleTurnIndicatorDirector.ResolvePhaseStyle(BattleTurnPhase.PlayerPhase, out string zhPlayer, out _);
            RpgBattleTurnIndicatorDirector.ResolvePhaseStyle(BattleTurnPhase.EnemyPhase, out string zhEnemy, out _);
            RpgBattleTurnIndicatorDirector.ResolvePhaseStyle(BattleTurnPhase.GuardBreakPhase, out string zhBreak, out _);
            Assert.That(zhPlayer, Is.EqualTo("我方行动"));
            Assert.That(zhEnemy, Is.EqualTo("敌方行动"));
            Assert.That(zhBreak, Is.EqualTo("破绽追击"));
        }

        [Test]
        public void LayoutBadgeWidth_ClampsCleanlyForPortraitAndSanitizesNonFiniteInputs()
        {
            Assert.That(RpgBattleTurnIndicatorDirector.LayoutBadgeWidth(320f), Is.EqualTo(224f));
            Assert.That(RpgBattleTurnIndicatorDirector.LayoutBadgeWidth(200f), Is.EqualTo(152f));
            Assert.That(RpgBattleTurnIndicatorDirector.LayoutBadgeWidth(120f), Is.EqualTo(140f));
            Assert.That(RpgBattleTurnIndicatorDirector.LayoutBadgeWidth(float.NaN), Is.EqualTo(224f));
            Assert.That(RpgBattleTurnIndicatorDirector.LayoutBadgeWidth(float.PositiveInfinity), Is.EqualTo(224f));
        }

        [Test]
        public void RefreshLiveBattleState_AutoActivatesPlayerPhaseRefreshesLanguageAndHidesWhenBattleEnds()
        {
            _director.RefreshLiveBattleState(battleActive: false);
            Assert.That(_director.IsIndicatorVisible, Is.False);
            Assert.That(_director.CurrentPhase, Is.EqualTo(BattleTurnPhase.Hidden));

            _director.RefreshLiveBattleState(battleActive: true);
            Assert.That(_director.IsIndicatorVisible, Is.True);
            Assert.That(_director.CurrentPhase, Is.EqualTo(BattleTurnPhase.PlayerPhase));
            Assert.That(_director.CurrentLabel, Is.EqualTo("PLAYER PHASE"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.RefreshLiveBattleState(battleActive: true);
            Assert.That(_director.CurrentPhase, Is.EqualTo(BattleTurnPhase.PlayerPhase));
            Assert.That(_director.CurrentLabel, Is.EqualTo("我方行动"));

            _director.SetPhase(BattleTurnPhase.EnemyPhase, "敌阵压境");
            _director.RefreshLiveBattleState(battleActive: true);
            Assert.That(_director.CurrentPhase, Is.EqualTo(BattleTurnPhase.EnemyPhase));
            Assert.That(_director.CurrentLabel, Is.EqualTo("敌阵压境"));

            _director.RefreshLiveBattleState(battleActive: false);
            Assert.That(_director.IsIndicatorVisible, Is.False);
            Assert.That(_director.CurrentPhase, Is.EqualTo(BattleTurnPhase.Hidden));
        }

        [Test]
        public void SetPhaseAndStep_BuildsNonBlockingPointFilteredRibbonAndCleansUp()
        {
            _director.SetPhase(BattleTurnPhase.GuardBreakPhase);

            Assert.That(_director.IndicatorCanvas, Is.Not.Null);
            Assert.That(_director.IndicatorCanvas.sortingOrder, Is.EqualTo(165));
            Assert.That(_director.IndicatorCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsIndicatorVisible, Is.True);
            Assert.That(_director.CurrentPhase, Is.EqualTo(BattleTurnPhase.GuardBreakPhase));
            Assert.That(_director.CurrentLabel, Is.EqualTo("GUARD BREAK"));

            var graphics = _director.IndicatorCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(5));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Assert.That(_director.CrestTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.CrestTexture.GetPixel(4, 4).a, Is.EqualTo(1f));
            Assert.That(_director.CrestTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            Assert.That(_director.TrimTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.TrimTexture.GetPixel(8, 1).a, Is.EqualTo(1f));

            for (int step = 0; step < 10; step++)
            {
                _director.StepIndicator(0.08f);
            }

            _director.HideIndicator();
            Assert.That(_director.IsIndicatorVisible, Is.False);
            Assert.That(_director.CurrentPhase, Is.EqualTo(BattleTurnPhase.Hidden));

            _director.CleanupVisuals();
            Assert.That(_director.IndicatorCanvas, Is.Null);
            Assert.That(_director.CrestTexture, Is.Null);
            Assert.That(_director.TrimTexture, Is.Null);
        }
    }
}
