using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M10 三·会盟厅后廊: Han Qiao learned from the people he
    /// bought back that the bridge was cut by their own side, knew a
    /// correction would drag in the high command and Lu Jun, and so left
    /// the original report in the archive, before the forty-one.
    /// </summary>
    public sealed class M10HanKeptReportTests
    {
        private const string Key = "m10.assembly.corridor.ledger";

        [Test]
        public void ChineseCorridorSaysWhyHeKeptTheOriginalReport() =>
            AssertOrder(RpgUiLocalization.Chinese,
                "被俘的人家里拿不到抚恤", "桥是自己人断的", "总帅部和陆钧都会被牵出来",
                "所以他把原战报留在了档案里", "四十一个人");

        [Test]
        public void EnglishCorridorSaysWhyHeKeptTheOriginalReport() =>
            AssertOrder(RpgUiLocalization.English,
                "a prisoner's family got no pension", "cut by their own side", "the high command and Lu Jun",
                "left the original report in the archive", "forty-one people");

        private static void AssertOrder(string language, params string[] inOrder)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                string text = RpgUiLocalization.Get(Key);
                int last = -1;
                foreach (string line in inOrder)
                {
                    int at = text.IndexOf(line, System.StringComparison.Ordinal);
                    Assert.That(at, Is.GreaterThan(last), "In script order: " + line);
                    last = at;
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }
    }
}
