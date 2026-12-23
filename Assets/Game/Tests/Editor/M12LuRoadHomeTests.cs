using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M12 一·钟楼下对质: after laying out the roster, the boats
    /// and the debt, Lu Jun puts his hand on the roster and says the names
    /// were all waiting for a road home, and this is the one he found them,
    /// before you lay down the page of tickets his deputy took.
    /// </summary>
    public sealed class M12LuRoadHomeTests
    {
        private const string Key = "m12.bridge_truth.tower.body_3";

        [Test]
        public void ChineseLuJunSaysWhatTheRosterIsFor() => AssertOrder(RpgUiLocalization.Chinese,
            "这是还欠着的钱", "他把手按在名单上", "原先都等着一条回家的路。这是我给他们找的。", "你没有去碰他的名单");

        [Test]
        public void EnglishLuJunSaysWhatTheRosterIsFor() => AssertOrder(RpgUiLocalization.English,
            "the money I still owe", "lays his hand on the roster", "waiting for a road home", "You don't touch his roster");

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
