using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class ReturnMidgameFlowHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedM07(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(new M07ExtractionRecord(
                M07ExecutedRoute.OfficialHandover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.HarborSupplyDebt,
                boardedFirstBatchCount: 10,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: false), read, write), Is.True);
            // M07 ends when the voyage home closes its roster; M08 waits for it.
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
        }

        [Test]
        public void UnobservedDaybreakAndUnknownBerthsNeverInventMidgameProgress()
        {
            var root = new GameObject("Unobserved midgame handoffs");
            var values = new Dictionary<string, int>();
            SeedM07(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            var context = new ReturnMidgameFlowContext();

            try
            {
                using (var flow = new ReturnMidgameFlowHost(root.transform, context, read, write))
                {
                    var winch = new M08FirstWinchOrderSession();
                    Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
                    Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
                    Assert.That(winch.TryAssemble(), Is.True);
                    Assert.That(winch.TryTightenCable(), Is.True);
                    Assert.That(winch.TryTestLift(), Is.True);
                    Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);

                    Assert.That(flow.CanOpenOptionalDockTruth(), Is.False);
                    Assert.That(flow.EvaluateNextRequiredStage(),
                        Is.EqualTo(ReturnMidgameStage.M08FirstWorldNotice));
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.False);
                    context.RealDaybreakObserved = null;
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.False);

                    // Once notice is genuinely recorded, zero/unknown berth
                    // counts still cannot open a fictional rescue negotiation.
                    Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
                    Assert.That(flow.EvaluateNextRequiredStage(),
                        Is.EqualTo(ReturnMidgameStage.M09BerthTable));
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.False);
                    context.AtSecondBatchTable = () => true;
                    context.BaseBerths = null;
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.False);
                    Assert.That(flow.HasActiveHost, Is.False);
                    Assert.That(root.transform.childCount, Is.Zero);
                    Assert.That(read(M09BerthTableFacts.ConfirmedKey), Is.Zero);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FailsClosedBeforeM07AndAdvancesM08ThroughM09WithoutRequiringDockTruth()
        {
            var root = new GameObject("MidgameFlowChainRoot");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            try
            {
                var ctx = new ReturnMidgameFlowContext
                {
                    ShenLiPresentAtDock = () => false,
                    RealDaybreakObserved = () => true,
                    AtSecondBatchTable = () => true,
                    ShenLiPresentAtTable = () => true,
                    BaseBerths = () => 14,
                    PendingNames = () => 23,
                };
                using (var flow = new ReturnMidgameFlowHost(root.transform, ctx, read, write))
                {
                    Assert.That(flow.EvaluateNextRequiredStage(), Is.EqualTo(ReturnMidgameStage.None));
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.False);

                    SeedM07(values);
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnMidgameStage.M08WorkshopOrder));
                    Assert.That(flow.ActiveWorkshopHost, Is.Not.Null);

                    // Complete workshop deposit.
                    var winch = new M08FirstWinchOrderSession();
                    Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
                    Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
                    Assert.That(winch.TryAssemble(), Is.True);
                    Assert.That(winch.TryTightenCable(), Is.True);
                    Assert.That(winch.TryTestLift(), Is.True);
                    Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);

                    // Optional dock truth is unavailable when Shen Li is absent, yet M08 First World Notice proceeds cleanly.
                    Assert.That(flow.CanOpenOptionalDockTruth(), Is.False);
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnMidgameStage.M08FirstWorldNotice));
                    Assert.That(flow.ActiveFirstNoticeHost, Is.Not.Null);

                    Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);

                    // Advance to M09 Berth Table.
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.True);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnMidgameStage.M09BerthTable));
                    Assert.That(flow.ActiveBerthTableHost, Is.Not.Null);

                    Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                        20, 23, M09BerthExchangeFlags.HanQiaoCivilianVoyage,
                        false, false), read, write), Is.True);

                    Assert.That(flow.TryOpenNextRequiredStage(), Is.False);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnMidgameStage.ReadyForActThree));
                    Assert.That(flow.HasActiveHost, Is.False);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PaidShipwrightProofFlowsThroughMidgameContextAndIsRecheckedAtSettlement()
        {
            var root = new GameObject("MidgameFlow paid shipwright proof");
            var values = new Dictionary<string, int>();
            SeedM07(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool feeVerified = false;

            try
            {
                var context = new ReturnMidgameFlowContext
                {
                    RealDaybreakObserved = () => true,
                    AtSecondBatchTable = () => true,
                    ShenLiPresentAtTable = () => false,
                    QiDebtAlreadyKnown = () => true,
                    BaseBerths = () => 18,
                    PendingNames = () => 23,
                    ShipwrightFeePaidInWorld = () => feeVerified
                };

                using (var flow = new ReturnMidgameFlowHost(
                    root.transform, context, read, write))
                {
                    var winch = new M08FirstWinchOrderSession();
                    Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
                    Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
                    Assert.That(winch.TryAssemble(), Is.True);
                    Assert.That(winch.TryTightenCable(), Is.True);
                    Assert.That(winch.TryTestLift(), Is.True);
                    Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
                    Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);

                    // The M08 workshop deposit is not proof of the separate M09 shipyard fee.
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.True);
                    var host = flow.ActiveBerthTableHost;
                    Assert.That(host, Is.Not.Null);
                    Assert.That(host.ActiveView.ShipwrightButton.gameObject.activeSelf, Is.False);
                    host.ActiveView.ShipwrightButton.onClick.Invoke();
                    Assert.That(host.Session.ShipwrightFeePaid, Is.False);

                    feeVerified = true;
                    host.ActiveView.Refresh();
                    Assert.That(host.ActiveView.ShipwrightButton.gameObject.activeSelf, Is.True);
                    feeVerified = false;
                    host.ActiveView.ShipwrightButton.onClick.Invoke();
                    Assert.That(host.Session.ShipwrightFeePaid, Is.False);

                    feeVerified = true;
                    host.ActiveView.ShipwrightButton.onClick.Invoke();
                    Assert.That(host.Session.ShipwrightFeePaid, Is.True);
                    feeVerified = false;
                    host.ActiveView.SettleButton.onClick.Invoke();
                    Assert.That(read(M09BerthTableFacts.ConfirmedKey), Is.Zero);
                    Assert.That(host.ActiveView, Is.Not.Null);

                    feeVerified = true;
                    host.ActiveView.SettleButton.onClick.Invoke();
                    Assert.That(M09BerthTableFacts.TryRead(
                        read, out M09BerthTableRecord? saved), Is.True);
                    Assert.That(saved.HasValue, Is.True);
                    Assert.That(saved.Value.ShipwrightFeePaid, Is.True);
                    Assert.That(saved.Value.ShenReconciled, Is.False);
                    Assert.That(saved.Value.TotalBerths, Is.EqualTo(20));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OptionalNightCrossingRequiresM09TableAndLiveSceneEvidenceWithoutBlockingActThree()
        {
            var root = new GameObject("MidgameFlow optional night crossing");
            var values = new Dictionary<string, int>();
            SeedM07(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            int presenceReads = 0;
            var context = new ReturnMidgameFlowContext
            {
                RealDaybreakObserved = () => true,
                AtSecondBatchTable = () => true,
                ShenLiPresentAtTable = () => false,
                QiDebtAlreadyKnown = () => true,
                BaseBerths = () => 18,
                PendingNames = () => 23,
                NightFerryReady = () => true,
                NightFerryAvailableBerths = () => 3,
                ObservedRuiyaHouseholdSize = () => 3,
                ConfirmRuiyaActuallyBoarded = count => count == 3,
                CommitRuiyaOutcome = session => session != null && session.IsComplete,
                ShenLiPresentAtJetty = () => { presenceReads++; return true; }
            };

            try
            {
                using (var flow = new ReturnMidgameFlowHost(root.transform, context, read, write))
                {
                    var winch = new M08FirstWinchOrderSession();
                    Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
                    Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
                    Assert.That(winch.TryAssemble(), Is.True);
                    Assert.That(winch.TryTightenCable(), Is.True);
                    Assert.That(winch.TryTestLift(), Is.True);
                    Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
                    Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
                    Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                        20, 23, M09BerthExchangeFlags.HanQiaoCivilianVoyage,
                        false, false), read, write), Is.True);

                    Assert.That(flow.EvaluateNextRequiredStage(),
                        Is.EqualTo(ReturnMidgameStage.ReadyForActThree),
                        "The night crossing remains optional, not a required M10 gate.");
                    Assert.That(flow.CanOpenOptionalNightCrossing(), Is.True);
                    Assert.That(flow.TryOpenOptionalNightCrossing(), Is.True);
                    Assert.That(flow.CurrentStage,
                        Is.EqualTo(ReturnMidgameStage.M09EastShoreNightCrossing));
                    Assert.That(flow.ActiveNightCrossingHost, Is.Not.Null);
                    Assert.That(flow.ActiveNightCrossingHost.ActiveView, Is.Not.Null);
                    var crossingView = flow.ActiveNightCrossingHost.ActiveView;
                    for (int i = 0; i < 3; i++)
                    {
                        crossingView.Pager.FinishAll();
                        crossingView.ListenOrProceedButton.onClick.Invoke();
                    }
                    bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                    StringAssert.Contains(chinese
                        ? "沈砾：“蕊亚，这班船，你们走不走？”"
                        : "Shen Li: “Ruiya, are you taking this boat?”",
                        crossingView.Pager.FullText);
                    StringAssert.DoesNotContain(chinese
                        ? "你：“蕊亚，这班船，你们走不走？”"
                        : "You: “Ruiya, are you taking this boat?”",
                        crossingView.Pager.FullText);
                    Assert.That(presenceReads, Is.EqualTo(1),
                        "The flow forwards one scene snapshot; the view must not reread live party state.");

                    flow.Dispose();
                    Assert.That(flow.ActiveNightCrossingHost, Is.Null);
                    Assert.That(root.transform.childCount, Is.Zero);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OptionalNightCrossingFailsClosedWithoutLiveBoardingEvidenceAndRemainsOptional()
        {
            var root = new GameObject("MidgameFlow optional night crossing");
            var values = new Dictionary<string, int>();
            SeedM07(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            var context = new ReturnMidgameFlowContext
            {
                RealDaybreakObserved = () => true,
                AtSecondBatchTable = () => true,
                ShenLiPresentAtTable = () => false,
                QiDebtAlreadyKnown = () => true,
                BaseBerths = () => 18,
                PendingNames = () => 23,
                NightFerryReady = () => true,
                NightFerryAvailableBerths = () => 3,
                ObservedRuiyaHouseholdSize = () => 3,
                ConfirmRuiyaActuallyBoarded = count => count == 3,
                CommitRuiyaOutcome = _ => true,
                ShenLiPresentAtJetty = () => false
            };

            try
            {
                using (var flow = new ReturnMidgameFlowHost(root.transform, context, read, write))
                {
                    var winch = new M08FirstWinchOrderSession();
                    Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
                    Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
                    Assert.That(winch.TryAssemble(), Is.True);
                    Assert.That(winch.TryTightenCable(), Is.True);
                    Assert.That(winch.TryTestLift(), Is.True);
                    Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
                    Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
                    Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                        20, 23, M09BerthExchangeFlags.HanQiaoCivilianVoyage,
                        false, false), read, write), Is.True);

                    Assert.That(flow.EvaluateNextRequiredStage(),
                        Is.EqualTo(ReturnMidgameStage.ReadyForActThree));
                    var presence = context.ShenLiPresentAtJetty;
                    context.ShenLiPresentAtJetty = null;
                    Assert.That(flow.CanOpenOptionalNightCrossing(), Is.False,
                        "Missing jetty attendance must fail closed without blocking M10.");
                    Assert.That(flow.EvaluateNextRequiredStage(),
                        Is.EqualTo(ReturnMidgameStage.ReadyForActThree));
                    context.ShenLiPresentAtJetty = presence;
                    var confirmBoarding = context.ConfirmRuiyaActuallyBoarded;
                    context.ConfirmRuiyaActuallyBoarded = null;
                    Assert.That(flow.CanOpenOptionalNightCrossing(), Is.False);
                    Assert.That(flow.TryOpenOptionalNightCrossing(), Is.False);
                    context.ConfirmRuiyaActuallyBoarded = confirmBoarding;
                    var commitOutcome = context.CommitRuiyaOutcome;
                    context.CommitRuiyaOutcome = null;
                    Assert.That(flow.CanOpenOptionalNightCrossing(), Is.False);
                    context.CommitRuiyaOutcome = commitOutcome;
                    Assert.That(flow.EvaluateNextRequiredStage(),
                        Is.EqualTo(ReturnMidgameStage.ReadyForActThree),
                        "Missing scene evidence must not block M10.");

                    context.ConfirmRuiyaActuallyBoarded = count => count == 3;
                    context.ObservedRuiyaHouseholdSize = () => 0;
                    Assert.That(flow.TryOpenOptionalNightCrossing(), Is.False,
                        "An unobserved household count must fail closed.");

                    context.ObservedRuiyaHouseholdSize = () => 3;
                    Assert.That(flow.TryOpenOptionalNightCrossing(), Is.True);
                    Assert.That(flow.CurrentStage,
                        Is.EqualTo(ReturnMidgameStage.M09EastShoreNightCrossing));
                    Assert.That(flow.ActiveNightCrossingHost, Is.Not.Null);
                    Assert.That(flow.ActiveNightCrossingHost.ActiveView, Is.Not.Null);
                    var crossingView = flow.ActiveNightCrossingHost.ActiveView;
                    for (int i = 0; i < 3; i++)
                    {
                        crossingView.Pager.FinishAll();
                        crossingView.ListenOrProceedButton.onClick.Invoke();
                    }
                    bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                    StringAssert.Contains(chinese
                        ? "你：“蕊亚，这班船，你们走不走？”"
                        : "You: “Ruiya, are you taking this boat?”",
                        crossingView.Pager.FullText);
                    StringAssert.DoesNotContain(chinese
                        ? "沈砾：“蕊亚，这班船，你们走不走？”"
                        : "Shen Li: “Ruiya, are you taking this boat?”",
                        crossingView.Pager.FullText);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OptionalDockTruthOpensAfterWorkshopDepositWhenShenLiPresentAndDisposesCleanly()
        {
            var root = new GameObject("MidgameFlowDockRoot");
            var values = new Dictionary<string, int>();
            SeedM07(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);

            try
            {
                var flow = new ReturnMidgameFlowHost(
                    root.transform, new ReturnMidgameFlowContext
                    {
                        ShenLiPresentAtDock = () => true
                    }, read, write);
                Assert.That(flow.CanOpenOptionalDockTruth(), Is.True);
                Assert.That(flow.TryOpenOptionalDockTruth(), Is.True);
                Assert.That(flow.CurrentStage, Is.EqualTo(ReturnMidgameStage.M08OptionalDockTruth));
                var dockHost = flow.ActiveDockTruthHost;
                Assert.That(dockHost, Is.Not.Null);
                Assert.That(dockHost.IsDisposed, Is.False);

                flow.Dispose();
                Assert.That(flow.IsDisposed, Is.True);
                Assert.That(dockHost.IsDisposed, Is.True);
                Assert.That(flow.TryOpenNextRequiredStage(), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
