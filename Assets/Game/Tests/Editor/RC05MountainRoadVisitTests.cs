using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Short-portrait (320x568) touch-target checks for RC-05's mountain-road
    /// salt landing choice cards.
    /// </summary>
    public sealed class RC05MountainRoadVisitTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("RC05 mountain road tests");

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void SaltLandingAndCountCardsKeep44PxTargetsInShortPortrait()
        {
            var values = new Dictionary<string, int>();
            RC05ThirdSquadViewHostTests.SeedM08RosterCasesAvailable(values);
            string stop = RC05MountainRoadVisit.SaltLandingStop;
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                using (var visit = new RC05MountainRoadVisit(
                    root.transform,
                    key => values.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => values[key] = value,
                    () => true,
                    () => stop,
                    () => true))
                {
                    visit.Open(RC05MountainRoadVisit.SaltLandingStop);
                    RpgStoryChoiceCardView idleCard = visit.ActiveCard;
                    Assert.That(idleCard, Is.Not.Null);
                    Assert.That(idleCard.BodyKey, Is.EqualTo(RC05MountainRoadVisit.LandingIdleKey));
                    AssertShortPortraitChoices(idleCard, "rc05-salt-idle", 1);
                    idleCard.Choice(0).onClick.Invoke();
                    Assert.That(visit.ActiveCard, Is.Null);

                    stop = RC05MountainRoadVisit.HillPathStop;
                    visit.Open(RC05MountainRoadVisit.HillPathStop);
                    RC05ThirdSquadView view = visit.ActiveView;
                    Assert.That(view, Is.Not.Null);
                    ReadThenChoose(view, view.ObserveRollCallButton);
                    ReadThenChoose(view, view.DeliverSaltGrainButton);
                    Assert.That(visit.CarryingSalt, Is.True);

                    stop = RC05MountainRoadVisit.SaltLandingStop;
                    visit.Open(RC05MountainRoadVisit.SaltLandingStop);
                    RpgStoryChoiceCardView card = visit.ActiveCard;
                    Assert.That(card, Is.Not.Null);
                    Assert.That(card.BodyKey, Is.EqualTo(RC05MountainRoadVisit.LandingWaitingKey));
                    AssertShortPortraitChoices(card, "rc05-salt-boat", 2);

                    card.Choice(0).onClick.Invoke();
                    Assert.That(visit.SaltDelivered, Is.True);
                    Assert.That(card.BodyKey, Is.EqualTo(RC05MountainRoadVisit.LandingCountKey));
                    card.LayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(((RectTransform)card.Choice(0).transform).rect.height,
                        Is.EqualTo(72f).Within(0.01f),
                        "Settling the two-choice landing card keeps its prior one-choice layout.");
                    card.Choice(0).onClick.Invoke();
                    Assert.That(visit.ActiveCard, Is.Null);

                    visit.Open(RC05MountainRoadVisit.SaltLandingStop);
                    RpgStoryChoiceCardView goneCard = visit.ActiveCard;
                    Assert.That(goneCard, Is.Not.Null);
                    Assert.That(goneCard.BodyKey, Is.EqualTo(RC05MountainRoadVisit.LandingGoneKey));
                    AssertShortPortraitChoices(goneCard, "rc05-salt-gone", 1);
                    goneCard.Choice(0).onClick.Invoke();
                    Assert.That(visit.ActiveCard, Is.Null);
                }
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = previousTyping;
            }
        }

        private static void ReadThenChoose(RC05ThirdSquadView view, Button choice)
        {
            view.Pager.FinishAll();
            Assert.That(choice.isActiveAndEnabled && choice.IsInteractable(), Is.True, choice.name);
            choice.onClick.Invoke();
        }

        private static void AssertShortPortraitChoices(RpgStoryChoiceCardView card, string stage, int choiceCount)
        {
            const float portraitAspect = 320f / 568f;
            float pixelsPerUnit = 568f / RpgUiTheme.LogicalCanvasSize(portraitAspect).y;
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    card.LayoutForViewportAspect(portraitAspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(card.Body.preferredHeight,
                        Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                        $"{stage} ({lang}) portrait body must fit.");
                    float previousBottom = float.PositiveInfinity;
                    for (int i = 0; i < choiceCount; i++)
                    {
                        Button choice = card.Choice(i);
                        Assert.That(choice.gameObject.activeInHierarchy && choice.IsInteractable(), Is.True,
                            $"{stage} ({lang}) choice {i} must be active and interactable.");
                        var rect = (RectTransform)choice.transform;
                        Assert.That(rect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                            $"{stage} ({lang}) choice {i} must meet the 44px portrait target floor.");
                        float top = rect.anchoredPosition.y + rect.rect.height * 0.5f;
                        Assert.That(top, Is.LessThan(previousBottom),
                            $"{stage} ({lang}) choice targets must not overlap.");
                        previousBottom = rect.anchoredPosition.y - rect.rect.height * 0.5f;
                        Text label = choice.GetComponentInChildren<Text>();
                        Assert.That(label, Is.Not.Null);
                        Assert.That(label.text, Is.Not.Empty);
                        Assert.That(label.preferredHeight,
                            Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                            $"{stage} ({lang}) choice {i} label must fit inside its button.");
                    }
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, $"{stage}-{suffix}-320x568", 320, 568);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                card.LayoutForViewportAspect(16f / 9f);
            }
        }
    }
}
