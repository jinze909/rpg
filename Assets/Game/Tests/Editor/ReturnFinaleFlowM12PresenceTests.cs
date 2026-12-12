using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class ReturnFinaleFlowM12PresenceTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedThroughM11(Dictionary<string, int> values)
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
                taoJiRescued: true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            values[M02OfficialDockFacts.LivingRegistrationStampedKey] = 1;
            Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                20, 23, M09BerthExchangeFlags.HanQiaoCivilianVoyage,
                false, false), read, write), Is.True);
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                false, false, true), read, write), Is.True);
            Assert.That(M11ReverseRescueFacts.TryRecord(new M11ReverseRescueRecord(
                true, M11PassEntryMethod.LandGateNegotiation, true,
                M11ThirdSquadConscriptionStance.NotInPass,
                M11RescueProvider.FallbackPaidArtisans, 0, false,
                M11ShenDivisionPact.NoneShenAbsent), read, write), Is.True);
        }

        [Test]
        public void FinaleFlowDefaultsM12PresenceConservativelyAndFailsClosedWhenDelegatesAreNull()
        {
            var root = new GameObject("FinaleFlowM12DefaultRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedThroughM11(values);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;

                // Nulling either new delegate must fail closed without throwing or opening M12.
                var nullJiangContext = new ReturnFinaleFlowContext
                {
                    AtBellTowerCamp = () => true,
                    JiangShenPresence = null
                };
                using (var finale = new ReturnFinaleFlowHost(root.transform, nullJiangContext, read, write))
                {
                    Assert.That(finale.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M12BridgeTruth));
                    Assert.That(finale.TryOpenNextStage(), Is.False);
                    Assert.That(finale.ActiveM12Host, Is.Null);
                }

                var nullYiLeiContext = new ReturnFinaleFlowContext
                {
                    AtBellTowerCamp = () => true,
                    YiLeiPresentWithAuthority = null
                };
                using (var finale = new ReturnFinaleFlowHost(root.transform, nullYiLeiContext, read, write))
                {
                    Assert.That(finale.TryOpenNextStage(), Is.False);
                    Assert.That(finale.ActiveM12Host, Is.Null);
                }

                // Default context preserves conservative None / false even when M10 kept Han's ledger confidential.
                var defaultContext = new ReturnFinaleFlowContext
                {
                    AtBellTowerCamp = () => true
                };
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var finale = new ReturnFinaleFlowHost(root.transform, defaultContext, read, write))
                {
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var view = finale.ActiveM12Host.ActiveView;
                    Assert.That(view, Is.Not.Null);

                    view.Pager.FinishAll();
                    view.SomeWantNoMoreWarButton.onClick.Invoke();
                    StringAssert.DoesNotContain("伊蕾能监督移交", view.Pager.FullText);

                    view.Pager.FinishAll();
                    view.HearJiangShenButton.onClick.Invoke();
                    StringAssert.DoesNotContain("姜婶是坐着船来的", view.Pager.FullText);
                    StringAssert.DoesNotContain("托人捎来一封家书", view.Pager.FullText);

                    view.Pager.FinishAll();
                    view.HearHanAndYiLeiButton.onClick.Invoke();
                    StringAssert.DoesNotContain("伊蕾把一叠空白的册页推到桌子中间", view.Pager.FullText);

                    view.Pager.FinishAll();
                    view.WillingKnowersButton.onClick.Invoke();
                    Assert.That(finale.ActiveM12Host.IsCompleted, Is.True);
                    Assert.That(M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? saved), Is.True);
                    Assert.That(saved.Value.JiangShenPresence, Is.EqualTo(M12JiangShenPresence.None));
                    Assert.That(saved.Value.YiLeiPresentWithAuthority, Is.False);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinaleFlowForwardsVerifiedM12JiangShenAndYiLeiContextToViewAndPersistence()
        {
            var root = new GameObject("FinaleFlowM12PositiveRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                // 1. InPerson + YiLeiPresentWithAuthority = true
                var values = new Dictionary<string, int>();
                SeedThroughM11(values);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;

                var positiveContext = new ReturnFinaleFlowContext
                {
                    AtBellTowerCamp = () => true,
                    JiangShenPresence = () => M12JiangShenPresence.InPerson,
                    YiLeiPresentWithAuthority = () => true
                };

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var finale = new ReturnFinaleFlowHost(root.transform, positiveContext, read, write))
                {
                    Assert.That(finale.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M12BridgeTruth));
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var view = finale.ActiveM12Host.ActiveView;
                    Assert.That(view, Is.Not.Null);

                    view.Pager.FinishAll();
                    view.SomeWantNoMoreWarButton.onClick.Invoke();
                    StringAssert.Contains("伊蕾能监督移交", view.Pager.FullText);

                    view.Pager.FinishAll();
                    view.HearJiangShenButton.onClick.Invoke();
                    StringAssert.Contains("姜婶是坐着船来的", view.Pager.FullText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("Aunt Jiang came by boat", view.Pager.FullText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view.Pager.FinishAll();
                    view.HearHanAndYiLeiButton.onClick.Invoke();
                    StringAssert.Contains("伊蕾把一叠空白的册页推到桌子中间", view.Pager.FullText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("Yi Lei pushes a stack of blank ledger pages", view.Pager.FullText);

                    view.Pager.FinishAll();
                    view.WillingKnowersButton.onClick.Invoke();
                    Assert.That(finale.ActiveM12Host.IsCompleted, Is.True);
                    Assert.That(M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? saved), Is.True);
                    Assert.That(saved.Value.JiangShenPresence, Is.EqualTo(M12JiangShenPresence.InPerson));
                    Assert.That(saved.Value.YiLeiPresentWithAuthority, Is.True);
                }

                // 2. LetterDelivered + YiLeiPresentWithAuthority = false
                var letterValues = new Dictionary<string, int>();
                SeedThroughM11(letterValues);
                Func<string, int> readLetter = Reader(letterValues);
                Action<string, int> writeLetter = (k, v) => letterValues[k] = v;

                var letterContext = new ReturnFinaleFlowContext
                {
                    AtBellTowerCamp = () => true,
                    JiangShenPresence = () => M12JiangShenPresence.LetterDelivered,
                    YiLeiPresentWithAuthority = () => false
                };

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var finale = new ReturnFinaleFlowHost(root.transform, letterContext, readLetter, writeLetter))
                {
                    Assert.That(finale.TryOpenNextStage(), Is.True);
                    var view = finale.ActiveM12Host.ActiveView;
                    view.Pager.FinishAll();
                    view.SomeWantNoMoreWarButton.onClick.Invoke();

                    view.Pager.FinishAll();
                    view.HearJiangShenButton.onClick.Invoke();
                    StringAssert.Contains("托人捎来一封家书", view.Pager.FullText);

                    view.Pager.FinishAll();
                    view.HearHanAndYiLeiButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    view.WillingKnowersButton.onClick.Invoke();
                    Assert.That(M12BridgeTruthFacts.TryRead(readLetter, out M12BridgeTruthRecord? saved), Is.True);
                    Assert.That(saved.Value.JiangShenPresence, Is.EqualTo(M12JiangShenPresence.LetterDelivered));
                    Assert.That(saved.Value.YiLeiPresentWithAuthority, Is.False);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
