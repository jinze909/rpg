using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M12 三·选项: publishing the bridge truth costs Han Qiao his
    /// post when M10 had left him in it. M13's table and M14's landing then
    /// have to manage without his seal, as M16's empty desk already says.
    /// </summary>
    public sealed class M12PublishHanOutTests
    {
        [Test]
        public void OnlyPublishingTheBridgeTruthTakesTheSealAwayBeforeTheLanding()
        {
            AssertSeal(M12TruthDisclosure.PublishTruth, M10HanLedgerUse.KeepConfidential, false);
            AssertSeal(M12TruthDisclosure.PublishTruth, M10HanLedgerUse.TradeForConcessions, false);
            AssertSeal(M12TruthDisclosure.WillingKnowersLedger, M10HanLedgerUse.KeepConfidential, true);
            AssertSeal(M12TruthDisclosure.SealTruth, M10HanLedgerUse.TradeForConcessions, true);
            AssertSeal(M12TruthDisclosure.SealTruth, M10HanLedgerUse.PublishDraft, false);
        }

        private static void AssertSeal(M12TruthDisclosure disclosure, M10HanLedgerUse ledger, bool inOffice)
        {
            string label = disclosure + " " + ledger;
            var facts = new Dictionary<string, int>();
            Func<string, int> read = key => facts.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (key, value) => facts[key] = value;
            ReturnFinaleFlowHostTests.SeedThroughM09(facts);
            ReturnFinaleFlowHostTests.WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            ReturnFinaleFlowHostTests.RecordM10AndM11(read, write, true, ledger);
            Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                false, false, M12LuConfrontationReply.YouTookTheirRoad, true, M12StatementFlags.AllWithShenLi,
                false, ledger == M10HanLedgerUse.PublishDraft, disclosure,
                M12JiangShenPresence.InPerson, true), read, write), Is.True, label);

            M13PreparationTable? table = M13PreparationTable.Read(read);
            Assert.That(table.HasValue, Is.True, label);
            Assert.That(table.Value.HanQiaoInOffice, Is.EqualTo(inOffice), label);
            if (!inOffice)
            {
                Assert.That(table.Value.LineKeys[1], Is.EqualTo(M13PreparationTable.BerthsHanOutKey), label);
                Assert.That(table.Value.LineKeys[5], Is.EqualTo(M13PreparationTable.AlliesHanOutKey), label);
            }

            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                M13ApproachRoute.RouteASupervisedCivilian, true, false, false, false), read, write), Is.True, label);
            Assert.That(M14FinalPassageHost.HanQiaoInOffice(read), Is.EqualTo(inOffice), label);
            Assert.That(M14StraitArrival.TryBegin(read, out var visit), Is.True, label);
            using (visit)
            {
                Assert.That(visit.NeedsActingPortGuarantee, Is.EqualTo(!inOffice), label);
                if (!inOffice)
                    Assert.That(visit.TrySecureActingPortGuarantee(), Is.True, label);
                Assert.That(visit.TryLandAtSquare(), Is.True, label);
                Assert.That(visit.ValidPortGuarantee, Is.True, label + ": the landing stays possible.");
            }
        }
    }
}
