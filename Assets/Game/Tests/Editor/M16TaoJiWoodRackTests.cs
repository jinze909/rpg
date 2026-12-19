using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 二·陶霁: a freshly planed wood rack Tao Ji dropped
    /// off leans by Shen Li's workshop door, only when ST-06 was played and
    /// she stayed home.
    /// </summary>
    public sealed class M16TaoJiWoodRackTests
    {
        private const string RackZh = "门口靠着一副新刨好的木料架";
        private const string RackEn = "A new wood rack leans by the door";

        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static Dictionary<string, int> Seed(bool rescued, bool playedST06, bool traveledFar = false)
        {
            var values = new Dictionary<string, int>();
            ST06TaoJiHomecomingTests.SeedM07(values, taoJiRescued: rescued);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            if (playedST06)
            {
                Assert.That(ST06TaoJiHomecomingFacts.TryRecord(
                    new ST06HomecomingRecord(
                        ST06ChairResolution.TaoJiExplainsHerself, false,
                        true, traveledFar, ST06LetterStatus.NotSent, false),
                    read, write), Is.True);
            }
            Assert.That(M15FinalRollCallFacts.TryRecord(new M15FinalRollCallRecord(
                M15RollCallReader.Protagonist,
                M15FinalIdentityResponse.PublicTrueName,
                M15PensionClosure.StoppedAndReconciled,
                M15SteleInscription.AddReturnedAliveLine,
                consentedVerifiedNamesCount: 0,
                xiaoqiCalledByNumberSeventyTwo: false), read, write), Is.True);
            return values;
        }

        private static M16EpilogueSession Session(Dictionary<string, int> values,
            M16RespectAgencyTone tone = M16RespectAgencyTone.RespectedOthersChoices)
        {
            Assert.That(M16EpilogueSession.TryCreateFromSavedFacts(
                Reader(values), tone != M16RespectAgencyTone.ShenLiDeclinedMeeting, tone,
                out M16EpilogueSession session), Is.True);
            return session;
        }

        [Test]
        public void RackIsLeftOnlyWhenST06WasPlayedAndSheStayedHome()
        {
            Assert.That(M16EpilogueSession.EvaluateTaoJiLeftWoodRack(null), Is.False);
            Assert.That(Session(Seed(rescued: true, playedST06: true)).TaoJiLeftWoodRack, Is.True);
            Assert.That(Session(Seed(rescued: true, playedST06: false)).TaoJiLeftWoodRack, Is.False,
                "rescued but ST-06 not played: she is not assumed home");
            Assert.That(Session(Seed(rescued: false, playedST06: false)).TaoJiLeftWoodRack, Is.False);
            Assert.That(Session(Seed(rescued: true, playedST06: true, traveledFar: true)).TaoJiLeftWoodRack,
                Is.False, "gone travelling far: only her letters can speak for her");
        }

        [Test]
        public void ChineseOpenWorkshopShowsTheRackBeforeShenLiComesOut() =>
            AssertWorkshop(RpgUiLocalization.Chinese, M16RespectAgencyTone.RespectedOthersChoices,
                RackZh, "沈砾擦着手出来", "m16-taoji-wood-rack-zh");

        [Test]
        public void EnglishOpenWorkshopShowsTheRackBeforeShenLiComesOut() =>
            AssertWorkshop(RpgUiLocalization.English, M16RespectAgencyTone.RespectedOthersChoices,
                RackEn, "Shen Li comes out", "m16-taoji-wood-rack-en");

        [Test]
        public void BusyWorkshopStillShowsTheRackAtTheDoor() =>
            AssertWorkshop(RpgUiLocalization.Chinese, M16RespectAgencyTone.PartedWaysWithClosure,
                RackZh, "沈砾从工作台后抬头", null);

        [Test]
        public void WorkshopHasNoRackWithoutST06()
        {
            var root = new GameObject("M16 workshop without Tao Ji");
            string previousLanguage = RpgUiLocalization.Language;
            M16EpilogueView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = Session(Seed(rescued: true, playedST06: false));
                view = new M16EpilogueView(root.transform, session, spot => { });
                view.VisitWorkshopButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("沈砾擦着手出来"));
                Assert.That(view.Body.text, Does.Not.Contain("陶霁"));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        private static void AssertWorkshop(string language, M16RespectAgencyTone tone,
            string rack, string shenLi, string capture)
        {
            var root = new GameObject("M16 workshop with Tao Ji's rack");
            string previousLanguage = RpgUiLocalization.Language;
            M16EpilogueView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = Session(Seed(rescued: true, playedST06: true), tone);
                view = new M16EpilogueView(root.transform, session, spot => { });
                view.VisitWorkshopButton.onClick.Invoke();
                Assert.That(session.StopsVisited, Is.EqualTo(M16WalkStops.WorkshopStop));

                string text = view.Body.text;
                int rackAt = text.IndexOf(rack, StringComparison.Ordinal);
                int shenLiAt = text.IndexOf(shenLi, StringComparison.Ordinal);
                Assert.That(rackAt, Is.GreaterThan(0), text);
                Assert.That(shenLiAt, Is.GreaterThan(rackAt), text);
                Assert.That(text, Does.Not.Contain("\n\n"));

                var pager = view.Pager;
                bool found = false;
                for (int i = 0; i < 40 && !found; i++)
                {
                    pager.RevealPage();
                    if (pager.CurrentPage.Contains(language == RpgUiLocalization.Chinese ? "木料架" : "wood rack"))
                        found = true;
                    else if (pager.HasMorePages)
                        pager.Continue();
                    else
                        break;
                }
                Assert.That(found, Is.True, "the rack is read on one of the workshop pages");
                if (capture != null)
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
