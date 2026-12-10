using NUnit.Framework;
using Rpg.Runtime;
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
            _previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            _host = new GameObject("BattleTurnIndicatorTestHost");
            _director = _host.AddComponent<RpgBattleTurnIndicatorDirector>();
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
        public void ResolveLivePhase_DistinguishesActualChoosersFromAnimations()
        {
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(false, false, false), Is.EqualTo(BattleTurnPhase.Hidden));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(false, true, false), Is.EqualTo(BattleTurnPhase.PlayerPhase));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(true, false, false), Is.EqualTo(BattleTurnPhase.EnemyPhase));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(false, true, true), Is.EqualTo(BattleTurnPhase.GuardBreakPhase));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveLivePhase(true, false, true), Is.EqualTo(BattleTurnPhase.EnemyPhase));
        }

        [Test]
        public void ResolveChoosingEnemyIndex_FindsNonFirstChoosingEnemyAndHandlesNullOrIdle()
        {
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveChoosingEnemyIndex((bool[])null), Is.EqualTo(-1));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveChoosingEnemyIndex(new bool[0]), Is.EqualTo(-1));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveChoosingEnemyIndex(new[] { false, false, false }), Is.EqualTo(-1));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveChoosingEnemyIndex(new[] { false, true, false }), Is.EqualTo(1));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveChoosingEnemyIndex(new[] { false, false, true }), Is.EqualTo(2));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveChoosingEnemyIndex(new[] { true, true, false }), Is.EqualTo(0));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveChoosingEnemyIndex((OrkPartyBridge)null), Is.EqualTo(-1));
        }

        [Test]
        public void ResolveEnemyPhaseLabel_IdentifiesIndividualEnemyOnlyInMultiEnemyBattles()
        {
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(0, 1), Is.Null);
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(-1, 3), Is.Null);
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(3, 3), Is.Null);

            Assert.That(RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(0, 3), Is.EqualTo("ENEMY 1/3"));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(1, 3), Is.EqualTo("ENEMY 2/3"));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(2, 3), Is.EqualTo("ENEMY 3/3"));

            _director.SetPhase(BattleTurnPhase.EnemyPhase,
                RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(1, 3));
            Assert.That(_director.CurrentPhase, Is.EqualTo(BattleTurnPhase.EnemyPhase));
            Assert.That(_director.CurrentLabel, Is.EqualTo("ENEMY 2/3"));

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(0, 1), Is.Null);
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(1, 3), Is.EqualTo("敌方行动 · 2/3"));
            Assert.That(RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(2, 3), Is.EqualTo("敌方行动 · 3/3"));

            _director.SetPhase(BattleTurnPhase.EnemyPhase,
                RpgBattleTurnIndicatorDirector.ResolveEnemyPhaseLabel(2, 3));
            Assert.That(_director.CurrentLabel, Is.EqualTo("敌方行动 · 3/3"));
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

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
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

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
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
