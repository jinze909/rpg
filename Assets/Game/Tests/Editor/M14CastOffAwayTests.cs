using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M14 三·代价, route A: after the cost, Yi Lei closes the
    /// thicker book, the boats leave the dock, and the man who tucked his
    /// ticket into his sleeve waits ashore, before A Yuan pushes off. The
    /// panel closes as soon as the passage is recorded, so this is the page
    /// where the player sees the boats go.
    /// </summary>
    public sealed class M14CastOffAwayTests
    {
        [Test]
        public void ChineseStandardPathSeesTheBoatsGoBeforeAYuanCastsOff() =>
            AssertOrder(RpgUiLocalization.Chinese, new M14CivilianCounts(18, 3, 1), true,
                "这一路走通了", "伊蕾把册子合上，册子比早上厚了很多", "船一条一条离了岸",
                "自愿留下的人仍握着", "那个把票收进袖子的人没有上船", "阿鸢一直坐在船尾", "开船了");

        [Test]
        public void EnglishStandardPathSeesTheBoatsGoBeforeAYuanCastsOff() =>
            AssertOrder(RpgUiLocalization.English, new M14CivilianCounts(18, 3, 1), true,
                "Yi Lei closes the book", "The boats pull away one by one",
                "The man who tucked his ticket into his sleeve", "Casting off");

        [Test]
        public void WithoutYiLeiOrUndecidedThereIsNoBookAndNoSleeveMan()
        {
            string text = CastOffText(RpgUiLocalization.Chinese, new M14CivilianCounts(4, 0, 0), false);
            StringAssert.Contains("船一条一条离了岸", text);
            StringAssert.DoesNotContain("册子比早上厚", text);
            StringAssert.DoesNotContain("袖子", text);
            StringAssert.DoesNotContain("等天亮再定", text);
            StringAssert.Contains("开船了", text);
        }

        private static void AssertOrder(
            string language, M14CivilianCounts counts, bool yiLei, params string[] inOrder)
        {
            string text = CastOffText(language, counts, yiLei);
            int last = -1;
            foreach (string line in inOrder)
            {
                int at = text.IndexOf(line, StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThan(last), "In script order: " + line);
                last = at;
            }
        }

        private static string CastOffText(string language, M14CivilianCounts counts, bool yiLei)
        {
            var root = new GameObject("M14 cast off away");
            var values = new Dictionary<string, int>();
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (k, v) => values[k] = v;
            M14FinalPassageTests.SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);
            M14FinalPassageHost host = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                host = new M14FinalPassageHost(
                    root.transform,
                    () => true, () => true, () => true,
                    () => false, () => false, () => false,
                    () => counts,
                    () => yiLei,
                    () => true,
                    read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.Pager.FinishAll();
                view.WithdrawLuJunButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));
                return view.Pager.FullText;
            }
            finally
            {
                RpgUiLocalization.SetLanguage(savedLanguage);
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
