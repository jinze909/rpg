using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_RC03 四·改会章: Xiaoqi left Chiyan with the party (the M07
    /// named manifest always lists him aboard), so when someone is found to
    /// learn Pump Two he steps up: "我留一周，教三个人出来！" Then the week in
    /// the pump room, with Lan Ruo crouching to explain the leaking valve.
    /// </summary>
    public sealed class RC03XiaoqiTeachesTests
    {
        private const string Key = "rc03.baiji_mine.step.train_worked";

        [Test]
        public void ChineseXiaoqiOffersTheWeekBeforeTheApprentices() => AssertOrder(RpgUiLocalization.Chinese,
            "小七挤到前面来", "我留一周，教三个人出来！", "拍一下机壳", "指着一个阀门",
            "三个学徒各自把二号泵拆开又装上", "罗会长：");

        [Test]
        public void EnglishXiaoqiOffersTheWeekBeforeTheApprentices() => AssertOrder(RpgUiLocalization.English,
            "Xiaoqi pushes to the front", "Give me a week and I'll teach three people!", "slaps the casing",
            "points at a valve", "strip and rebuild Pump Two", "Chairman Luo:");

        private static void AssertOrder(string language, params string[] inOrder)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                string text = RpgUiLocalization.Get(Key);
                int last = -1;
                foreach (string part in inOrder)
                {
                    int at = text.IndexOf(part, System.StringComparison.Ordinal);
                    Assert.That(at, Is.GreaterThan(last), "In script order: " + part);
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
