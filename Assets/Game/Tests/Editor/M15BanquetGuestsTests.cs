using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // ST-05's couple at the M15 banquet: they come for the anniversary only
    // once their own story is done, arrive when the fleet comes ashore, and
    // sit down before Shen Li's question.
    public sealed class M15BanquetGuestsTests
    {
        private static Dictionary<string, int> SeedWithST05(ST05ChengAssignment? assignment)
        {
            var facts = ReturnFinaleFlowHostTests.SeedThroughM14();
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            Assert.That(ST05TwoDoorsFacts.TryRecordHome(new ST05HouseholdRecord(
                ST05BedResolution.ConvertBedToCourtyardBenches,
                ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable, false), read, write), Is.True);
            if (assignment.HasValue)
                Assert.That(ST05TwoDoorsFacts.TryRecordAssignment(assignment.Value, read, write), Is.True);
            return facts;
        }

        private static ST05TwoDoorsOutcome Outcome(Func<string, int> read)
        {
            Assert.That(ST05TwoDoorsFacts.TryRead(read, out ST05TwoDoorsOutcome? outcome), Is.True);
            Assert.That(outcome.HasValue, Is.True);
            return outcome.Value;
        }

        [Test]
        public void TheCoupleComesForTheAnniversaryOnlyOnceTheirStoryIsDone()
        {
            var none = ReturnFinaleFlowHostTests.SeedThroughM14();
            var before = new Dictionary<string, int>(none);
            Assert.That(M15BanquetGuests.TryArrive(ReturnFinaleFlowHostTests.Reader(none),
                (key, value) => none[key] = value), Is.False, "No courtyard visit, no guests.");
            Assert.That(none, Is.EquivalentTo(before));

            var unfinished = SeedWithST05(null);
            before = new Dictionary<string, int>(unfinished);
            Assert.That(M15BanquetGuests.TryArrive(ReturnFinaleFlowHostTests.Reader(unfinished),
                (key, value) => unfinished[key] = value), Is.False,
                "Cheng Wu has not made his own call yet: their story is not done.");
            Assert.That(unfinished, Is.EquivalentTo(before));
        }

        [Test]
        public void ChengWuOnHisSurveySendsTheMapAndYuHeBringsTheBread()
        {
            var facts = SeedWithST05(ST05ChengAssignment.AcceptOutsideSurvey);
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            Assert.That(M15BanquetGuests.TryArrive(read, write), Is.True);

            ST05TwoDoorsOutcome outcome = Outcome(read);
            Assert.That(outcome.OutsideWorkStarted, Is.True);
            Assert.That(outcome.Letter, Is.EqualTo(ST05LetterStatus.Delivered));
            Assert.That(outcome.ShowM15Bread, Is.True);
            Assert.That(outcome.ChengArrived, Is.False, "He is still away a year on.");
            Assert.That(outcome.ShowM15LetterInsteadOfCheng, Is.True);
            Assert.That(M15BanquetGuests.BodyKey(read), Is.EqualTo(M15BanquetGuests.AwayBodyKey));

            var arrived = new Dictionary<string, int>(facts);
            Assert.That(M15BanquetGuests.TryArrive(read, write), Is.False, "They come once.");
            Assert.That(facts, Is.EquivalentTo(arrived));
            Assert.That(M15BanquetGuests.Due(read), Is.False, "The banquet follows the roll call.");
            ReturnFinaleFlowHostTests.RecordM15KeptStele(read, write);
            Assert.That(M15BanquetGuests.Due(read), Is.True);
        }

        [Test]
        public void ChengWuWhoStayedComesWithYuHeAndHandsOverTheMap()
        {
            var facts = SeedWithST05(ST05ChengAssignment.StayLocal);
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            Assert.That(M15BanquetGuests.TryArrive(read, write), Is.True);

            ST05TwoDoorsOutcome outcome = Outcome(read);
            Assert.That(outcome.ShowM15Bread, Is.True);
            Assert.That(outcome.ShowM15HandedMap, Is.True);
            Assert.That(outcome.OutsideWorkStarted, Is.False);
            Assert.That(outcome.Letter, Is.EqualTo(ST05LetterStatus.NotSent));
            Assert.That(M15BanquetGuests.BodyKey(read), Is.EqualTo(M15BanquetGuests.TogetherBodyKey));
        }

        [Test]
        public void AfterTheRollCallIsSavedNoOneArrivesLate()
        {
            var facts = SeedWithST05(ST05ChengAssignment.StayLocal);
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            ReturnFinaleFlowHostTests.RecordM15KeptStele(read, write);
            var before = new Dictionary<string, int>(facts);
            Assert.That(M15BanquetGuests.TryArrive(read, write), Is.False);
            Assert.That(facts, Is.EquivalentTo(before));
            Assert.That(M15BanquetGuests.Due(read), Is.False, "An older save without them shows no guests.");
        }

        [Test]
        public void ComingAshoreBringsYuHeAndTheBanquetSeatsHerBeforeShenLiAsks()
        {
            var root = new GameObject("M15 banquet guests");
            var facts = SeedWithST05(ST05ChengAssignment.AcceptOutsideSurvey);
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                var homecoming = resumed.ActiveHomecomingCard;
                Assert.That(homecoming, Is.Not.Null);
                Assert.That(Outcome(read).YuheArrived, Is.False, "Offering the harbor brings no one yet.");
                ReturnFinaleFlowHostTests.ComeAshoreWithoutAsking(resumed);
                Assert.That(Outcome(read).ShowM15Bread, Is.True, "Yu He has come for the anniversary.");
                Assert.That(M15FinalRollCallFacts.HasAnyPersistedFacts(read), Is.False);
                resumed.Dispose();
                resumed = null;

                ReturnFinaleFlowHostTests.RecordM15KeptStele(read, write);
                var before = new Dictionary<string, int>(facts);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                var guests = resumed.ActiveBanquetCard;
                Assert.That(guests, Is.Not.Null, "The banquet opens with who came.");
                Assert.That(guests.Heading.text, Does.Contain("小宴"));
                Assert.That(guests.ChoiceCount, Is.EqualTo(1));
                string body = guests.Body.text.Replace("\n", "");
                Assert.That(body, Does.Contain("郁禾"));
                Assert.That(body, Does.Contain("一篮面包"));
                Assert.That(body, Does.Contain("寄来的一卷地图"));
                Assert.That(body, Does.Not.Contain("她问你"), "Shen Li's question comes next.");
                resumed.Tick(0.016f);
                Assert.That(resumed.ActiveBanquetCard, Is.SameAs(guests), "The guests wait for you to sit down.");

                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    guests.LayoutForViewportAspect(320f / 800f);
                    RpgFrameCapture.CaptureOverlayCanvasAt(guests.Canvas,
                        $"m15-banquet-guests-portrait-{(locale == RpgUiLocalization.Chinese ? "zh" : "en")}",
                        320, 800);
                }
                ReturnFinaleFlowHostTests.AssertNoClosingPunctuationStartsALine(guests.Body);
                guests.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(guests.Canvas, "m15-banquet-guests-landscape-zh", 1280, 720);
                guests.LayoutForViewportAspect(320f / 800f);
                Assert.That(facts, Is.EquivalentTo(before), "The banquet only shows who came.");

                guests.Choice(0).onClick.Invoke();
                var question = resumed.ActiveBanquetCard;
                Assert.That(question, Is.Not.Null.And.Not.SameAs(guests), "Then Shen Li sits down beside you.");
                Assert.That(question.ChoiceCount, Is.EqualTo(3));
                string asked = question.Body.text.Replace("\n", "");
                Assert.That(asked, Does.Contain("她问你"));
                Assert.That(asked, Does.Not.Contain("木箱"), "The tables were already set out.");
                question.Choice(0).onClick.Invoke();
                Assert.That(M15FinalRollCallFacts.TryReadShenFuturePlan(read, out M15ShenFuturePlan? plan), Is.True);
                Assert.That(plan, Is.EqualTo(M15ShenFuturePlan.OpenWorkshopTogether));
                question.Choice(0).onClick.Invoke();
                Assert.That(resumed.ActiveBanquetCard, Is.Null);
                Assert.That(resumed.ActiveAfternoonCard, Is.Not.Null, "After the banquet the days go on.");
            }
            finally
            {
                resumed?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
