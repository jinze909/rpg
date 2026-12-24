using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M13 三·推进确认: as the boats leave the yard, A Yuan goes
    /// back to the helm humming (he holds no post tonight), and Xiaoqi
    /// tightens the hand pump's last screw while Shen Li swaps his wrench.
    /// Each line only when it is true of this crossing.
    /// </summary>
    public sealed class M13CastOffTests
    {
        [Test]
        public void AYuanHumsAndXiaoqiTightensTheLastScrewWhenTheyAreHere()
        {
            var values = M13DepartureRiskHostTests.CompanionFacts(1, 1, 1, (int)M09RuiyaOutcome.Rescued);
            M14FinalPassageTests.SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);
            string keys = M14StraitArrival.CastOffBodyKeys(Reader(values));
            Assert.That(keys, Is.EqualTo(RpgStoryChoiceCardView.JoinBodyKeys(
                M14StraitArrival.AyuanHumsKey, M14StraitArrival.XiaoqiPumpKey,
                M14StraitArrival.XiaoqiNamesHimselfKey, M14StraitArrival.XiaoqiSaysTheNameKey)));

            string zh = RpgUiLocalization.Get(M14StraitArrival.AyuanHumsKey, RpgUiLocalization.Chinese) +
                RpgUiLocalization.Get(M14StraitArrival.XiaoqiPumpKey, RpgUiLocalization.Chinese);
            StringAssert.Contains("他今晚哪里也不用去守，他只要把船开稳。", zh);
            StringAssert.Contains("伸手替他把扳手换了一把。", zh);
        }

        [Test]
        public void NoShenLiMeansNoXiaoqiAndAHighRiskPostTakesTheSong()
        {
            var noShen = M13DepartureRiskHostTests.CompanionFacts(1, 0, 1, (int)M09RuiyaOutcome.Rescued);
            M14FinalPassageTests.SeedM13Departure(noShen, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);
            Assert.That(M14StraitArrival.CastOffBodyKeys(Reader(noShen)), Is.EqualTo(M14StraitArrival.AyuanHumsKey));

            var risked = M13DepartureRiskHostTests.CompanionFacts(1, 0, 1, (int)M09RuiyaOutcome.Rescued);
            M14FinalPassageTests.SeedM13Departure(risked, M13ApproachRoute.RouteBBellTowerAssault,
                safetyPrepComplete: false, qiWarning: true, highRiskConsent: true, threeBellSignal: true);
            Assert.That(M14StraitArrival.CastOffBodyKeys(Reader(risked)), Is.Empty,
                "A Yuan holds the signal rope tonight, and Xiaoqi is not here.");

            Assert.That(M14StraitArrival.CastOffBodyKeys(Reader(new Dictionary<string, int>())), Is.Empty);
        }

        [Test]
        public void XiaoqiTellsYouTheNameHeChoseAndTheRollCallKeepsIt()
        {
            var values = M13DepartureRiskHostTests.CompanionFacts(1, 1, 1, (int)M09RuiyaOutcome.Rescued);
            Assert.That(M14StraitArrival.ChosenXiaoqiName(Reader(values)), Is.Null,
                "No departure yet: he has not told you.");
            M14FinalPassageTests.SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);
            Assert.That(M14StraitArrival.ChosenXiaoqiName(Reader(values)), Is.EqualTo("晴"));
            Assert.That(M14StraitArrival.XiaoqiNameIn("晴", true), Is.EqualTo("晴"));
            Assert.That(M14StraitArrival.XiaoqiNameIn("晴", false), Is.EqualTo("Qing"));
            Assert.That(M14StraitArrival.XiaoqiNameIn(null, false), Is.Null);

            values[M08CourtyardDinnerFacts.NameAdviceKey] = (int)M08XiaoqiNameAdvice.OfferedSomeNames;
            Assert.That(M14StraitArrival.CastOffPages(Reader(values))[2],
                Is.EqualTo(M14StraitArrival.XiaoqiNamesHimselfAfterAdviceKey));
            values[M08CourtyardDinnerFacts.NameAdviceKey] = (int)M08XiaoqiNameAdvice.NoRush;
            Assert.That(M14StraitArrival.CastOffPages(Reader(values))[2],
                Is.EqualTo(M14StraitArrival.XiaoqiNamesHimselfAfterNoRushKey));
            StringAssert.Contains("我想好了。", RpgUiLocalization.Get(
                M14StraitArrival.XiaoqiNamesHimselfAfterNoRushKey, RpgUiLocalization.Chinese));
            StringAssert.Contains("名字是他自己起的。", RpgUiLocalization.Get(
                M14StraitArrival.XiaoqiSaysTheNameKey, RpgUiLocalization.Chinese));
            Assert.That(M14StraitArrival.CastOffPages(Reader(values))[3],
                Is.EqualTo(M14StraitArrival.XiaoqiSaysTheNameKey));

            var noShen = M13DepartureRiskHostTests.CompanionFacts(1, 0, 1, (int)M09RuiyaOutcome.Rescued);
            M14FinalPassageTests.SeedM13Departure(noShen, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);
            Assert.That(M14StraitArrival.ChosenXiaoqiName(Reader(noShen)), Is.Null,
                "Not on deck: the roll call reads his number, and nobody names him.");

            var session = new M15FinalRollCallSession(true, 18, xiaoqiCustomName: "晴");
            Assert.That(session.FormatXiaoqiRollCallEntry(false), Is.EqualTo("Qing"));
            Assert.That(session.FormatXiaoqiRollCallEntry(true), Is.EqualTo("晴"));
        }

        [Test]
        public void YardPagesComeOneLineAtATime()
        {
            var values = M13DepartureRiskHostTests.CompanionFacts(1, 1, 1, (int)M09RuiyaOutcome.Rescued);
            M14FinalPassageTests.SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);
            Assert.That(M14StraitArrival.CastOffPages(Reader(values)), Is.EqualTo(new[]
            {
                M14StraitArrival.AyuanHumsKey, M14StraitArrival.XiaoqiPumpKey,
                M14StraitArrival.XiaoqiNamesHimselfKey, M14StraitArrival.XiaoqiSaysTheNameKey
            }));
            Assert.That(M14StraitArrival.CastOffPages(null), Is.Empty);
        }

        [Test]
        public void TheYardPagesReadWholeInEveryLayoutAndLanguage()
        {
            var root = new GameObject("M13 cast-off page");
            string language = RpgUiLocalization.Language;
            RpgStoryChoiceCardView card = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    // Each yard line is a page of its own on the landing card:
                    // together they run past the portrait card in English.
                    foreach (var (key, page) in new[]
                             {
                                 (M14StraitArrival.AyuanHumsKey, "ayuan"), (M14StraitArrival.XiaoqiPumpKey, "xiaoqi"),
                                 (M14StraitArrival.XiaoqiNamesHimselfAfterAdviceKey, "xiaoqi-name"),
                                 (M14StraitArrival.XiaoqiSaysTheNameKey, "xiaoqi-qing")
                             })
                    {
                        card = new RpgStoryChoiceCardView(root.transform, "m14.landing.heading", key,
                            true, ("m14.landing.cast_off_go", () => { }));
                        foreach (var (width, height, layout) in new[]
                                 {
                                     (960, 540, "16x9"), (320, 800, "portrait"), (320, 568, "short-portrait")
                                 })
                        {
                            card.LayoutForViewportAspect((float)width / height);
                            Canvas.ForceUpdateCanvases();
                            string context = page + "-" + layout + "-" + suffix;
                            Assert.That(card.Body.preferredHeight,
                                Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                                context + ": the yard page fits without cutting a line.");
                            RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                                "m14-cast-off-yard-" + context, width, height);
                        }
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

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;
    }
}
