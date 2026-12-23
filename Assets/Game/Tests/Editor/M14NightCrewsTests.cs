using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M14 实现注记 B·潜入 and C·开闸: the outer-channel lock on
    /// the bell-tower night and the rusted canal sluice are worked by Shen Li,
    /// Oulin and Xiaoqi / Tao Ji only when M13 seated them; a missing place is
    /// filled by the boatyard's hands, and the work is never done by nobody.
    /// </summary>
    public sealed class M14NightCrewsTests
    {
        [Test]
        public void TheTowerNightSendsWhoeverIsHereByTheOuterChannel()
        {
            string all = Scene(RpgUiLocalization.Chinese, M13ApproachRoute.RouteBBellTowerAssault, Everyone);
            AssertOrder(all, "你带人突入钟楼", "同一时刻，沈砾、欧林和小七从外侧水道摸到关门底下",
                "铁栅就再落不下来", "铜钟挂在梁上");
            StringAssert.DoesNotContain("船坞挑出来", all);

            string shen = Scene(RpgUiLocalization.Chinese, M13ApproachRoute.RouteBBellTowerAssault,
                new M13CompanionPresence(true, false, null));
            StringAssert.Contains("同一时刻，沈砾从外侧水道", shen);
            StringAssert.Contains("其余的位置，由船坞挑出来的船工补上。", shen);
            StringAssert.DoesNotContain("欧林", shen);

            string none = Scene(RpgUiLocalization.Chinese, M13ApproachRoute.RouteBBellTowerAssault, default);
            StringAssert.Contains("船坞挑出来的几个船工从外侧水道", none);
            foreach (string absent in new[] { "沈砾", "欧林", "小七" })
                StringAssert.DoesNotContain(absent, none, absent);

            string en = Scene(RpgUiLocalization.English, M13ApproachRoute.RouteBBellTowerAssault,
                new M13CompanionPresence(false, true, null));
            StringAssert.Contains("At the same hour Oulin slips in by the outer channel", en);
            StringAssert.Contains("Deckhands from the boatyard fill the other places.", en);
        }

        [Test]
        public void TheCanalSluiceIsOpenedByWhoeverIsHere()
        {
            string all = Scene(RpgUiLocalization.Chinese, M13ApproachRoute.RouteCOldCanalNightRun, Everyone);
            AssertOrder(all, "旧运渠", "运渠口那道闸锈死了。沈砾、欧林和陶霁下到齐腰深的水里",
                "闸板才吱呀着抬了起来", "领航船靠近第一条接应船");
            StringAssert.DoesNotContain("修船匠", all);
            StringAssert.DoesNotContain("小七", all);

            string taoJi = Scene(RpgUiLocalization.Chinese, M13ApproachRoute.RouteCOldCanalNightRun,
                new M13CompanionPresence(false, false, null, taoJiPresent: true));
            StringAssert.Contains("陶霁下到齐腰深的水里", taoJi);
            StringAssert.Contains("另一头，是船坞请来的修船匠。", taoJi);

            string none = Scene(RpgUiLocalization.Chinese, M13ApproachRoute.RouteCOldCanalNightRun, default);
            StringAssert.Contains("船坞请来的修船匠下到齐腰深的水里", none);
            foreach (string absent in new[] { "沈砾", "欧林", "陶霁" })
                StringAssert.DoesNotContain(absent, none, absent);

            string en = Scene(RpgUiLocalization.English, M13ApproachRoute.RouteCOldCanalNightRun, Everyone);
            StringAssert.Contains("Shen Li, Oulin and Tao Ji wade in waist-deep", en);
        }

        private static M13CompanionPresence Everyone =>
            new M13CompanionPresence(true, true, M09RuiyaOutcome.Rescued, xiaoqiPresent: true, taoJiPresent: true);

        private static void AssertOrder(string text, params string[] inOrder)
        {
            int last = -1;
            foreach (string line in inOrder)
            {
                int at = text.IndexOf(line, StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThan(last), "In script order: " + line + "\n" + text);
                last = at;
            }
        }

        private static string Scene(string language, M13ApproachRoute route, M13CompanionPresence companions)
        {
            var root = new GameObject("M14 night crews");
            var values = new Dictionary<string, int>();
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            M14FinalPassageTests.SeedM13Departure(values, route, safetyPrepComplete: true,
                threeBellSignal: route == M13ApproachRoute.RouteBBellTowerAssault);
            string saved = RpgUiLocalization.Language;
            M14FinalPassageView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, true, true,
                    out M14FinalPassageSession session), Is.True);
                view = new M14FinalPassageView(root.transform, session,
                    () => true, () => true, () => false, () => false, () => false,
                    () => new M14CivilianCounts(18, 3, 1), _ => { },
                    companions, false);
                bool zh = language == RpgUiLocalization.Chinese;
                return route == M13ApproachRoute.RouteBBellTowerAssault
                    ? view.TowerNight(zh)
                    : RpgUiLocalization.Get("m14.final_passage.title.canal", language) + "\n" +
                        view.CanalNight(zh, string.Empty);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(saved);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
