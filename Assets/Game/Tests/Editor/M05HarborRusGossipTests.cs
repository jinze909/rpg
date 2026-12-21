using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    // SCENE_SCRIPT_M05 section 2 (fixed): the outer-harbor crowd talks about
    // Rus's "tax" and his rations on the way to the repair stall.
    public sealed class M05HarborRusGossipTests
    {
        [Test]
        public void TheCrowdTalksAboutRusBeforeTheRepairStall()
        {
            string zh = M05HarborWalkCopy.Describe(M05HarborBeat.RepairStall, true);
            Assert.That(zh, Does.StartWith("外港很吵。"));
            Assert.That(zh, Does.Contain("总有一个名字绕不开：鲁斯。鲁斯定的“税”，鲁斯按时发的口粮。"));
            Assert.That(zh.IndexOf("骂声就小了下去"), Is.LessThan(zh.IndexOf("修船摊在堤岸尽头")));
            string en = M05HarborWalkCopy.Describe(M05HarborBeat.RepairStall, false);
            Assert.That(en, Does.Contain("one name keeps coming back: Rus").And.Contain("Tax Collector"));
        }

        [Test]
        public void TheOtherHarborStopsAreUnchanged()
        {
            Assert.That(M05HarborWalkCopy.Describe(M05HarborBeat.FisherRumor, true), Does.Not.Contain("鲁斯"));
            Assert.That(M05HarborWalkCopy.Describe(M05HarborBeat.MarketAccusation, true), Does.Not.Contain("鲁斯"));
        }
    }
}
