using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M06 二·泵房 (and BANTER_LINES 小七与欧林·锁): Xiaoqi asks
    /// Oulin to score the lock he is mending, then the hidden lock he was
    /// forced to build; Oulin won't score that one, and Shen Li stops the
    /// next question with a tap of the wrench handle.
    /// </summary>
    public sealed class M06OulinLockScoresTests
    {
        private const string Key = "m06.pump_reunion.pump_crew.body";

        [Test]
        public void ChinesePumpRoomHasTheWholeLockExchange() =>
            AssertOrder(RpgUiLocalization.Chinese,
                "这把锁几分？", "三分。", "你上回说它五分。", "上回我心情好。",
                "拿家里人要挟", "那把呢？", "那把不评。", "后脑勺上轻轻敲了一下", "梁伯");

        [Test]
        public void EnglishPumpRoomHasTheWholeLockExchange() =>
            AssertOrder(RpgUiLocalization.English,
                "What score is this lock?", "Three.", "Last time you said five.", "in a good mood",
                "held Oulin's family over him", "And that one?", "That one I don't score.",
                "taps the back of his head", "Uncle Liang");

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
