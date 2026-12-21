using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M09 三·改船（第二次）: while Shen Li still takes part,
    /// the boat pulls away from the east-shore jetty on Qi Que's and her four
    /// lines over the berth table ("我按实有的床位划了线……"). Otherwise the
    /// crossing ends as before.
    /// </summary>
    public sealed class M09QiQueBerthLineTests
    {
        private static string CompletedText(bool shenLiPresent)
        {
            var root = new GameObject("M09 Qi Que berth line");
            var session = new M09EastShoreNightCrossingSession(2);
            M09EastShoreNightCrossingView view = null;
            try
            {
                view = new M09EastShoreNightCrossingView(root.transform, session, 2,
                    count => true, _ => { }, shenLiPresent);
                for (int i = 0; i < 6 && session.Stage != M09NightCrossingStage.Completed; i++)
                    view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.Completed));
                Assert.That(session.Outcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
                return view.Body.text;
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void QiQueAndShenLiTalkOverTheBerthTableOnlyWhileSheIsAboard()
        {
            string departure = RpgUiLocalization.Get("m09.east_shore.departure.shen_li");
            Assert.That(CompletedText(true), Does.EndWith(departure),
                "The exchange closes the crossing, after the recruiter's skiff.");
            Assert.That(CompletedText(false), Does.Not.Contain(departure));
        }

        [Test]
        public void TheExchangeIsTheScriptsFourLines()
        {
            string zh = RpgUiLocalization.Get("m09.east_shore.departure.shen_li", RpgUiLocalization.Chinese);
            Assert.That(zh, Does.Contain("祁雀：“我按实有的床位划了线。你每多一个名字，我就得再算一碗饭。”"));
            Assert.That(zh, Does.Contain("沈砾：“那我少吃。”"));
            Assert.That(zh, Does.Contain("祁雀：“你少吃，我的船工就看着你吃。你觉得谁更难受？”"));
            Assert.That(zh, Does.EndWith("沈砾没有答。她把那张表拿过去，看了很久，又还了回来。"));
            Assert.That(RpgUiLocalization.Get("m09.east_shore.departure.shen_li", RpgUiLocalization.English),
                Does.Contain("Shen Li: \"Then I'll eat less.\""));
        }
    }
}
