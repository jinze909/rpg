using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCombatStatusIconsTests
    {
        private GameObject _host;
        private RpgCombatStatusIconsDirector _director;
        private string _previousLanguage;

        [SetUp]
        public void SetUp()
        {
            _previousLanguage = SoundwellUiLocalization.Language;
            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
            _host = new GameObject("CombatStatusIconsTestHost");
            _director = _host.AddComponent<RpgCombatStatusIconsDirector>();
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
        public void ResolveStatusStyle_MatchesSelectedLanguageWithoutMixingCopy()
        {
            RpgCombatStatusIconsDirector.ResolveStatusStyle(CombatStatusBadgeKind.GuardUp, out string enGuard, out _);
            RpgCombatStatusIconsDirector.ResolveStatusStyle(CombatStatusBadgeKind.Broken, out string enBroken, out _);
            RpgCombatStatusIconsDirector.ResolveStatusStyle(CombatStatusBadgeKind.Focus, out string enFocus, out _);
            Assert.That(enGuard, Is.EqualTo("GRD"));
            Assert.That(enBroken, Is.EqualTo("BRK"));
            Assert.That(enFocus, Is.EqualTo("FOC"));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            RpgCombatStatusIconsDirector.ResolveStatusStyle(CombatStatusBadgeKind.GuardUp, out string zhGuard, out _);
            RpgCombatStatusIconsDirector.ResolveStatusStyle(CombatStatusBadgeKind.Broken, out string zhBroken, out _);
            RpgCombatStatusIconsDirector.ResolveStatusStyle(CombatStatusBadgeKind.Focus, out string zhFocus, out _);
            Assert.That(zhGuard, Is.EqualTo("护"));
            Assert.That(zhBroken, Is.EqualTo("破"));
            Assert.That(zhFocus, Is.EqualTo("凝"));
        }

        [Test]
        public void LayoutRowWidth_ClampsForPortraitAndSanitizesNonFiniteInputs()
        {
            Assert.That(RpgCombatStatusIconsDirector.LayoutRowWidth(0, 320f), Is.EqualTo(0f));
            Assert.That(RpgCombatStatusIconsDirector.LayoutRowWidth(2, 320f), Is.EqualTo(116f));
            Assert.That(RpgCombatStatusIconsDirector.LayoutRowWidth(5, 320f), Is.EqualTo(296f));
            Assert.That(RpgCombatStatusIconsDirector.LayoutRowWidth(5, float.NaN), Is.EqualTo(296f));
        }

        [Test]
        public void AdvanceTurn_DecrementsCountersHighlightsLastTurnAndHidesWhenEmpty()
        {
            _director.SetStatus(CombatStatusBadgeKind.GuardUp, 2);
            _director.SetStatus(CombatStatusBadgeKind.Broken, 1);

            Assert.That(_director.HasStatus(CombatStatusBadgeKind.GuardUp), Is.True);
            Assert.That(_director.GetRemainingTurns(CombatStatusBadgeKind.GuardUp), Is.EqualTo(2));
            Assert.That(_director.GetRemainingTurns(CombatStatusBadgeKind.Broken), Is.EqualTo(1));

            _director.AdvanceTurn();
            Assert.That(_director.HasStatus(CombatStatusBadgeKind.Broken), Is.False);
            Assert.That(_director.GetRemainingTurns(CombatStatusBadgeKind.GuardUp), Is.EqualTo(1));
            Assert.That(_director.ActiveBadgeCount, Is.EqualTo(1));
            Assert.That(_director.IsStripVisible, Is.True);

            _director.StepBadges(0.08f);

            _director.AdvanceTurn();
            Assert.That(_director.ActiveBadgeCount, Is.EqualTo(0));
            Assert.That(_director.IsStripVisible, Is.False);
        }

        [Test]
        public void SetStatusAndStep_BuildsNonBlockingPointFilteredBadgesAndCleansUp()
        {
            _director.SetStatus(CombatStatusBadgeKind.GuardUp, 2);
            _director.SetStatus(CombatStatusBadgeKind.Focus, 3);
            _director.SetStatus(CombatStatusBadgeKind.GuardUp, 4);

            Assert.That(_director.StatusCanvas, Is.Not.Null);
            Assert.That(_director.StatusCanvas.sortingOrder, Is.EqualTo(160));
            Assert.That(_director.StatusCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.IsStripVisible, Is.True);
            Assert.That(_director.ActiveBadgeCount, Is.EqualTo(2));
            Assert.That(_director.CachedTextureCount, Is.EqualTo(RpgCombatStatusIconsDirector.MaxVisibleBadges));

            var graphics = _director.StatusCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(RpgCombatStatusIconsDirector.MaxVisibleBadges * 3));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
            }

            Texture2D guardTex = _director.GetIconTexture(CombatStatusBadgeKind.GuardUp);
            Assert.That(guardTex.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(guardTex.GetPixel(4, 4).a, Is.EqualTo(1f));
            Assert.That(guardTex.GetPixel(0, 0).a, Is.EqualTo(0f));

            SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
            _director.StepBadges(0.08f);

            _director.SetStatus(CombatStatusBadgeKind.GuardUp, 0);
            Assert.That(_director.ActiveBadgeCount, Is.EqualTo(1));

            _director.ClearStatuses();
            Assert.That(_director.IsStripVisible, Is.False);

            _director.CleanupVisuals();
            Assert.That(_director.StatusCanvas, Is.Null);
            Assert.That(_director.CachedTextureCount, Is.EqualTo(0));
        }
    }
}
