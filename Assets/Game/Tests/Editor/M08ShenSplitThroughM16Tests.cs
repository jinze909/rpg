using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// One save, played from the M08 evening where Shen Li goes her own way
    /// (provisional trigger, 暂定待 John 确认: Uncle Liang forced aboard in
    /// M07 and kept aboard without asking him) through the M16 epilogue.
    /// Every chapter reads her absence from the saved division the way its
    /// live host does, and none of them speaks for her or waits on her.
    /// </summary>
    public sealed class M08ShenSplitThroughM16Tests
    {
        private GameObject root;
        private string previousLanguage;
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(
                UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("M08 split through M16 root");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            foreach (EventSystem system in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include))
                if (system != null && !previousEventSystems.Contains(system))
                    UnityEngine.Object.DestroyImmediate(system.gameObject);
            previousEventSystems.Clear();
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        [Test]
        public void ShenLiGoesHerOwnWayInM08AndEveryLaterChapterGoesOnWithoutHer()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(
                payDeposit: true, M07LiangChoice.ForcedToBoard);
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            // M08: the evening page, answered by keeping Uncle Liang aboard.
            using (var notice = new M08FirstWorldNoticeHost(root.transform, () => true, read, write))
            {
                Assert.That(notice.TryOpen(), Is.True);
                Assert.That(notice.ActiveView.LiangQuestionPending, Is.True);
                notice.ActiveView.KeepAboardButton.onClick.Invoke();
                notice.ActiveView.AskLiangButton.onClick.Invoke();
                notice.ActiveView.AcknowledgeButton.onClick.Invoke();
            }
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division), Is.True);
            Assert.That(division, Is.EqualTo(M08ShenDivision.SplitPaths));
            Assert.That(M08FirstWorldNoticeFacts.HasIncompatibleShenDivision(read), Is.False);

            // M09: no Shen Li at the table. The shipwright's bunks need his
            // fee paid in town; the reconciliation never plays.
            Assert.That(M09BerthTableFacts.CanRecordShipwrightFeePaidInWorld(read), Is.True,
                "Only a split crew pays the shipwright in town.");
            int baseBerths = M09WaitingList.DeriveBaseBerths(read);
            Assert.That(baseBerths, Is.EqualTo(18), "Official handover costs rations, not berths.");
            var table = new M09BerthTableSession(baseBerths, M09WaitingList.Derive(read),
                shenLiPresent: division != M08ShenDivision.SplitPaths);
            Assert.That(table.ShenLiPresent, Is.False);
            Assert.That(table.TryPlayShenReconciliation(), Is.False);
            Assert.That(table.TryNegotiateExchange(M09BerthExchangeFlags.ShipwrightExtraBerths, 2), Is.False,
                "Nobody stays two days to teach his apprentice.");
            Assert.That(table.TryNegotiateExchange(M09BerthExchangeFlags.QiQueCargoVoyage, 2), Is.True);
            Assert.That(table.TrySettleBerthTable(read, write), Is.True);
            Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? m09) && m09.HasValue, Is.True);
            Assert.That(m09.Value.ShenReconciled, Is.False);

            // M10: the assembly goes on as for any crew.
            Assert.That(M10AssemblySession.TryCreateFromSavedFacts(read, out var m10), Is.True);
            Assert.That(m10.TryObserveWorldNoticeThree(), Is.True);
            Assert.That(m10.TryReconcileThreeRecords(true), Is.True);
            Assert.That(m10.TrySecureBattleReportCopy(M10BattleReportSource.CarriedFromM02), Is.True);
            Assert.That(m10.TryDecideHanLedgerUse(M10HanLedgerUse.PublishDraft), Is.True);
            Assert.That(m10.TrySignSupplyContract(M10SupplyContractStatus.PartialGapToM13), Is.True);
            Assert.That(m10.TryReceiveBellTowerSeizureReport(), Is.True);
            Assert.That(m10.TryCommit(read, write), Is.True);

            // M11: the crossing offers no authored companions; the rescue
            // falls back to the artisans and no pact is made with her.
            Assert.That(M11HuilanArrival.TryBegin(read, out M11HuilanArrival crossing), Is.True);
            using (crossing)
                Assert.That(crossing.AuthoredCompanionsAvailable, Is.False);
            Assert.That(M11ReverseRescueSession.TryCreateFromSavedFacts(
                read, shenLiAccompanying: false, oulinParticipating: false, out var m11), Is.True);
            Assert.That(m11.TryObserveThreeBellsAndEnter(M11PassEntryMethod.LandGateNegotiation), Is.True);
            Assert.That(m11.TryObserveConscriptionAndCoverReturnees(), Is.True);
            Assert.That(m11.TryHearShenLiFogCall(), Is.False);
            Assert.That(m11.TryExtractViaFallbackArtisans(), Is.True);
            Assert.That(m11.TryChooseDivisionPact(M11ShenDivisionPact.MutualConsultAndDivision), Is.False);
            Assert.That(m11.TryCommit(read, write), Is.True);
            Assert.That(m11.CompletedRecord.Value.DivisionPact, Is.EqualTo(M11ShenDivisionPact.NoneShenAbsent));

            // M12: the bell tower opens without her statement.
            Assert.That(M12BellTowerArrival.TryBegin(read, out M12BellTowerArrival tower), Is.True);
            tower.Dispose();
            Assert.That(M12BridgeTruthSession.TryCreateFromSavedFacts(
                read, m03PriorConfession: false, m03SecrecyPromised: false,
                shenLiParticipating: false, linSuPresent: false, out var m12), Is.True);
            Assert.That(m12.TryConfrontLuJun(M12LuConfrontationReply.YouTookTheirRoad), Is.True);
            Assert.That(m12.TryHearStatement(M12StatementFlags.ShenLiHeard), Is.False);
            Assert.That(m12.TryHearStatement(M12StatementFlags.JiangShenHeard), Is.True);
            Assert.That(m12.TryHearStatement(M12StatementFlags.HanAndYiLeiHeard), Is.True);
            Assert.That(m12.TryDecideTruthAndCommit(M12TruthDisclosure.SealTruth, read, write), Is.True);

            // M13: the shipyard crew is read without her.
            Assert.That(M13CompanionPresence.Read(read).ShenLiPresent, Is.False);
            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                M13ApproachRoute.RouteBBellTowerAssault,
                safetyPreparationComplete: false, qiQueWarningGiven: true,
                explicitHighRiskConsent: true, threeBellReverseSignalAgreed: true),
                read, write), Is.True);

            // M14: the final passage runs without her.
            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var m14), Is.True);
            Assert.That(m14.TryResolveRouteBBellTowerAssault(true, M14BorderForceAction.StopAtEscort), Is.True);
            Assert.That(m14.TryVerifyCivilianExit(19, 3, 2), Is.True);
            Assert.That(m14.TrySettleAyuanAndCommit(M14AyuanOutcome.SeverelyInjuredRetired, read, write), Is.True);

            // M15 -> M16: she declined to meet; the epilogue closes on that.
            Assert.That(M16AfternoonArrival.ShenLiStillAround(read), Is.False);
            Assert.That(M15FinalRollCallFacts.TryRecord(new M15FinalRollCallRecord(
                M15RollCallReader.Protagonist,
                M15FinalIdentityResponse.PublicTrueName,
                M15PensionClosure.StoppedAndReconciled,
                M15SteleInscription.CarveConsentedVerifiedNames,
                consentedVerifiedNamesCount: 12,
                xiaoqiCalledByNumberSeventyTwo: false), read, write), Is.True);
            M16RespectAgencyTone tone = M16AfternoonArrival.ResolveClosingTone(read);
            Assert.That(tone, Is.EqualTo(M16RespectAgencyTone.ShenLiDeclinedMeeting));
            Assert.That(M16EpilogueSession.TryCreateFromSavedFacts(
                read, shenLiWillingToMeet: true, tone, out _), Is.False, "Nobody invents a meeting.");
            Assert.That(M16EpilogueSession.TryCreateFromSavedFacts(
                read, shenLiWillingToMeet: false, tone, out var m16), Is.True);
            Assert.That(m16.TryProceedToDesk(), Is.True);
            Assert.That(m16.TryStepOutsideForEvening(), Is.True);
            Assert.That(m16.TryChooseStandingSpotAndCommit(M16StandingSpot.PierSeaBreeze, read, write), Is.True);
            Assert.That(m16.IsCompleted, Is.True);

            // The division never changed on the way.
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision end), Is.True);
            Assert.That(end, Is.EqualTo(M08ShenDivision.SplitPaths));
        }
    }
}
