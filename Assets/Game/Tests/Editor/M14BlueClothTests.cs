using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M14 二·两张桌子, route A: men in old clothes unpick the
    /// blue cloth from their sleeves and it piles up on the table corner;
    /// those who keep theirs go back to the wall and are written down as
    /// staying by their own choice. Shown only when others besides the first
    /// man leave, and only when someone stays.
    /// </summary>
    public sealed class M14BlueClothTests
    {
        [Test]
        public void ChineseBlueClothSitsBetweenTheBalconyAndLuJunsAfternoon() =>
            AssertOrder(RpgUiLocalization.Chinese, new M14CivilianCounts(18, 3, 1), true, true,
                "这一行给你留着", "钟楼的栏杆边", "把袖口上的蓝布拆了下来", "越叠越高",
                "也有人没有拆", "伊蕾在册子上把他们的名字也一一记下：本人愿留", "下午他从钟楼下来");

        [Test]
        public void EnglishBlueClothSitsBetweenTheBalconyAndLuJunsAfternoon() =>
            AssertOrder(RpgUiLocalization.English, new M14CivilianCounts(18, 3, 1), true, true,
                "This line is yours", "By the bell-tower railing", "unpick the blue cloth", "piles higher",
                "Some do not unpick theirs", "Yi Lei writes their names in the book too", "\nIn the afternoon he comes down");

        [Test]
        public void WithoutLuJunAndYiLeiTheClothComesBeforeTheDisposition() =>
            AssertOrder(RpgUiLocalization.Chinese, new M14CivilianCounts(5, 2, 1), false, false,
                "监察人：“天亮了再来。这一行给你留着。”\n队伍里有几个穿旧衣的人", "越叠越高",
                "监察人在册子上把他们的名字也一一记下", "对陆钧的处置是");

        [Test]
        public void NobodyStayingLeavesOutTheMenWhoKeepTheirCloth()
        {
            string text = ExitText(RpgUiLocalization.Chinese, new M14CivilianCounts(6, 0, 1), true, true);
            StringAssert.Contains("越叠越高", text);
            StringAssert.DoesNotContain("也有人没有拆", text);
        }

        [Test]
        public void OnlyTheFirstManLeavingPilesNoCloth()
        {
            string text = ExitText(RpgUiLocalization.Chinese, new M14CivilianCounts(1, 2, 1), true, true);
            StringAssert.DoesNotContain("蓝布拆了下来", text);
            StringAssert.Contains("也有人没有拆", text);
        }

        private static void AssertOrder(
            string language, M14CivilianCounts counts, bool yiLei, bool luJunAtPass, params string[] inOrder)
        {
            string text = ExitText(language, counts, yiLei, luJunAtPass);
            int last = -1;
            foreach (string line in inOrder)
            {
                int at = text.IndexOf(line, StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThan(last), "In script order: " + line);
                last = at;
            }
        }

        private static string ExitText(string language, M14CivilianCounts counts, bool yiLei, bool luJunAtPass)
        {
            var root = new GameObject("M14 blue cloth");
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
                    () => luJunAtPass,
                    read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.Pager.FinishAll();
                view.WithdrawLuJunButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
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
