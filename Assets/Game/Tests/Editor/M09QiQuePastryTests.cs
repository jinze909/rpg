using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M09 二: when Qi Que gave up her cargo run for the berths,
    /// the night run opens on that afternoon (the pastry, why she kept the
    /// loan quiet, the crew agreeing to carry people) before the fog.
    /// </summary>
    public sealed class M09QiQuePastryTests
    {
        [Test]
        public void ChineseNightRunOpensOnTheAfternoonWithQiQue() =>
            AssertOpening(RpgUiLocalization.Chinese, true,
                "点心塞到你手里", "你先吃。吃完了我跟你说一件事。", "怕你知道了，就不来找我了",
                "难得没有笑", "这一航不装货，装人", "东岸渔村的小码头外，浓雾",
                "所有人都趴低了", "全船静音。现在谁的肚子叫，下一顿谁洗碗。");

        [Test]
        public void EnglishNightRunOpensOnTheAfternoonWithQiQue() =>
            AssertOpening(RpgUiLocalization.English, true,
                "pressed it into your hand", "Eat first.", "you'd stop coming to me",
                "for once she didn't smile", "only people", "Everyone gets down low",
                "Silence on deck.");

        [Test]
        public void WithoutHerCargoRunTheNightStartsInTheFog()
        {
            string text = Opening(RpgUiLocalization.Chinese, false);
            StringAssert.DoesNotContain("点心", text);
            StringAssert.DoesNotContain("全船静音", text);
            StringAssert.StartsWith("夜。", text);
        }

        private static void AssertOpening(string language, bool qiQue, params string[] inOrder)
        {
            string text = Opening(language, qiQue);
            int last = -1;
            foreach (string line in inOrder)
            {
                int at = text.IndexOf(line, System.StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThan(last), "In script order: " + line);
                last = at;
            }
        }

        private static string Opening(string language, bool qiQue)
        {
            var root = new GameObject("M09 Qi Que pastry");
            string previous = RpgUiLocalization.Language;
            M09EastShoreNightCrossingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = new M09EastShoreNightCrossingSession(3);
                view = new M09EastShoreNightCrossingView(
                    root.transform, session, 2, _ => true, _ => { }, false, qiQue);
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.FogApproach));
                return view.Pager.FullText;
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }
    }
}
