using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    // SCENE_SCRIPT_M08 section 3: after trading stories on the dock steps,
    // you see that "吃了很多苦" does not cover her years.
    public sealed class M08DockTruthHardshipTests
    {
        [Test]
        public void YouSeeHerYearsBeforeTheSilence()
        {
            string zh = RpgUiLocalization.Get("m08.dock_truth.truth.body", RpgUiLocalization.Chinese);
            string en = RpgUiLocalization.Get("m08.dock_truth.truth.body", RpgUiLocalization.English);
            const string line = "你第一次发现，她这些年，一句“吃了很多苦”是概括不了的。";
            Assert.That(zh, Does.Contain("难看的杯子。" + line));
            Assert.That(zh.IndexOf(line), Is.LessThan(zh.IndexOf("后来两个人都不说了")));
            Assert.That(zh, Does.Contain("海风吹过水面，潮水一下一下拍着石阶。"));
            Assert.That(en, Does.Contain("\"she had a hard time\" does not begin to cover her years")
                .And.Contain("The sea wind crosses the water"));
        }
    }
}
