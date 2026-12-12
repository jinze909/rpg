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
        public void HudBadgeSitsInsideTheButtonLocalizesAnimatesAndHides()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var canvasGo = new GameObject("S00 mock battle HUD", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var buttonGo = new GameObject("S00 ORK shield", typeof(RectTransform), typeof(Image), typeof(Button));
                buttonGo.transform.SetParent(canvasGo.transform, false);
                var buttonRect = (RectTransform)buttonGo.transform;
                buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
                buttonRect.sizeDelta = new Vector2(184f, 34f);
                buttonRect.anchoredPosition = new Vector2(360f, -150f);

                var badge = new S00CommandNewBadge(canvasGo.transform, "S00 shield new badge");
                Assert.That(badge.IsShown, Is.False, "No tag until its unlock turn.");
                badge.Sync(buttonRect, true, 10f);
                Assert.That(badge.IsShown, Is.True);
                Assert.That(buttonGo.transform.childCount, Is.EqualTo(0),
                    "The tag is the button's sibling on the HUD, never its child.");
                Assert.That(badge.Root.transform.parent, Is.SameAs(canvasGo.transform));
                Image background = badge.Root.GetComponent<Image>();
                Assert.That(background.raycastTarget, Is.False);
                Assert.That(badge.Label.raycastTarget, Is.False);
                Assert.That(badge.Label.text, Is.EqualTo("NEW"));
                Assert.That(badge.Label.preferredWidth, Is.LessThanOrEqualTo(badge.Label.rectTransform.rect.width + 1f));
                // A legacy Text draws nothing when its line is taller than
                // its rect (Truncate), so the caption must fit outright.
                Assert.That(badge.Label.verticalOverflow, Is.EqualTo(VerticalWrapMode.Overflow));
                Assert.That(badge.Label.horizontalOverflow, Is.EqualTo(HorizontalWrapMode.Overflow));
                Assert.That(badge.Label.preferredHeight, Is.LessThanOrEqualTo(badge.Label.rectTransform.rect.height));

                // Inside the button's right end, never over the map.
                var rect = (RectTransform)badge.Root.transform;
                float right = rect.anchoredPosition.x;
                float left = right - rect.sizeDelta.x * rect.localScale.x;
                Assert.That(right, Is.LessThanOrEqualTo(buttonRect.anchoredPosition.x + 92f));
                Assert.That(left, Is.GreaterThan(buttonRect.anchoredPosition.x + 30f),
                    "The tag stays clear of the centred caption.");
                Assert.That(rect.anchoredPosition.y, Is.EqualTo(buttonRect.anchoredPosition.y));
                Assert.That(rect.sizeDelta.y, Is.LessThan(buttonRect.sizeDelta.y));

                badge.Sync(buttonRect, true, 10.175f);
                Assert.That(rect.localScale.x, Is.GreaterThan(1.1f), "The tag pops in.");
                Color low = background.color;
                badge.Sync(buttonRect, true, 10.5f);
                Assert.That(rect.localScale.x, Is.EqualTo(1f).Within(1e-4f), "The pop settles.");
                Assert.That(background.color, Is.Not.EqualTo(low), "The tag keeps pulsing.");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                badge.RefreshLocalized(null);
                Assert.That(badge.Label.text, Is.EqualTo("新"));
                Assert.That(badge.Label.preferredWidth, Is.LessThanOrEqualTo(badge.Label.rectTransform.rect.width + 1f));

                // A portrait HUD scales the button; the tag follows it.
                buttonRect.localScale = new Vector3(2f, 2f, 1f);
                badge.Sync(buttonRect, true, 11f);
                Assert.That(rect.localScale.x, Is.EqualTo(2f).Within(1e-4f));
                Assert.That(rect.anchoredPosition.x, Is.EqualTo(buttonRect.anchoredPosition.x + 2f * 86f).Within(1e-3f));

                badge.Sync(buttonRect, false, 12f);
                Assert.That(badge.IsShown, Is.False);
                buttonGo.SetActive(false);
                badge.Sync(buttonRect, true, 13f);
                Assert.That(badge.IsShown, Is.False, "A hidden command shows no tag.");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
