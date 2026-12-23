using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Short-portrait (320x568) touch-target checks for M15 banquet cards
    /// (guests + Shen Li's three-choice question) and M16's two-choice afternoon card.
    /// </summary>
    public sealed class M15BanquetAndAfternoonPortraitTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("M15 banquet and M16 afternoon portrait tests");

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void BanquetGuestsAndQuestionCardsKeep44PxTargetsInShortPortrait()
        {
            var facts = ReturnFinaleFlowHostTests.SeedThroughM14();
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            Assert.That(ST03BathhouseFacts.TryRecord(new ST03BathhouseRecord(
                ST03BathhouseChoice.SellAndRelocateToCareHome, true, true, true, true), read, write), Is.True);
            ReturnFinaleFlowHostTests.RecordM15KeptStele(read, write);

            M06MineCampSceneHost host = null;
            try
            {
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out host), Is.True);
                RpgStoryChoiceCardView guests = host.ActiveBanquetCard;
                Assert.That(guests, Is.Not.Null);
                AssertShortPortraitChoices(guests, "m15-banquet-guests", 1);

                guests.Choice(0).onClick.Invoke();
                RpgStoryChoiceCardView question = host.ActiveBanquetCard;
                Assert.That(question, Is.Not.Null.And.Not.SameAs(guests));
                AssertShortPortraitChoices(question, "m15-banquet-question", 3);
            }
            finally
            {
                host?.Dispose();
            }
        }

        [Test]
        public void AfternoonChoiceCardKeeps44PxTargetsInShortPortrait()
        {
            var facts = ReturnFinaleFlowHostTests.SeedThroughBanquet(M15ShenFuturePlan.OpenWorkshopTogether);
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;

            M06MineCampSceneHost host = null;
            try
            {
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out host), Is.True);
                RpgStoryChoiceCardView afternoon = host.ActiveAfternoonCard;
                Assert.That(afternoon, Is.Not.Null);
                AssertShortPortraitChoices(afternoon, "m16-afternoon-card", 2);
            }
            finally
            {
                host?.Dispose();
            }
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
                    Assert.That(card.ChoiceCount, Is.EqualTo(choiceCount),
                        $"{stage} ({lang}) choice count.");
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
