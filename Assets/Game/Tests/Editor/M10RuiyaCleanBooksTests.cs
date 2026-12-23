using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M10 二·登记台: once her names are matched and sealed,
    /// Ruiya looks at the stamped papers, then at Yi Lei, and says the books
    /// here are cleaner than the Yan people's. Only on her path; the miner's
    /// match keeps its own exchange.
    /// </summary>
    public sealed class M10RuiyaCleanBooksTests
    {
        [Test]
        public void ChineseRuiyaSpeaksAfterTheSeal() => AssertMatched(RpgUiLocalization.Chinese,
            "对上了。伊蕾拿起印章。", "又看了一眼伊蕾", "你们这儿的账，比晏国人的干净。");

        [Test]
        public void EnglishRuiyaSpeaksAfterTheSeal() => AssertMatched(RpgUiLocalization.English,
            "It matches. Yi Lei picks up her seal.", "then looks at Yi Lei", "cleaner than the Yan people's");

        private static void AssertMatched(string language, string seal, string look, string line)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                string matched = RpgUiLocalization.Get(M10JingwanArrival.MatchedKey);
                Assert.That(matched.Split('\n')[0], Is.EqualTo(seal));
                Assert.That(matched.IndexOf(look, System.StringComparison.Ordinal), Is.GreaterThan(0));
                Assert.That(matched.IndexOf(line, System.StringComparison.Ordinal),
                    Is.GreaterThan(matched.IndexOf(look, System.StringComparison.Ordinal)));
                Assert.That(RpgUiLocalization.Get(M10JingwanArrival.MinerMatchedKey), Does.Not.Contain(line));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }
    }
}
