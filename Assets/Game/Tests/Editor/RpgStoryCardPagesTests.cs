using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Story cards that put several lines on one card (the M15 guests, the
    /// M13 eve after the bell tower) turn through pages when together the
    /// lines would be cut off; every page reads whole in every layout and
    /// both languages, and the card's own choice waits on the last page.
    /// </summary>
    public sealed class RpgStoryCardPagesTests
    {
        private static readonly (int Width, int Height, string Name)[] Layouts =
        {
            (960, 540, "16x9"), (320, 800, "portrait"), (320, 568, "short-portrait")
        };

        [Test]
        public void TheLongestGuestsCardTurnsThroughPagesThatEachFit()
        {
            AssertPagesFit("m15-guests-longest", "m15.banquet.heading", false, true,
                M15BanquetGuests.SeatLabelKey,
                M15BanquetGuests.AwayBodyKey, "m15.banquet.guests.st01_ticket_thanks",
                M15BanquetGuests.LampsTwoKey, M15BanquetGuests.BathhouseCareHomeKey,
                M15BanquetGuests.TaoJiCoverUpKey);
        }

        [Test]
        public void TheLongestEveAfterTheBellTowerTurnsThroughPagesThatEachFit()
        {
            AssertPagesFit("m13-dock-eve-longest", "m13.dock_eve.heading", true, true,
                "m13.dock_eve.continue",
                M12BridgeTruthAftermath.YiLeiDatesTheLedgerKey, M12BridgeTruthAftermath.ShenLiGoesBackKey,
                M12BridgeTruthAftermath.JiangLetsGoKey, M12BridgeTruthAftermath.DawnKey);
        }

        [Test]
        public void SwitchingLanguageRepacksThePagesAndKeepsThePlace()
        {
            string[] keys =
            {
                M15BanquetGuests.AwayBodyKey, "m15.banquet.guests.st01_ticket_thanks",
                M15BanquetGuests.LampsTwoKey, M15BanquetGuests.BathhouseCareHomeKey,
                M15BanquetGuests.TaoJiCoverUpKey
            };
            var root = new GameObject("Story card pages language");
            string language = RpgUiLocalization.Language;
            RpgStoryChoiceCardView card = null;
            try
            {
                // Opened in Chinese, where the guests may fit on one page.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                int acted = 0;
                card = new RpgStoryChoiceCardView(root.transform, "m15.banquet.heading",
                    RpgStoryChoiceCardView.JoinBodyKeys(keys), (M15BanquetGuests.SeatLabelKey, () => acted++));
                card.Tall = true;
                card.ShowPages(card.PackBodyPages(keys), M15BanquetGuests.SeatLabelKey, () => acted++);
                Assert.That(card.PagedKeyIndex, Is.Zero);

                // Switched to English: the same lines now need pages, and the
                // page on show reads whole in every layout.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(card.PagedKeyIndex, Is.Zero, "The reader stays at the first line.");
                Assert.That(card.BodyKey, Does.StartWith(keys[0]));
                Assert.That(card.BodyKey, Is.Not.EqualTo(RpgStoryChoiceCardView.JoinBodyKeys(keys)),
                    "English turns through pages.");
                AssertFitsEveryLayout(card, "english first page");
                Assert.That(card.Choice(0).GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo(RpgUiLocalization.Get(RpgStoryChoiceCardView.NextPageLabelKey)));

                // Turn a page, then switch back: Chinese keeps the line reached.
                card.Choice(0).onClick.Invoke();
                int reached = card.PagedKeyIndex;
                Assert.That(reached, Is.GreaterThan(0));
                string reachedKey = keys[reached];
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(card.BodyKey.Split(RpgStoryChoiceCardView.BodyKeySeparator), Does.Contain(reachedKey),
                    "The page on show still holds the line the reader had reached.");
                AssertFitsEveryLayout(card, "chinese after switching back");

                // Turned to the end, the seat waits on the last page.
                for (int page = 0; page < keys.Length && acted == 0; page++)
                    card.Choice(0).onClick.Invoke();
                Assert.That(acted, Is.EqualTo(1));

                // Shown from outside, the card leaves its pages for good.
                card.ShowOutcome(M15BanquetGuests.OpeningKey, M15BanquetGuests.SeatLabelKey, () => { });
                Assert.That(card.PagedKeyIndex, Is.EqualTo(-1));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(card.BodyKey, Is.EqualTo(M15BanquetGuests.OpeningKey));
            }
            finally
            {
                card?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        private static void AssertFitsEveryLayout(RpgStoryChoiceCardView card, string context)
        {
            foreach (var (width, height, layout) in Layouts)
            {
                card.LayoutForViewportAspect((float)width / height);
                Canvas.ForceUpdateCanvases();
                Assert.That(card.Body.preferredHeight,
                    Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f), context + " " + layout);
            }
        }

        [Test]
        public void LinesThatFitTogetherStayOnOnePage()
        {
            var root = new GameObject("Story card one page");
            string language = RpgUiLocalization.Language;
            RpgStoryChoiceCardView card = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string[] keys = { M15BanquetGuests.OpeningKey, M15BanquetGuests.TaoJiKey };
                    card = new RpgStoryChoiceCardView(root.transform, "m15.banquet.heading",
                        RpgStoryChoiceCardView.JoinBodyKeys(keys), (M15BanquetGuests.SeatLabelKey, () => { }));
                    card.Tall = true;
                    Assert.That(card.PackBodyPages(keys),
                        Is.EqualTo(new[] { RpgStoryChoiceCardView.JoinBodyKeys(keys) }), lang);
                    card.Dispose();
                    card = null;
                }
            }
            finally
            {
                card?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        private static void AssertPagesFit(string stage, string headingKey, bool largePortraitCopy, bool tall,
            string lastLabelKey, params string[] keys)
        {
            var root = new GameObject("Story card pages " + stage);
            string language = RpgUiLocalization.Language;
            RpgStoryChoiceCardView card = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    int acted = 0;
                    card = new RpgStoryChoiceCardView(root.transform, headingKey,
                        RpgStoryChoiceCardView.JoinBodyKeys(keys), largePortraitCopy, (lastLabelKey, () => acted++));
                    card.Tall = tall;
                    string[] pages = card.PackBodyPages(keys);
                    // English runs long enough to need pages; Chinese may fit on one.
                    if (suffix == "en")
                        Assert.That(pages.Length, Is.GreaterThan(1), stage + ": these lines need pages in English.");
                    Assert.That(string.Join(RpgStoryChoiceCardView.BodyKeySeparator.ToString(), pages),
                        Is.EqualTo(RpgStoryChoiceCardView.JoinBodyKeys(keys)), "Every line, once, in order.");
                    card.ShowPages(pages, lastLabelKey, () => acted++);
                    for (int page = 0; page < pages.Length; page++)
                    {
                        Assert.That(card.BodyKey, Is.EqualTo(pages[page]));
                        bool last = page == pages.Length - 1;
                        foreach (var (width, height, layout) in Layouts)
                        {
                            card.LayoutForViewportAspect((float)width / height);
                            Canvas.ForceUpdateCanvases();
                            string context = stage + "-p" + (page + 1) + "-" + layout + "-" + suffix;
                            Assert.That(card.Body.preferredHeight,
                                Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                                context + ": the page reads whole.");
                            Assert.That(card.ChoiceCount, Is.EqualTo(1), context);
                            Assert.That(card.Choice(0).GetComponentInChildren<UnityEngine.UI.Text>().text,
                                Is.EqualTo(RpgUiLocalization.Get(last ? lastLabelKey
                                    : RpgStoryChoiceCardView.NextPageLabelKey)), context);
                            RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, context, width, height);
                        }
                        Assert.That(acted, Is.Zero, "Nothing happens before the last page.");
                        card.Choice(0).onClick.Invoke();
                    }
                    Assert.That(acted, Is.EqualTo(1), "The last page carries the card's own choice.");
                    card.Dispose();
                    card = null;
                }
            }
            finally
            {
                card?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }
    }
}
