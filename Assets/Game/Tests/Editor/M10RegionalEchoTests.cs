using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M10 四·地区线回响: after the supply contract, news from each
    /// regional story already settled on the road, in its saved outcome's
    /// words; nothing for a story not done. Provisional (暂定，待 John 确认).
    /// </summary>
    public sealed class M10RegionalEchoTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void NothingDoneMeansNoNews()
        {
            Assert.That(M10AssemblyView.RegionalEchoes(Reader(new Dictionary<string, int>()), true), Is.Empty);
            Assert.That(M10AssemblyView.RegionalEchoes(null, true), Is.Empty);
        }

        [Test]
        public void EachSettledRoadSendsItsOwnLine()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(ST02RiverLanternsFacts.TryRecord(new ST02RiverLanternsRecord(
                ST02InspectionFlags.All, true, true, ST02TrialDisclosure.PublishToBoth,
                ST02BidMode.JointBidWithWrittenTerms, ST02LockRescueMethod.BraceHullStressPoint),
                read, write), Is.True);
            string zh = M10AssemblyView.RegionalEchoes(read, true);
            StringAssert.StartsWith("合同签下的这一会儿，大厅里也有人带来别处的消息：\n", zh);
            StringAssert.Contains("谢枝和闻笙联名拿下渡灯订单", zh);
            StringAssert.DoesNotContain("钟岭", zh, "Zhongling was not visited: no news from there.");
            StringAssert.DoesNotContain("柳翎", zh);
            StringAssert.EndsWith("\n\n", zh);

            Assert.That(ST03BathhouseFacts.TryRecord(new ST03BathhouseRecord(
                ST03BathhouseChoice.SellAndRelocateToCareHome, true, true, true, true), read, write), Is.True);
            Assert.That(ST04EchoValleyFacts.TryRecord(new ST04EchoValleyRecord(
                ST04ValleyEntry.EnterQuietly, ST04ChamberEntry.ClearGuardBeast, ST04BeastHandling.LedBackToOldHabitat,
                ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad,
                rescuedSurveyors: 2, echoRulesVerified: true, companionsMarked: true, drainOpened: true,
                longRoadFunded: true, alternativeWorksiteReady: false), read, write), Is.True);
            Assert.That(ST01RegionalStoryFacts.TryRecordDeparture(ST01DepartureChoice.StagedAbduction, read, write), Is.True);

            zh = M10AssemblyView.RegionalEchoes(read, true);
            StringAssert.Contains("伍肃在院里抱怨新浴桶太浅", zh);
            StringAssert.Contains("桑荆记着这笔绕路钱是谁出的", zh);
            StringAssert.Contains("那晚的“绑架”", zh);
            StringAssert.DoesNotContain("陶霁", zh);
            string en = M10AssemblyView.RegionalEchoes(read, false);
            StringAssert.Contains("Wu Su complains", en);
            StringAssert.Contains("the \"abduction\"", en);
        }

        [Test]
        public void TaoJiHomeNewsFollowsWhatSheChose()
        {
            var values = new Dictionary<string, int>();
            ST06TaoJiHomecomingViewTests.SeedM07TaoJiRescued(values);
            Func<string, int> read = Reader(values);
            Assert.That(ST06TaoJiHomecomingFacts.TryRecord(new ST06HomecomingRecord(
                ST06ChairResolution.TaoJiExplainsHerself, false, true, false,
                ST06LetterStatus.NotSent, false), read, (k, v) => values[k] = v), Is.True);
            StringAssert.Contains("柜里那把旧刨子还在", M10AssemblyView.RegionalEchoes(read, true));
        }
    }
}
