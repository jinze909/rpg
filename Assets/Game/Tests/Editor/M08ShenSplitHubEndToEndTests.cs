using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The live midgame and finale hosts, played on one save from the M08
    /// evening where Shen Li goes her own way (provisional, 暂定待 John 确认)
    /// to the M16 epilogue's last button. The notice, the roll call and the
    /// epilogue are pressed through their views; the walked town scenes in
    /// between are not part of this run (see KNOWN_ISSUES_LOG).
    /// </summary>
    public sealed class M08ShenSplitHubEndToEndTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void ShenLiSplitsAtTheNoticeAndTheFinaleHostsPlayToTheEndWithoutHer()
        {
            var root = new GameObject("M08 split hub E2E");
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(
                payDeposit: false, M07LiangChoice.ForcedToBoard);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var midgame = new ReturnMidgameFlowHost(
                    root.transform, new ReturnMidgameFlowContext
                    {
                        RealDaybreakObserved = () => true,
                        AtSecondBatchTable = () => true,
                        ShenLiPresentAtTable = () =>
                            M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision d) &&
                            d != M08ShenDivision.SplitPaths,
                        BaseBerths = () => M09WaitingList.DeriveBaseBerths(read),
                        PendingNames = () => M09WaitingList.Derive(read),
                    }, read, write))
                using (var finale = new ReturnFinaleFlowHost(
                    root.transform, new ReturnFinaleFlowContext
                    {
                        AtJingwanAssembly = () => true,
                        ThreeRecordsMatched = () => true,
                        CarriesM02BattleReport = () => true,
                        AtHuilanPass = () => true,
                        ShenLiAccompanying = () => M16AfternoonArrival.ShenLiStillAround(read),
                        OulinParticipating = () => false,
                        AtBellTowerCamp = () => true,
                        M03PriorConfession = () => false,
                        LinSuPresent = () => false,
                        FleetBriefingReady = () => true,
                        SafetyPrepComplete = () => true,
                        CanDepartNow = () => true,
                        AtStraitAction = () => true,
                        ValidSupervisionCredentials = () => true,
                        ValidPortGuarantee = () => true,
                        ThreeOpenDoorBellsRung = () => true,
                        FogRelayCompleted = () => true,
                        ReadCivilianCounts = () => new M14CivilianCounts(12, 2, 1),
                        CeremonyReady = () => true,
                        ConsentedVerifiedNamesCount = () => 12,
                        AtLinchaoAfternoon = () => true,
                        ShenLiWillingToMeet = () => M16AfternoonArrival.ShenLiStillAround(read),
                        ResolveClosingTone = () => M16AfternoonArrival.ResolveClosingTone(read)
                    }, read, write))
                {
                    // M08 workshop, then the notice's evening page: the
                    // question about Uncle Liang, answered by keeping him aboard.
                    Assert.That(midgame.TryOpenNextRequiredStage(), Is.True);
                    Assert.That(midgame.CurrentStage, Is.EqualTo(ReturnMidgameStage.M08WorkshopOrder));
                    M08LinchaoNightTownTests.PayWorkshopDeposit(read, write);
                    Assert.That(midgame.TryOpenNextRequiredStage(), Is.True);
                    Assert.That(midgame.CurrentStage, Is.EqualTo(ReturnMidgameStage.M08FirstWorldNotice));
                    M08FirstWorldNoticeView notice = midgame.ActiveFirstNoticeHost.ActiveView;
                    Assert.That(notice.LiangQuestionPending, Is.True);
                    notice.KeepAboardButton.onClick.Invoke();
                    StringAssert.Contains("下一趟，我不跟你走了。", notice.Evening.text);
                    notice.AskLiangButton.onClick.Invoke();
                    notice.AcknowledgeButton.onClick.Invoke();
                    Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division), Is.True);
                    Assert.That(division, Is.EqualTo(M08ShenDivision.SplitPaths));

                    // M09: the table opens without her.
                    Assert.That(midgame.TryOpenNextRequiredStage(), Is.True);
                    Assert.That(midgame.CurrentStage, Is.EqualTo(ReturnMidgameStage.M09BerthTable));
                    Assert.That(midgame.ActiveBerthTableHost.Session.ShenLiPresent, Is.False);
                    Assert.That(midgame.ActiveBerthTableHost.Session.TryPlayShenReconciliation(), Is.False);
                    M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
                    Assert.That(midgame.TryOpenNextRequiredStage(), Is.False);
                    Assert.That(midgame.CurrentStage, Is.EqualTo(ReturnMidgameStage.ReadyForActThree));

                    // M10.
                    Assert.That(finale.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M10Assembly));
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var m10 = finale.ActiveM10Host.Session;
                    Assert.That(m10.TryObserveWorldNoticeThree(), Is.True);
                    Assert.That(m10.TryReconcileThreeRecords(true), Is.True);
                    Assert.That(m10.TrySecureBattleReportCopy(M10BattleReportSource.CarriedFromM02), Is.True);
                    Assert.That(m10.TryDecideHanLedgerUse(M10HanLedgerUse.KeepConfidential), Is.True);
                    Assert.That(m10.TrySignSupplyContract(M10SupplyContractStatus.SignedFullCoverage), Is.True);
                    Assert.That(m10.TryReceiveBellTowerSeizureReport(), Is.True);
                    Assert.That(m10.TryCommit(read, write), Is.True);

                    // M11: no fog call from her; the artisans bring the returnees out.
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var m11 = finale.ActiveM11Host.Session;
                    Assert.That(m11.ShenLiAccompanying, Is.False);
                    Assert.That(m11.TryObserveThreeBellsAndEnter(M11PassEntryMethod.LandGateNegotiation), Is.True);
                    Assert.That(m11.TryObserveConscriptionAndCoverReturnees(), Is.True);
                    Assert.That(m11.TryHearShenLiFogCall(), Is.False);
                    Assert.That(m11.TryExtractViaFallbackArtisans(), Is.True);
                    Assert.That(m11.TryCommit(read, write), Is.True);

                    // M12: no statement from her.
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var m12 = finale.ActiveM12Host.Session;
                    Assert.That(m12.TryConfrontLuJun(M12LuConfrontationReply.YouTookTheirRoad), Is.True);
                    Assert.That(m12.TryHearStatement(M12StatementFlags.ShenLiHeard), Is.False);
                    Assert.That(m12.TryHearStatement(M12StatementFlags.JiangShenHeard), Is.True);
                    Assert.That(m12.TryHearStatement(M12StatementFlags.HanAndYiLeiHeard), Is.True);
                    Assert.That(m12.TryDecideTruthAndCommit(M12TruthDisclosure.PublishTruth, read, write), Is.True);

                    // M13, M14.
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    Assert.That(M13CompanionPresence.Read(read).ShenLiPresent, Is.False);
                    Assert.That(finale.ActiveM13Host.Session.TryConfirmDeparture(
                        M13ApproachRoute.RouteASupervisedCivilian, read, write), Is.True);
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var m14 = finale.ActiveM14Host.Session;
                    Assert.That(m14.TryResolveRouteASupervisedSquare(
                        validSupervisionCredentials: true,
                        validPortGuarantee: true,
                        luJunDisposition: M14LuJunDisposition.RelievedOfCommand), Is.True);
                    Assert.That(m14.TryVerifyCivilianExit(12, 2, 1), Is.True);
                    Assert.That(m14.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, write), Is.True);

                    // M15, pressed through its view.
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var m15View = finale.ActiveM15Host.ActiveView;
                    m15View.ProtagonistReaderButton.onClick.Invoke();
                    m15View.PublicTrueNameButton.onClick.Invoke();
                    m15View.CarveNamesSteleButton.onClick.Invoke();
                    Assert.That(finale.ActiveM15Host.IsCompleted, Is.True);
                    m15View.Pager.FinishAll();
                    m15View.CloseEndingButton.onClick.Invoke();

                    // M16, pressed through its view: she declined to meet.
                    Assert.That(M16AfternoonArrival.ResolveClosingTone(read),
                        Is.EqualTo(M16RespectAgencyTone.ShenLiDeclinedMeeting));
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var m16View = finale.ActiveM16Host.ActiveView;
                    m16View.ProceedToDeskButton.onClick.Invoke();
                    m16View.StepOutsideButton.onClick.Invoke();
                    m16View.PierButton.onClick.Invoke();
                    m16View.Pager.FinishAll();
                    m16View.CloseEndingButton.onClick.Invoke();
                    Assert.That(finale.TryOpenNextStage(), Is.False);
                    Assert.That(finale.CurrentStage, Is.EqualTo(ReturnFinaleStage.Completed));
                    Assert.That(ReturnStoryProgress.Read(read).StoryFinished, Is.True);
                    Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision end), Is.True);
                    Assert.That(end, Is.EqualTo(M08ShenDivision.SplitPaths));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
