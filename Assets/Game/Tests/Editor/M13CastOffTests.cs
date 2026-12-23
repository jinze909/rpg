using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;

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

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;
    }
}
