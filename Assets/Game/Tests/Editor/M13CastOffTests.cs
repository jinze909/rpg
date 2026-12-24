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
                M14StraitArrival.AyuanHumsKey, M14StraitArrival.XiaoqiPumpKey)));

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
        public void TheYardPageReadsWholeInEveryLayoutAndLanguage()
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
                    // Both lines, the longest the page gets, built as the landing card builds it.
                    card = new RpgStoryChoiceCardView(root.transform, "m14.landing.heading",
                        RpgStoryChoiceCardView.JoinBodyKeys(M14StraitArrival.AyuanHumsKey, M14StraitArrival.XiaoqiPumpKey),
                        true, ("m14.landing.cast_off_go", () => { }));
                    foreach (var (width, height, layout) in new[]
                             {
                                 (960, 540, "16x9"), (320, 800, "portrait"), (320, 568, "short-portrait")
                             })
                    {
                        card.LayoutForViewportAspect((float)width / height);
                        Canvas.ForceUpdateCanvases();
                        string context = layout + "-" + suffix;
                        StringAssert.Contains(suffix == "zh" ? "替他把扳手换了一把" : "wrench",
                            card.Body.text.Replace("\n", string.Empty), context);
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
