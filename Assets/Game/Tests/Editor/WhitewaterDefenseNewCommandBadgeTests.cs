using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class WhitewaterDefenseNewCommandBadgeTests
    {
        [Test]
        public void NewCommandBadgeAppearsOnlyOnUnlockTurnForShieldAndSteady()
        {
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.ShouldShowNewCommandBadge(0, 0), Is.False,
                "Attack is available from turn 1 and never wears a NEW badge.");
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.ShouldShowNewCommandBadge(0, 1), Is.False,
                "Shield badge stays hidden before its unlock turn.");
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.ShouldShowNewCommandBadge(1, 1), Is.True,
                "Shield badge shows on T2 (index 1).");
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.ShouldShowNewCommandBadge(2, 1), Is.False,
                "Shield badge clears on T3.");
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.ShouldShowNewCommandBadge(2, 3), Is.False,
                "Steady badge stays hidden before T4.");
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.ShouldShowNewCommandBadge(3, 3), Is.True,
                "Steady badge shows on T4 (index 3).");
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.ShouldShowNewCommandBadge(4, 3), Is.False,
                "Steady badge clears on T5.");
        }

        [Test]
        public void NewCommandBadgePopAndPulseCurvesStayBounded()
        {
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.EvaluateNewBadgeScale(float.NaN), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.EvaluateNewBadgeScale(-0.1f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.EvaluateNewBadgeScale(0.175f), Is.GreaterThan(1.1f),
                "Entry pop swells noticeably at mid-duration.");
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.EvaluateNewBadgeScale(0.35f), Is.EqualTo(1f).Within(1e-4f),
                "Entry pop settles cleanly back to 1.0.");
            Assert.That(WhitewaterBridgeDefenseJuiceDirector.EvaluateNewBadgeScale(2.0f), Is.EqualTo(1f).Within(1e-4f));

            Assert.That(WhitewaterBridgeDefenseJuiceDirector.EvaluateNewBadgePulse(float.NaN), Is.EqualTo(0f));
            float minPulse = float.PositiveInfinity;
            float maxPulse = float.NegativeInfinity;
            for (int i = 0; i <= 20; i++)
            {
                float pulse = WhitewaterBridgeDefenseJuiceDirector.EvaluateNewBadgePulse(i * 0.05f);
                Assert.That(pulse, Is.InRange(0f, 1f));
                minPulse = Mathf.Min(minPulse, pulse);
                maxPulse = Mathf.Max(maxPulse, pulse);
            }
            Assert.That(maxPulse - minPulse, Is.GreaterThan(0.8f),
                "Active badge pulse should visibly oscillate over time.");
        }

        [Test]
        public void OverlayBadgeLocalizesAnimatesAndCleansUpWithoutTouchingButtonHierarchy()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var directorGo = new GameObject("S00 juice director badge test");
            var buttonCanvasGo = new GameObject("S00 mock button canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var director = directorGo.AddComponent<WhitewaterBridgeDefenseJuiceDirector>();
                var canvas = buttonCanvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var buttonGo = new GameObject("S00 ORK shield", typeof(RectTransform), typeof(Image), typeof(Button));
                buttonGo.transform.SetParent(buttonCanvasGo.transform, false);
                var buttonRect = (RectTransform)buttonGo.transform;
                buttonRect.sizeDelta = new Vector2(184f, 34f);

                director.SyncNewCommandBadgeForTest(0, buttonRect, true, 10f);
                Assert.That(director.ActiveNewCommandBadgeCount, Is.EqualTo(1));
                Assert.That(buttonGo.transform.childCount, Is.EqualTo(0),
                    "Badge must live on the juice overlay, never mutating the HUD button hierarchy.");

                Transform badgeTransform = directorGo.GetComponentsInChildren<Transform>(true)
                    .Single(t => t.name == "S00 shield new badge");
                Image badgeBg = badgeTransform.GetComponent<Image>();
                Text badgeLabel = badgeTransform.GetComponentInChildren<Text>(true);
                Assert.That(badgeBg, Is.Not.Null);
                Assert.That(badgeLabel, Is.Not.Null);
                Assert.That(badgeBg.raycastTarget, Is.False);
                Assert.That(badgeLabel.raycastTarget, Is.False);
                Assert.That(badgeLabel.text, Is.EqualTo("NEW"));
                Assert.That(badgeLabel.preferredWidth, Is.LessThanOrEqualTo(badgeLabel.rectTransform.rect.size.x + 1f));
                Assert.That(badgeLabel.preferredHeight, Is.LessThanOrEqualTo(badgeLabel.rectTransform.rect.size.y + 1f));

                director.SyncNewCommandBadgeForTest(0, buttonRect, true, 10.175f);
                Assert.That(badgeTransform.localScale.x, Is.GreaterThan(1.1f),
                    "Badge should swell during its entry pop.");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.SyncNewCommandBadgeForTest(0, buttonRect, true, 10.5f);
                Assert.That(badgeLabel.text, Is.EqualTo("新"));
                Assert.That(badgeTransform.localScale.x, Is.EqualTo(1f).Within(1e-4f),
                    "Badge should settle back to 1.0 after the entry pop.");
                Assert.That(badgeLabel.preferredWidth, Is.LessThanOrEqualTo(badgeLabel.rectTransform.rect.size.x + 1f));
                Assert.That(badgeLabel.preferredHeight, Is.LessThanOrEqualTo(badgeLabel.rectTransform.rect.size.y + 1f));

                director.SyncNewCommandBadgeForTest(0, buttonRect, false, 11f);
                Assert.That(director.ActiveNewCommandBadgeCount, Is.EqualTo(0));
                Assert.That(badgeTransform.gameObject.activeSelf, Is.False);
                Assert.That(badgeTransform.localScale, Is.EqualTo(Vector3.one));

                director.SyncNewCommandBadgeForTest(1, buttonRect, true, 12f);
                Assert.That(director.ActiveNewCommandBadgeCount, Is.EqualTo(1));
                director.CleanupVisuals();
                Assert.That(director.ActiveNewCommandBadgeCount, Is.EqualTo(0));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(buttonCanvasGo);
                Object.DestroyImmediate(directorGo);
            }
        }
    }
}
