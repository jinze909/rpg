using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_ST04 四 / SCENE_SCRIPT_M15 五: once ashore, a player whose
    /// ST-04 ending left a road open may order the stele's stone from
    /// Zhongling, and only then do the quarry carts and Meng Hui's board
    /// appear beside the stele.
    /// </summary>
    public sealed class M15QuarryStoneTests
    {
        [Test]
        public void OnlyAnOpenRoadMakesTheQuestionPossible()
        {
            Dictionary<string, int> none = ReturnFinaleFlowHostTests.SeedThroughM14();
            Assert.That(M15QuarryStone.IsDue(ReturnFinaleFlowHostTests.Reader(none)), Is.False);
            Assert.That(M15QuarryStone.IsDue(null), Is.False);

            Dictionary<string, int> closed = Seed(ST04RoadResolution.PreserveRainWallAndCloseRoad);
            var before = new Dictionary<string, int>(closed);
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(closed);
            Assert.That(M15QuarryStone.IsDue(read), Is.False, "No stone comes down a road shut for good.");
            Assert.That(M15QuarryStone.TryOrder(read, (key, value) => closed[key] = value), Is.False);
            Assert.That(closed, Is.EquivalentTo(before));

            Dictionary<string, int> open = Seed(ST04RoadResolution.KillAdultsAndCloseWell);
            read = ReturnFinaleFlowHostTests.Reader(open);
            Action<string, int> write = (key, value) => open[key] = value;
            Assert.That(M15QuarryStone.IsDue(read), Is.True);
            Assert.That(M15QuarryStone.AcceptedKey(read), Is.EqualTo(M15QuarryStone.AcceptedShortRoadKey));
            Assert.That(M15QuarryStone.TryDeliver(read, write), Is.False, "Nothing was ordered yet.");
            Assert.That(M15QuarryStone.TryOrder(read, write), Is.True);
            Assert.That(M15QuarryStone.OrderAlreadyAccepted(read), Is.True);
            Assert.That(M15QuarryStone.TryDeliver(read, write), Is.True);
            Assert.That(M15QuarryStone.IsDue(read), Is.False, "Delivered once, never asked again.");
        }

        [Test]
        public void OrderingFromZhonglingBringsTheCartsToTheStele() => CheckHomecoming(true);

        [Test]
        public void UsingTheHarborStoneSavesNothingAndNobodyComesFromZhongling() => CheckHomecoming(false);

        private static void CheckHomecoming(bool order)
        {
            var root = new GameObject("M15 quarry stone");
            Dictionary<string, int> facts = Seed(ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad);
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            var before = new Dictionary<string, int>(facts);
            string previous = RpgUiLocalization.Language;
            M06MineCampSceneHost story = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out story), Is.True);
                story.ActiveHomecomingCard.Choice(0).onClick.Invoke();
                var card = story.ActiveHomecomingCard;
                Assert.That(card.BodyKey, Is.EqualTo(M15QuarryStone.QuestionKey));
                Assert.That(card.ChoiceCount, Is.EqualTo(2));
                Assert.That(facts, Is.EquivalentTo(before), "Being asked saves nothing.");
                CaptureInEveryLayout(card, "question");

                card.Choice(order ? 0 : 1).onClick.Invoke();
                if (order)
                {
                    card = story.ActiveHomecomingCard;
                    Assert.That(card.BodyKey, Is.EqualTo(M15QuarryStone.AcceptedLongRoadKey));
                    CaptureInEveryLayout(card, "accepted");

                    // Quitting here keeps the order; Continue picks it up.
                    story.Dispose();
                    Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                        ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out story), Is.True);
                    story.ActiveHomecomingCard.Choice(0).onClick.Invoke();
                    card = story.ActiveHomecomingCard;
                    Assert.That(card.BodyKey, Is.EqualTo(M15QuarryStone.AcceptedLongRoadKey),
                        "The order stands; the question is not asked twice.");
                    card.Choice(0).onClick.Invoke();
                }
                else
                {
                    Assert.That(facts, Is.EquivalentTo(before));
                }
                Assert.That(story.ActiveHomecomingCard.BodyKey, Is.EqualTo(M15SteleConsent.QuestionKey),
                    "The stone is settled; the list of names comes next.");
                story.ActiveHomecomingCard.Choice(1).onClick.Invoke();

                Assert.That(story.ActiveHomecomingCard, Is.Null);
                var host = story.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM15Host;
                var view = host?.ActiveView;
                Assert.That(view, Is.Not.Null, "Either answer goes on to the anniversary.");
                Assert.That(view.ShowZhonglingStone, Is.EqualTo(order));
                view.Pager.FinishAll();
                view.ProtagonistReaderButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.PublicTrueNameButton.onClick.Invoke();
                string stele = view.Pager.FullText;
                Assert.That(stele.Contains("孟茴跟在车后头，怀里抱着那块修正过的展板。"), Is.EqualTo(order));
                Assert.That(stele.Contains("钟岭采石场运抵临潮的新碑石已立妥"), Is.EqualTo(order));
            }
            finally
            {
                story?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CaptureInEveryLayout(RpgStoryChoiceCardView card, string name)
        {
            foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
            {
                RpgUiLocalization.SetLanguage(language);
                foreach (var (width, height) in new[] { (960, 540), (320, 800), (320, 568) })
                {
                    card.LayoutForViewportAspect((float)width / height);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(card.Body.preferredHeight,
                        Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 1f),
                        $"{name} {language} {width}x{height}");
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        $"m15-quarry-{name}-{(language == RpgUiLocalization.Chinese ? "zh" : "en")}-{width}x{height}",
                        width, height);
                }
            }
        }

        private static Dictionary<string, int> Seed(ST04RoadResolution resolution)
        {
            Dictionary<string, int> facts = ReturnFinaleFlowHostTests.SeedThroughM14();
            ST04BeastHandling handling = resolution == ST04RoadResolution.KillAdultsAndCloseWell
                ? ST04BeastHandling.Slain
                : resolution == ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad
                    ? ST04BeastHandling.LedBackToOldHabitat
                    : ST04BeastHandling.ContainedAwayFromClosedRoad;
            Assert.That(ST04EchoValleyFacts.TryRecord(new ST04EchoValleyRecord(
                ST04ValleyEntry.EnterQuietly, ST04ChamberEntry.ClearGuardBeast,
                handling, resolution,
                rescuedSurveyors: 2, echoRulesVerified: true, companionsMarked: true, drainOpened: true,
                longRoadFunded: resolution == ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad,
                alternativeWorksiteReady: resolution == ST04RoadResolution.PreserveRainWallAndCloseRoad),
                ReturnFinaleFlowHostTests.Reader(facts), (key, value) => facts[key] = value), Is.True);
            return facts;
        }
    }
}
