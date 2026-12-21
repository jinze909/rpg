using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    // SCENE_SCRIPT_M04 section 3 ends with Qi Que sharing half a pastry, the
    // memory of the salt on the night you fled Red Salt, and A Yuan humming.
    public sealed class M04QiQueCupHalfPastryTests
    {
        private const string Pastry = "大的那半递给你。这一回没有说钱，也没有撒谎，她只是饿了。";

        [Test]
        public void SheSharesThePastryAfterYouTakeTheCup()
        {
            var cup = new M04QiQueCupEncounter(qiQuePresent: true, debtKnown: false);
            cup.Begin();
            cup.ExamineGift();
            cup.Choose(M04QiQueCupReply.TeaseUglyCup);
            string zh = M04QiQueCupCopy.Narration(cup, true);
            Assert.That(zh, Does.Contain("像拍一只睡着的猫。\n你们又坐了一会儿"));
            Assert.That(zh, Does.Contain(Pastry).And.Contain("嘴里只有海水的咸味")
                .And.EndWith("调子还是那个调子，词又换了。"));
            Assert.That(M04QiQueCupCopy.Narration(cup, false),
                Does.Contain("bigger half").And.Contain("salt of the sea").And.Not.Contain("点心"));
        }

        [Test]
        public void SheStillSharesItWhenYouHandTheCupBack()
        {
            var cup = new M04QiQueCupEncounter(qiQuePresent: true, debtKnown: false);
            cup.Begin();
            cup.ExamineGift();
            cup.DeclineGift();
            string zh = M04QiQueCupCopy.Narration(cup, true);
            Assert.That(zh, Does.Contain("谢过祁雀").And.Contain(Pastry));
        }

        [Test]
        public void NoPastryWhenSheNeverCame()
        {
            var cup = new M04QiQueCupEncounter(qiQuePresent: false, debtKnown: false);
            cup.Begin();
            Assert.That(M04QiQueCupCopy.Narration(cup, true), Does.Not.Contain("点心"));
            cup.Finish();
            Assert.That(M04QiQueCupCopy.Narration(cup, true), Does.Not.Contain("点心"));
        }
    }
}
