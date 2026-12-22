using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_ST01 三·M15 and M15 六: while you are still in touch with
    /// Liu Ling after the second meeting, her ticket arrives for the
    /// anniversary and is handed to you at the small banquet, worded by how
    /// the first meeting went. The guests card grows to fit every guest.
    /// </summary>
    public sealed class M15BanquetTicketTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static Dictionary<string, int> Seed(ST01DepartureChoice? departure, ST01TheaterChoice theater)
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            if (departure.HasValue)
                Assert.That(ST01RegionalStoryFacts.TryRecordDeparture(departure.Value, read, write), Is.True);
            Assert.That(ST01RegionalStoryFacts.TryRecordTheater(theater, read, write), Is.True);
            return values;
        }

        private static void RecordRollCall(Dictionary<string, int> values)
        {
            Assert.That(M15FinalRollCallFacts.TryRecord(new M15FinalRollCallRecord(
                M15RollCallReader.Protagonist,
                M15FinalIdentityResponse.PublicTrueName,
                M15PensionClosure.StoppedAndReconciled,
                M15SteleInscription.AddReturnedAliveLine,
                consentedVerifiedNamesCount: 0,
                xiaoqiCalledByNumberSeventyTwo: false), Reader(values), (k, v) => values[k] = v), Is.True);
        }

        [Test]
        public void TheTicketArrivesOnceAndIsWordedByTheFirstMeeting()
        {
            var welcome = Seed(ST01DepartureChoice.TalkTogether, ST01TheaterChoice.RewritePlayWithFundingRisk);
            Func<string, int> read = Reader(welcome);
            Action<string, int> write = (k, v) => welcome[k] = v;
            Assert.That(M15BanquetGuests.LiuLingTicketArrived(read), Is.False);
            Assert.That(M15BanquetGuests.TryArrive(read, write), Is.True);
            Assert.That(ST01RegionalStoryFacts.TryRead(read, out ST01RegionalOutcome outcome), Is.True);
            Assert.That(outcome.Ticket, Is.EqualTo(ST01TicketStatus.Delivered));
            Assert.That(M15BanquetGuests.LiuLingTicketArrived(read), Is.True);
            Assert.That(M15BanquetGuests.TicketKey(read), Is.EqualTo(M15BanquetGuests.TicketKeyWelcome));
            var arrived = new Dictionary<string, int>(welcome);
            Assert.That(M15BanquetGuests.TryArrive(read, write), Is.False, "It comes once.");
            Assert.That(welcome, Is.EquivalentTo(arrived));

            Assert.That(M15BanquetGuests.Due(read), Is.False, "The banquet follows the roll call.");
            RecordRollCall(welcome);
            Assert.That(M15BanquetGuests.Due(read), Is.True);
            Assert.That(M15BanquetGuests.BodyKey(read), Is.EqualTo(RpgStoryChoiceCardView.JoinBodyKeys(
                M15BanquetGuests.OpeningKey, M15BanquetGuests.TicketKeyWelcome)));

            var thanks = Seed(ST01DepartureChoice.StagedAbduction, ST01TheaterChoice.KeepContractAndHearResidents);
            Assert.That(M15BanquetGuests.TryArrive(Reader(thanks), (k, v) => thanks[k] = v), Is.True);
            Assert.That(M15BanquetGuests.TicketKey(Reader(thanks)), Is.EqualTo(M15BanquetGuests.TicketKeyThanks));

            var theaterOnly = Seed(null, ST01TheaterChoice.RewritePlayWithFundingRisk);
            Assert.That(M15BanquetGuests.TryArrive(Reader(theaterOnly), (k, v) => theaterOnly[k] = v), Is.True);
            Assert.That(M15BanquetGuests.TicketKey(Reader(theaterOnly)), Is.EqualTo(M15BanquetGuests.TicketKeyGeneral));
        }

        [Test]
        public void NoTicketAfterTheBoycottOrOnceTheRollCallIsSaved()
        {
            var boycott = Seed(ST01DepartureChoice.TalkTogether, ST01TheaterChoice.PublicBoycott);
            var before = new Dictionary<string, int>(boycott);
            Assert.That(M15BanquetGuests.TryArrive(Reader(boycott), (k, v) => boycott[k] = v), Is.False);
            Assert.That(boycott, Is.EquivalentTo(before));
            Assert.That(M15BanquetGuests.LiuLingTicketArrived(Reader(boycott)), Is.False);
            Assert.That(M15BanquetGuests.LiuLingOnlyOnThePlaybill(Reader(boycott)), Is.True);
            RecordRollCall(boycott);
            Assert.That(M15BanquetGuests.Due(Reader(boycott)), Is.True,
                "The playbill alone still brings the guests' card.");
            Assert.That(M15BanquetGuests.BodyKey(Reader(boycott)), Is.EqualTo(RpgStoryChoiceCardView.JoinBodyKeys(
                M15BanquetGuests.OpeningKey, M15BanquetGuests.PlaybillKey)),
                "No ticket and no reconciliation, only the public playbill.");

            var late = Seed(ST01DepartureChoice.TalkTogether, ST01TheaterChoice.RewritePlayWithFundingRisk);
            RecordRollCall(late);
            before = new Dictionary<string, int>(late);
            Assert.That(M15BanquetGuests.TryArrive(Reader(late), (k, v) => late[k] = v), Is.False);
            Assert.That(late, Is.EquivalentTo(before), "Nothing arrives after the roll call is saved.");
        }

        [Test]
        public void TheLanternsAndTheBathhouseSignFollowTheirSettledStories()
        {
            var none = new Dictionary<string, int>();
            Assert.That(M15BanquetGuests.LampsKey(Reader(none)), Is.Null);
            Assert.That(M15BanquetGuests.BathhouseKey(Reader(none)), Is.Null);

            foreach (ST02BidMode mode in new[] { ST02BidMode.JointBidWithWrittenTerms, ST02BidMode.IndependentWithSubcontract })
            {
                var values = new Dictionary<string, int>();
                Assert.That(ST02RiverLanternsFacts.TryRecord(new ST02RiverLanternsRecord(
                    ST02InspectionFlags.All, true, true, ST02TrialDisclosure.PublishToBoth, mode,
                    ST02LockRescueMethod.BraceHullStressPoint), Reader(values), (k, v) => values[k] = v), Is.True);
                Assert.That(M15BanquetGuests.LampsKey(Reader(values)), Is.EqualTo(
                    mode == ST02BidMode.JointBidWithWrittenTerms
                        ? M15BanquetGuests.LampsJointKey : M15BanquetGuests.LampsTwoKey));
                Assert.That(M15BanquetGuests.Seated(Reader(values)), Is.True);
                RecordRollCall(values);
                Assert.That(M15BanquetGuests.Due(Reader(values)), Is.True);
                Assert.That(M15BanquetGuests.BodyKey(Reader(values)), Is.EqualTo(RpgStoryChoiceCardView.JoinBodyKeys(
                    M15BanquetGuests.OpeningKey, M15BanquetGuests.LampsKey(Reader(values)))));
            }

            var expected = new Dictionary<ST03BathhouseChoice, string>
            {
                { ST03BathhouseChoice.ReopenWithSubsidizedHours, M15BanquetGuests.BathhouseSignKey },
                { ST03BathhouseChoice.ElderRunLaundryBackroom, M15BanquetGuests.BathhouseBackroomKey },
                { ST03BathhouseChoice.SellAndRelocateToCareHome, M15BanquetGuests.BathhouseCareHomeKey },
            };
            foreach (var pair in expected)
            {
                var values = new Dictionary<string, int>();
                Assert.That(ST03BathhouseFacts.TryRecord(new ST03BathhouseRecord(pair.Key, true, true, true, true),
                    Reader(values), (k, v) => values[k] = v), Is.True);
                Assert.That(M15BanquetGuests.BathhouseKey(Reader(values)), Is.EqualTo(pair.Value),
                    "A sold bathhouse puts no new sign up; the word is about the care home.");
            }
        }

        [Test]
        public void TheTallGuestsCardFitsEveryGuestInBothLanguagesAndOrientations()
        {
            var root = new GameObject("M15 banquet guests, all of them");
            string language = RpgUiLocalization.Language;
            RpgStoryChoiceCardView card = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    foreach (bool portrait in new[] { false, true })
                    {
                        card = new RpgStoryChoiceCardView(root.transform, "m15.banquet.heading",
                            RpgStoryChoiceCardView.JoinBodyKeys(M15BanquetGuests.TogetherBodyKey,
                                M15BanquetGuests.TicketKeyThanks, M15BanquetGuests.LampsTwoKey,
                                M15BanquetGuests.BathhouseSignKey, M15BanquetGuests.TaoJiCoverUpKey),
                            (M15BanquetGuests.SeatLabelKey, () => { }));
                        card.Tall = true;
                        card.LayoutForViewportAspect(portrait ? 320f / 800f : 16f / 9f);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(card.Body.preferredHeight,
                            Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                            "Every guest's line shows (" + suffix + (portrait ? ", portrait" : "") + ").");
                        if (portrait)
                            RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                                "m15-banquet-all-guests-" + suffix + "-320x800", 320, 800);
                        else
                            RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                                "m15-banquet-all-guests-" + suffix + "-960x540", 960, 540);
                        card.Dispose();
                        card = null;
                    }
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
