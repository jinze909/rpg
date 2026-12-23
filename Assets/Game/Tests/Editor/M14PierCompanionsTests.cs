using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M14 一 and 三, route A: you walk in at the front, Yi Lei
    /// and Han Qiao beside you only when they are there with their papers;
    /// the companions M13 seated hold the pier (Shen Li checking the winch,
    /// Oulin, Xiaoqi between them) and Tao Ji the gangplank. In the evening
    /// Shen Li grades the winch and Han Qiao puts his credentials away.
    /// </summary>
    public sealed class M14PierCompanionsTests
    {
        [Test]
        public void EveryoneHereWalksInAndHoldsThePier()
        {
            string text = Scene(RpgUiLocalization.Chinese, Everyone, true, true, square: true);
            AssertOrder(text, "白天。船在回澜关", "你走在最前面", "伊蕾跟在你左边", "韩峤跟在你右边",
                "沈砾、欧林和小七留在栈桥边，各守一段。", "沈砾蹲在缆桩旁边检查绞盘", "小七站在他们中间",
                "陶霁带着几个船工守在跳板两头", "广场东侧");
            string en = Scene(RpgUiLocalization.English, Everyone, true, true, square: true);
            AssertOrder(en, "You walk at the front", "Yi Lei walks on your left", "Han Qiao walks on your right",
                "Shen Li, Oulin and Xiaoqi stay by the pier", "Tao Ji and a few deckhands", "On the east side");
        }

        [Test]
        public void OnlyThoseHereAreWrittenIn()
        {
            string alone = Scene(RpgUiLocalization.Chinese, default, false, false, square: true);
            StringAssert.Contains("你走在最前面", alone);
            foreach (string absent in new[] { "伊蕾跟在", "韩峤", "栈桥边", "陶霁" })
                StringAssert.DoesNotContain(absent, alone, absent);

            string shenAndXiaoqi = Scene(RpgUiLocalization.Chinese,
                new M13CompanionPresence(true, false, null, xiaoqiPresent: true), false, false, square: true);
            StringAssert.Contains("沈砾和小七留在栈桥边，各守一段。", shenAndXiaoqi);
            StringAssert.Contains("小七站在她旁边", shenAndXiaoqi);
            StringAssert.DoesNotContain("欧林", shenAndXiaoqi);

            string oulin = Scene(RpgUiLocalization.Chinese,
                new M13CompanionPresence(false, true, null), false, false, square: true);
            StringAssert.Contains("欧林留在栈桥边。", oulin);
        }

        [Test]
        public void TheEveningHearsTheWinchAndClosesTheBox()
        {
            string text = Scene(RpgUiLocalization.Chinese, Everyone, true, true, square: false);
            AssertOrder(text, "铁栅升了起来", "沈砾站在缆桩边，听了一会儿那个声音", "这一路走通了",
                "伊蕾把册子合上", "韩峤把凭证收回木匣", "船一条一条离了岸", "阿鸢一直坐在船尾");
            string none = Scene(RpgUiLocalization.Chinese, default, false, false, square: false);
            StringAssert.DoesNotContain("缆桩边", none);
            StringAssert.DoesNotContain("木匣", none);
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

        private static string Scene(string language, M13CompanionPresence companions,
            bool yiLei, bool hanQiao, bool square)
        {
            var root = new GameObject("M14 pier companions");
            var values = new Dictionary<string, int>();
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            M14FinalPassageTests.SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);
            string saved = RpgUiLocalization.Language;
            M14FinalPassageView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, yiLei, true,
                    out M14FinalPassageSession session), Is.True);
                view = new M14FinalPassageView(root.transform, session,
                    () => true, () => true, () => false, () => false, () => false,
                    () => new M14CivilianCounts(18, 3, 1), _ => { },
                    companions, hanQiao);
                bool zh = language == RpgUiLocalization.Chinese;
                if (square)
                    return view.SquareArrival(zh);
                Assert.That(session.TryResolveRouteASupervisedSquare(true, true,
                    M14LuJunDisposition.WithdrewWithVolunteers), Is.True);
                Assert.That(session.TryVerifyCivilianExit(18, 3, 1), Is.True);
                return view.CastOffScene(zh);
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
