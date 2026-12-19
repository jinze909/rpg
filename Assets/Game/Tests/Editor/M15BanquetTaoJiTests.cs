using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 六·ST-06: Tao Ji and Xiaoman sit together at the small
    /// banquet once ST-06 is saved and she stayed home; with the chair
    /// cover-up never made right, Xiaoman says the customers are still owed.
    /// </summary>
    public sealed class M15BanquetTaoJiTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static Dictionary<string, int> Seed(bool playedST06,
            ST06ChairResolution chair = ST06ChairResolution.TaoJiExplainsHerself,
            bool remediated = false, bool traveledFar = false, bool rollCall = true)
        {
            var values = new Dictionary<string, int>();
            ST06TaoJiHomecomingTests.SeedM07(values, taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            if (playedST06)
            {
                Assert.That(ST06TaoJiHomecomingFacts.TryRecord(
                    new ST06HomecomingRecord(chair, remediated, true, traveledFar,
                        ST06LetterStatus.NotSent, false),
                    read, write), Is.True);
            }
            if (rollCall)
            {
                Assert.That(M15FinalRollCallFacts.TryRecord(new M15FinalRollCallRecord(
                    M15RollCallReader.Protagonist,
                    M15FinalIdentityResponse.PublicTrueName,
                    M15PensionClosure.StoppedAndReconciled,
                    M15SteleInscription.AddReturnedAliveLine,
                    consentedVerifiedNamesCount: 0,
                    xiaoqiCalledByNumberSeventyTwo: false), read, write), Is.True);
            }
            return values;
        }

        [Test]
        public void TaoJiAndXiaomanSitDownOnlyAfterST06AndWhenSheStayedHome()
        {
            Assert.That(M15BanquetGuests.TaoJiSeated(null), Is.False);
            Assert.That(M15BanquetGuests.TaoJiSeated(Reader(Seed(playedST06: false))), Is.False);
            Assert.That(M15BanquetGuests.Due(Reader(Seed(playedST06: false))), Is.False,
                "No regional guests: Shen Li's question comes straight away.");
            Assert.That(M15BanquetGuests.TaoJiSeated(Reader(Seed(playedST06: true, traveledFar: true))),
                Is.False, "Gone travelling far: she is not invented at the table.");

            var home = Seed(playedST06: true);
            Assert.That(M15BanquetGuests.TaoJiSeated(Reader(home)), Is.True);
            Assert.That(M15BanquetGuests.Seated(Reader(home)), Is.True);
            Assert.That(M15BanquetGuests.Due(Reader(home)), Is.True);
            Assert.That(M15BanquetGuests.BodyKey(Reader(home)), Is.EqualTo(
                RpgStoryChoiceCardView.JoinBodyKeys(M15BanquetGuests.OpeningKey, M15BanquetGuests.TaoJiKey)));

            Assert.That(M15BanquetGuests.Due(Reader(Seed(playedST06: true, rollCall: false))), Is.False,
                "The banquet follows the roll call.");
        }

        [Test]
        public void AnUnremediatedCoverUpHasXiaomanSpeakForTheCustomers()
        {
            var coverUp = Seed(playedST06: true, chair: ST06ChairResolution.CoverUp);
            Assert.That(M15BanquetGuests.BodyKey(Reader(coverUp)), Is.EqualTo(
                RpgStoryChoiceCardView.JoinBodyKeys(M15BanquetGuests.OpeningKey, M15BanquetGuests.TaoJiCoverUpKey)));

            var madeRight = Seed(playedST06: true, chair: ST06ChairResolution.CoverUp, remediated: true);
            Assert.That(M15BanquetGuests.BodyKey(Reader(madeRight)), Is.EqualTo(
                RpgStoryChoiceCardView.JoinBodyKeys(M15BanquetGuests.OpeningKey, M15BanquetGuests.TaoJiKey)),
                "Once the two customers were told and paid back, Xiaoman brings her pastries.");
        }

        [Test]
        public void TheLongestGuestsCardFitsInBothLanguages()
        {
            var root = new GameObject("M15 banquet guests with Tao Ji");
            string language = RpgUiLocalization.Language;
            RpgStoryChoiceCardView card = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";

                    // ST-05's couple with either Tao Ji line: the longest
                    // bodies the guests card can show.
                    foreach (string taoJiKey in new[] { M15BanquetGuests.TaoJiCoverUpKey, M15BanquetGuests.TaoJiKey })
                    {
                        card = new RpgStoryChoiceCardView(root.transform, "m15.banquet.heading",
                            RpgStoryChoiceCardView.JoinBodyKeys(M15BanquetGuests.TogetherBodyKey, taoJiKey),
                            (M15BanquetGuests.SeatLabelKey, () => { }));
                        card.LayoutForViewportAspect(16f / 9f);
                        Canvas.ForceUpdateCanvases();
                        string text = card.Body.text.Replace("\n", "");
                        Assert.That(text, Does.Contain(lang == RpgUiLocalization.Chinese ? "郁禾" : "Yu He"));
                        Assert.That(text, Does.Contain(lang == RpgUiLocalization.Chinese ? "小满" : "Xiaoman"));
                        Canvas.ForceUpdateCanvases();
                        Assert.That(card.Body.preferredHeight,
                            Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                            "The guests card shows its last line (" + suffix + ", " + taoJiKey + ").");
                        if (taoJiKey == M15BanquetGuests.TaoJiCoverUpKey)
                            RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                                "m15-banquet-taoji-cover-up-" + suffix + "-960x540", 960, 540);
                        card.Dispose();
                        card = null;
                    }

                    card = new RpgStoryChoiceCardView(root.transform, "m15.banquet.heading",
                        RpgStoryChoiceCardView.JoinBodyKeys(M15BanquetGuests.OpeningKey, M15BanquetGuests.TaoJiKey),
                        (M15BanquetGuests.SeatLabelKey, () => { }));
                    card.LayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        "m15-banquet-taoji-" + suffix + "-320x800", 320, 800);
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
