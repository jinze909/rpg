using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M09BerthTableHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> data)
        {
            return key => data.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedExtraction(Dictionary<string, int> data,
            M07ExecutedRoute executedRoute = M07ExecutedRoute.OfficialHandover,
            M07RouteCostFlags routeCosts = M07RouteCostFlags.HarborSupplyDebt)
        {
            Func<string, int> read = Reader(data);
            Action<string, int> write = (k, v) => data[k] = v;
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
                new M06ReunionRecord(M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(
                new M07ExtractionRecord(
                    executedRoute,
                    M07PumpShutdownState.KeptRunning,
                    routeCosts,
                    boardedFirstBatchCount: 10, lowerLevelEvacuatedCount: 0,
                    M07RusFate.Arrested, M07LedgerState.Preserved,
                    M07LiangChoice.StayOnIsland,
                    M07YidaChoice.HandToInspector, taoJiRescued: false),
                read, write), Is.True);
            // The default fixture follows the earlier M02 stamped-registration route.
            data[M02OfficialDockFacts.LivingRegistrationStampedKey] = 1;
        }

        private static M09BerthTableHost NewHost(
            Transform parent,
            Dictionary<string, int> data,
            Func<bool> inScene = null,
            Func<bool> shenPresent = null,
            Action<string, int> writer = null,
            Func<bool> shipwrightFeePaidInWorld = null)
        {
            return new M09BerthTableHost(
                parent, inScene ?? (() => true),
                shenPresent ?? (() => true),
                () => false, () => 18, () => 23,
                Reader(data), writer ?? ((k, v) => data[k] = v),
                shipwrightFeePaidInWorld);
        }

        internal static void AdvanceBerthOpeningForTableChecks(M09BerthTableView view)
        {
            Assert.That(view, Is.Not.Null);
            if (!view.OpeningExchangePending)
                return;
            Assert.That(view.OpeningContinueButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.OpeningContinueButton.IsInteractable(), Is.True);
            view.OpeningContinueButton.onClick.Invoke();
            Assert.That(view.OpeningExchangePending, Is.False, "The live Continue must finish the exchange.");
        }

        [Test]
        public void OldBerthTableCannotSettleAnIdenticallyReplayedVoyage()
        {
            var root = new GameObject("M09 replayed arrival identity");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M09BerthTableHost oldHost = null;
            M09BerthTableHost newHost = null;
            try
            {
                int previousArrival = read(M05LandingFacts.ArrivalSequenceKey);
                oldHost = NewHost(root.transform, values);
                Assert.That(oldHost.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(oldHost.ActiveView);
                oldHost.ActiveView.HanQiaoButton.onClick.Invoke();

                // The first negotiation stays on screen while M03 starts a
                // new voyage; no old table may settle before arrival.
                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write),
                    Is.True);
                oldHost.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(read(M09BerthTableFacts.ConfirmedKey), Is.Zero);

                // New route, crew, rescued people and table numbers are identical.
                // Only the monotonic M05 arrival identity distinguishes visits.
                SeedVerifiedExtraction(values);
                Assert.That(read(M05LandingFacts.ArrivalSequenceKey),
                    Is.GreaterThan(previousArrival));
                oldHost.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(read(M09BerthTableFacts.ConfirmedKey), Is.Zero);
                Assert.That(oldHost.ActiveView, Is.Not.Null);

                oldHost.Dispose();
                oldHost = null;
                newHost = NewHost(root.transform, values);
                Assert.That(newHost.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(newHost.ActiveView);
                newHost.ActiveView.HanQiaoButton.onClick.Invoke();
                newHost.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(newHost.HasRecordedTable, Is.True);
                Assert.That(newHost.ActiveView, Is.Null);
            }
            finally
            {
                oldHost?.Dispose();
                newHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }


        [Test]
        public void OlinOpeningExchangeIsReadOncePerArrivalWithoutSettlingTheTable()
        {
            var root = new GameObject("M09 Olin opening exchange arrival lifetime");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView.OpeningExchangePending, Is.True);
                Assert.That(host.ActiveView.Summary.text, Does.Contain("Olin:"));

                host.ActiveView.OpeningContinueButton.onClick.Invoke();
                Assert.That(host.ActiveView.OpeningExchangePending, Is.False);
                Assert.That(Reader(values)(M09BerthTableFacts.ConfirmedKey), Is.Zero,
                    "Reading the exchange is presentation only; the berth table is not settled.");

                host.ActiveView.Dispose();
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView.OpeningExchangePending, Is.False);
                Assert.That(host.ActiveView.OpeningContinueButton.gameObject.activeSelf, Is.False);
                Assert.That(host.ActiveView.Summary.text, Does.Not.Contain("Olin:"));
                Assert.That(Reader(values)(M09BerthTableFacts.ConfirmedKey), Is.Zero);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantSceneOpenPreservesOriginalBerthTableAndSettlement()
        {
            ReentrantOpenPreservesOriginalBerthTableAndSettlement(false);
        }

        [Test]
        public void ReentrantPartyOpenPreservesOriginalBerthTableAndSettlement()
        {
            ReentrantOpenPreservesOriginalBerthTableAndSettlement(true);
        }

        private void ReentrantOpenPreservesOriginalBerthTableAndSettlement(bool duringPartyRead)
        {
            var root = new GameObject("M09 reentrant berth table");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            bool attempted = false, nestedOpened = true;
            Func<bool> callback = () =>
            {
                if (!attempted)
                {
                    attempted = true;
                    nestedOpened = host.TryOpen();
                }
                return true;
            };
            try
            {
                host = NewHost(root.transform, values,
                    inScene: duringPartyRead ? null : callback,
                    shenPresent: duringPartyRead ? callback : null);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                Assert.That(attempted, Is.True);
                Assert.That(nestedOpened, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.TryOpen(), Is.False);

                host.ActiveView.HanQiaoButton.onClick.Invoke();
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OpeningExceptionReleasesReservationForRetry()
        {
            var root = new GameObject("M09 opening retry");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            bool fail = true;
            try
            {
                host = NewHost(root.transform, values, shenPresent: () =>
                {
                    if (fail) throw new InvalidOperationException("Party read interrupted");
                    return true;
                });
                Assert.Throws<InvalidOperationException>(() => host.TryOpen());
                Assert.That(host.ActiveView, Is.Null);
                fail = false;
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetirementDuringPartyReadDoesNotPublishBerthTable()
        {
            var root = new GameObject("M09 retired during opening");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values, shenPresent: () =>
                {
                    host.Dispose();
                    return true;
                });
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.Session, Is.Null);
                Assert.That(host.HasRecordedTable, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReplayedArrivalDuringPartyReadRequiresFreshOpen()
        {
            var root = new GameObject("M09 arrival replaced during opening");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            bool replay = true;
            try
            {
                host = NewHost(root.transform, values, shenPresent: () =>
                {
                    if (replay)
                    {
                        replay = false;
                        Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(
                            (key, value) => values[key] = value), Is.True);
                        SeedVerifiedExtraction(values);
                    }
                    return true;
                });
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.HasRecordedTable, Is.False);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetirementDuringInitialFeeReadCannotPublishBerthTable()
        {
            var root = new GameObject("M09 retired during initial fee evidence");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            bool called = false;
            try
            {
                host = NewHost(root.transform, values, shenPresent: () => false,
                    shipwrightFeePaidInWorld: () =>
                    {
                        called = true;
                        host.Dispose();
                        return true;
                    });
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(called, Is.True);
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.Session, Is.Null);
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(host.HasRecordedTable, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void VoyageReplayDuringInitialFeeReadRequiresFreshBerthTable()
        {
            var root = new GameObject("M09 arrival replaced during initial fee evidence");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            var read = Reader(values);
            int oldArrival = read(M05LandingFacts.ArrivalSequenceKey);
            M09BerthTableHost host = null;
            bool replay = true;
            try
            {
                host = NewHost(root.transform, values, shenPresent: () => false,
                    shipwrightFeePaidInWorld: () =>
                    {
                        if (replay)
                        {
                            replay = false;
                            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(
                                (key, value) => values[key] = value), Is.True);
                            SeedVerifiedExtraction(values);
                        }
                        return true;
                    });
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(replay, Is.False);
                Assert.That(read(M05LandingFacts.ArrivalSequenceKey), Is.GreaterThan(oldArrival));
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.Session, Is.Null);
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(host.HasRecordedTable, Is.False);

                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                Assert.That(root.transform.childCount, Is.EqualTo(1));
                host.ActiveView.ShipwrightButton.onClick.Invoke();
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InitialFeeReadExceptionReleasesCanvasAndAllowsRetry()
        {
            var root = new GameObject("M09 fee evidence opening retry");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            bool fail = true;
            try
            {
                host = NewHost(root.transform, values, shenPresent: () => false,
                    shipwrightFeePaidInWorld: () =>
                    {
                        if (fail) throw new InvalidOperationException("Fee read interrupted");
                        return true;
                    });
                Assert.Throws<InvalidOperationException>(() => host.TryOpen());
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.Session, Is.Null);
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(host.HasRecordedTable, Is.False);

                fail = false;
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                Assert.That(root.transform.childCount, Is.EqualTo(1));
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HanQiaoExchangeRequiresEffectiveOfficialRegistration()
        {
            var root = new GameObject("M09 official dock registration gate");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                Assert.That(host.ActiveView.HanQiaoButton.interactable, Is.True);
                host.ActiveView.HanQiaoButton.onClick.Invoke();
                Assert.That(host.Session.NegotiatedExchanges,
                    Is.EqualTo(M09BerthExchangeFlags.HanQiaoCivilianVoyage));
                host.Dispose();
                host = null;

                values[M02OfficialDockFacts.LivingRegistrationStampedKey] = 0;
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                Assert.That(host.ActiveView.HanQiaoButton.interactable, Is.False);
                host.ActiveView.HanQiaoButton.onClick.Invoke();
                Assert.That(host.Session.AddedBerths, Is.Zero);
                Assert.That(host.Session.NegotiatedExchanges,
                    Is.EqualTo(M09BerthExchangeFlags.None));
                host.Dispose();
                host = null;

                values[M02MissingReturnFacts.ApprovalKey] = 1;
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                Assert.That(host.ActiveView.HanQiaoButton.interactable, Is.True);
                host.ActiveView.HanQiaoButton.onClick.Invoke();
                Assert.That(host.Session.NegotiatedExchanges,
                    Is.EqualTo(M09BerthExchangeFlags.HanQiaoCivilianVoyage));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RegistrationChangedWhileTableIsOpenBlocksSettlementUntilRestored()
        {
            var root = new GameObject("M09 official registration live guard");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                host.ActiveView.HanQiaoButton.onClick.Invoke();
                values[M02OfficialDockFacts.LivingRegistrationStampedKey] = 0;
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                values[M02OfficialDockFacts.LivingRegistrationStampedKey] = 1;
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OnlyVerifiedExtractionAndUnconfirmedM09OpenTheTable()
        {
            var root = new GameObject("M09 host prerequisites");
            var values = new Dictionary<string, int>();
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(values, Is.Empty);
                SeedVerifiedExtraction(values);
                values[M09BerthTableFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);
                values[M09BerthTableFacts.ConfirmedKey] = 0;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TornBerthPayloadCannotReopenFreshNegotiationUntilReset()
        {
            var root = new GameObject("M09 torn berth table");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values);
                foreach (string orphanKey in new[]
                {
                    M09BerthTableFacts.PendingSignatureKey,
                    M09BerthTableFacts.TotalBerthsKey,
                    M09BerthTableFacts.PendingNamesKey,
                    M09BerthTableFacts.ExchangesKey,
                    M09BerthTableFacts.RuiyaOutcomeKey,
                    M09BerthTableFacts.QiDebtDisclosedKey,
                    M09BerthTableFacts.ShenReconciledKey,
                    M09BerthTableFacts.ShipwrightFeePaidKey
                })
                {
                    values[orphanKey] = 1;
                    Assert.That(host.TryOpen(), Is.False,
                        "Torn berth payload must not start a new manifest: " + orphanKey);
                    Assert.That(host.ActiveView, Is.Null);
                    Assert.That(M09BerthTableFacts.TryResetForNewVoyage(
                        (key, value) => values[key] = value), Is.True);
                }

                Assert.That(host.TryOpen(), Is.True,
                    "A clean new voyage can still negotiate the second-batch table.");
                Assert.That(host.ActiveView, Is.Not.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NegotiatedCapacityPersistsExactlyOnceWithoutSettlingRuiya()
        {
            var root = new GameObject("M09 host settlement");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            M09BerthTableHost repeat = null;
            try
            {
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                host.ActiveView.QiQueButton.onClick.Invoke();
                host.ActiveView.ShipwrightButton.onClick.Invoke();
                host.ActiveView.ReconcileButton.onClick.Invoke();
                Assert.That(host.Session.CurrentShortfall, Is.Zero);
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M09BerthTableFacts.TryRead(
                    Reader(values), out M09BerthTableRecord? saved), Is.True);
                Assert.That(saved.Value.TotalBerths, Is.EqualTo(23));
                Assert.That(saved.Value.ShenReconciled, Is.True);
                // The table leaves Ruiya to the east-shore crossing.
                Assert.That(values.ContainsKey(M09BerthTableFacts.RuiyaOutcomeKey), Is.False);
                Assert.That(M09BerthTableFacts.CanRecordRuiyaOutcome(Reader(values)), Is.True);
                repeat = NewHost(root.transform, values);
                Assert.That(repeat.TryOpen(), Is.False);
            }
            finally
            {
                repeat?.Dispose();
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChangedLiveSceneCannotSilentlySettle()
        {
            var root = new GameObject("M09 host live guards");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            bool inScene = true, present = true;
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values,
                    () => inScene, () => present);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                host.ActiveView.HanQiaoButton.onClick.Invoke();
                present = false;
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.False);
                present = true;
                inScene = false;
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.False);
                inScene = true;
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedAndAcknowledgedAfterCommitWritesRecoverWithoutDuplicates()
        {
            var root = new GameObject("M09 host interrupted save");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            int failBeforeCommit = 0, committed = 0;
            Action<string, int> unstable = (key, value) =>
            {
                if (key == M09BerthTableFacts.QiDebtDisclosedKey &&
                    failBeforeCommit++ == 0)
                    throw new InvalidOperationException("Write interrupted");
                values[key] = value;
                if (key == M09BerthTableFacts.ConfirmedKey &&
                    value == 1 && ++committed == 1)
                    throw new InvalidOperationException("Commit ack lost");
            };
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values, writer: unstable);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                var button = host.ActiveView.SettleButton;
                Assert.Throws<InvalidOperationException>(() => button.onClick.Invoke());
                Assert.That(host.HasRecordedTable, Is.False);
                Assert.Throws<InvalidOperationException>(() => button.onClick.Invoke());
                Assert.That(host.HasRecordedTable, Is.True);
                Assert.That(committed, Is.EqualTo(1));
                button.onClick.Invoke();
                Assert.That(committed, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PaidShipwrightBerthsRequireStillVerifiedPaymentAtFinalSettlement()
        {
            var root = new GameObject("M09 paid shipwright live world proof");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            Func<string, int> read = Reader(values);
            bool feeVerified = true;
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values,
                    shenPresent: () => false,
                    shipwrightFeePaidInWorld: () => feeVerified);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                host.ActiveView.ShipwrightButton.onClick.Invoke();
                Assert.That(host.Session.ShipwrightFeePaid, Is.True);
                Assert.That(host.Session.ShenLiTwoDayApprenticeLeave, Is.False);

                feeVerified = false;
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(read(M09BerthTableFacts.ConfirmedKey), Is.Zero);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.ActiveView.SettleButton.interactable, Is.True);

                feeVerified = true;
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M09BerthTableFacts.TryRead(
                    read, out M09BerthTableRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ShipwrightFeePaid, Is.True);
                Assert.That(saved.Value.ShenReconciled, Is.False);
                Assert.That(saved.Value.TotalBerths, Is.EqualTo(20));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SettlementSceneEvidenceCannotSaveAfterClosingHost()
        {
            SettlementEvidenceCannotSaveAfterClosingHost(0);
        }

        [Test]
        public void SettlementInitialFeeEvidenceCannotSaveAfterClosingHost()
        {
            SettlementEvidenceCannotSaveAfterClosingHost(1);
        }

        [Test]
        public void SettlementFinalFeeEvidenceCannotSaveAfterClosingHost()
        {
            SettlementEvidenceCannotSaveAfterClosingHost(2);
        }

        private void SettlementEvidenceCannotSaveAfterClosingHost(int closeAtFeeRead)
        {
            var root = new GameObject("M09 settlement evidence teardown");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            bool closeOnRead = false;
            int feeReads = 0, sceneReads = 0;
            try
            {
                host = NewHost(root.transform, values,
                    inScene: () =>
                    {
                        if (closeOnRead)
                        {
                            sceneReads++;
                            if (closeAtFeeRead == 0) host.Dispose();
                        }
                        return true;
                    },
                    shenPresent: () => false,
                    shipwrightFeePaidInWorld: () =>
                    {
                        if (closeOnRead && ++feeReads == closeAtFeeRead)
                            host.Dispose();
                        return true;
                    });
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                host.ActiveView.ShipwrightButton.onClick.Invoke();
                Assert.That(host.Session.ShipwrightFeePaid, Is.True);
                var button = host.ActiveView.SettleButton;
                closeOnRead = true;

                Assert.DoesNotThrow(() => button.onClick.Invoke());
                Assert.That(feeReads, Is.EqualTo(closeAtFeeRead == 2 ? 2 : 1));
                Assert.That(sceneReads, Is.EqualTo(closeAtFeeRead == 1 ? 0 : 1));
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.HasRecordedTable, Is.False);
                Assert.That(Reader(values)(M09BerthTableFacts.PendingSignatureKey), Is.Zero);
                Assert.That(host.Session.IsSettled, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartyEvidenceChangingSceneRequiresFreshSettlement()
        {
            var root = new GameObject("M09 settlement scene change");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            bool inScene = true, leaveDuringRead = false;
            try
            {
                host = NewHost(root.transform, values,
                    inScene: () => inScene,
                    shenPresent: () =>
                    {
                        if (leaveDuringRead) inScene = false;
                        return true;
                    });
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                leaveDuringRead = true;
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.False);
                Assert.That(Reader(values)(M09BerthTableFacts.PendingSignatureKey), Is.Zero);
                Assert.That(host.ActiveView, Is.Not.Null);
                leaveDuringRead = false;
                inScene = true;
                host.ActiveView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetirementDuringSettlementFactReadStopsStaleWrites()
        {
            AssertRetirementOrReplayInsideSettlementFactsStopsStaleWrites(interruption: 0);
        }

        [Test]
        public void VoyageReplayDuringSettlementFactReadStopsStaleWrites()
        {
            AssertRetirementOrReplayInsideSettlementFactsStopsStaleWrites(interruption: 1);
        }

        [Test]
        public void VoyageReplayDuringPendingSignatureWriteStopsFurtherStaleWrites()
        {
            AssertRetirementOrReplayInsideSettlementFactsStopsStaleWrites(interruption: 2);
        }

        private static void AssertRetirementOrReplayInsideSettlementFactsStopsStaleWrites(int interruption)
        {
            var root = new GameObject("M09 settlement fact interruption");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            var read = Reader(values);
            Action<string, int> seedWrite = (key, value) => values[key] = value;
            int originalArrival = read(M05LandingFacts.ArrivalSequenceKey);
            M09BerthTableHost host = null;
            bool armed = false, interrupted = false;
            int attemptedWrites = 0;
            Action interrupt = () =>
            {
                interrupted = true;
                if (interruption == 0) host.Dispose();
                else
                {
                    Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(seedWrite), Is.True);
                    SeedVerifiedExtraction(values);
                }
            };
            try
            {
                host = new M09BerthTableHost(root.transform, () => true, () => true,
                    () => false, () => 18, () => 23,
                    key =>
                    {
                        if (armed && !interrupted && interruption != 2 &&
                            key == M09BerthTableFacts.PendingSignatureKey)
                            interrupt();
                        return read(key);
                    },
                    (key, value) =>
                    {
                        attemptedWrites++;
                        values[key] = value;
                        if (armed && !interrupted && interruption == 2 &&
                            key == M09BerthTableFacts.PendingSignatureKey)
                            interrupt();
                    });
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                // Opening the table records the once-per-arrival notice; count settlement writes only.
                attemptedWrites = 0;
                var oldSession = host.Session;
                armed = true;
                Assert.DoesNotThrow(() => host.ActiveView.SettleButton.onClick.Invoke());
                Assert.That(interrupted, Is.True);
                Assert.That(attemptedWrites, Is.EqualTo(interruption == 2 ? 1 : 0));
                Assert.That(oldSession.IsSettled, Is.False);
                Assert.That(M09BerthTableFacts.HasAnyPersistedFacts(read), Is.EqualTo(interruption == 0),
                    "A retired panel keeps the already-shown notice; a replay reset clears it with the rest of the voyage.");
                if (interruption != 0)
                {
                    Assert.That(read(M05LandingFacts.ArrivalSequenceKey), Is.GreaterThan(originalArrival));
                    host.ActiveView.Dispose();
                    Assert.That(host.TryOpen(), Is.True);
                    AdvanceBerthOpeningForTableChecks(host.ActiveView);
                    host.ActiveView.SettleButton.onClick.Invoke();
                    Assert.That(host.HasRecordedTable, Is.True);
                    Assert.That(host.ActiveView, Is.Null);
                }
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposedHostNeverSavesFromFormerView()
        {
            var root = new GameObject("M09 host disposed");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                var button = host.ActiveView.SettleButton;
                host.Dispose();
                button.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.False);
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        [Test]
        public void ExternalViewDisposalAllowsCleanReopenAndBerthSettlement()
        {
            var root = new GameObject("M09 host external view disposal");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                var firstView = host.ActiveView;
                Assert.That(firstView, Is.Not.Null);

                firstView.Dispose();
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);

                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                var reopenedView = host.ActiveView;
                Assert.That(reopenedView, Is.Not.Null);
                Assert.That(reopenedView, Is.Not.SameAs(firstView));

                reopenedView.HanQiaoButton.onClick.Invoke();
                reopenedView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedViewCanvasAllowsCleanReopenAndBerthSettlement()
        {
            var root = new GameObject("M09 host destroyed view canvas");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                var firstView = host.ActiveView;
                Assert.That(firstView, Is.Not.Null);
                Canvas canvas = firstView.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);

                UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);

                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                var reopenedView = host.ActiveView;
                Assert.That(reopenedView, Is.Not.Null);
                Assert.That(reopenedView, Is.Not.SameAs(firstView));

                reopenedView.HanQiaoButton.onClick.Invoke();
                reopenedView.SettleButton.onClick.Invoke();
                Assert.That(host.HasRecordedTable, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedParentFailsClosedOnTryOpenWithoutThrowing()
        {
            var root = new GameObject("M09 host destroyed parent");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values);
                UnityEngine.Object.DestroyImmediate(root);
                root = null;

                bool opened = true;
                Assert.DoesNotThrow(() => opened = host.TryOpen());
                Assert.That(opened, Is.False);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.HasRecordedTable, Is.False);
            }
            finally
            {
                host?.Dispose();
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EnglishSecondWorldNoticeIsVisibleBeforeOpeningContinueAndDoesNotRepeat()
            => AssertSecondWorldNoticeIsVisibleBeforeOpeningContinueAndDoesNotRepeat(false);

        [Test]
        public void ChineseSecondWorldNoticeIsVisibleBeforeOpeningContinueAndDoesNotRepeat()
            => AssertSecondWorldNoticeIsVisibleBeforeOpeningContinueAndDoesNotRepeat(true);

        private static void AssertSecondWorldNoticeIsVisibleBeforeOpeningContinueAndDoesNotRepeat(bool zh)
        {
            var root = new GameObject("M09 visible notice before opening continue");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            string previousLanguage = RpgUiLocalization.Language;
            M09BerthTableHost host = null;
            try
            {
                var language = zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English;
                RpgUiLocalization.SetLanguage(language);
                var notice = RpgUiLocalization.Get("m09.berth_table.second_world_notice", language);
                var exchange = RpgUiLocalization.Get("m09.berth_table.opening_exchange", language);
                Assert.That(notice, Is.Not.Empty);
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);

                var view = host.ActiveView;
                Assert.That(view.OpeningExchangePending, Is.True);
                Assert.That(view.Summary.text, Does.Contain(exchange).And.Contain(notice));
                Assert.That(view.SettleButton.gameObject.activeSelf, Is.False);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                foreach (var size in new[] { new Vector2Int(960, 540),
                    new Vector2Int(320, 800), new Vector2Int(320, 568) })
                {
                    float aspect = (float)size.x / size.y;
                    view.LayoutForViewportAspect(aspect);
                    Canvas.ForceUpdateCanvases();
                    var summary = view.Summary;
                    var bounds = summary.rectTransform.rect;
                    var settings = summary.GetGenerationSettings(bounds.size);
                    var needed = summary.cachedTextGeneratorForLayout.GetPreferredHeight(summary.text, settings)
                        / summary.pixelsPerUnit;
                    Assert.That(needed, Is.GreaterThan(0f).And.LessThanOrEqualTo(bounds.height + 1f),
                        "The original notice and exchange must both fit at " + aspect);
                    var body = summary.rectTransform;
                    var next = (RectTransform)view.OpeningContinueButton.transform;
                    Assert.That(body.anchoredPosition.y + body.rect.yMin,
                        Is.GreaterThan(next.anchoredPosition.y + next.rect.yMax),
                        "The expanded body cannot obscure Continue.");
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        $"m09-berth-opening-notice-{size.x}x{size.y}-{(zh ? "zh" : "en")}", size.x, size.y);
                }

                view.Dispose(); // No click: the first notice was visible nevertheless.
                Assert.That(host.TryOpen(), Is.True);
                view = host.ActiveView;
                Assert.That(view.OpeningExchangePending, Is.True);
                Assert.That(view.Summary.text, Does.Contain(exchange).And.Not.Contain(notice));
                view.OpeningContinueButton.onClick.Invoke();
                Assert.That(view.OpeningExchangePending, Is.False);
                Assert.That(view.SettleButton.gameObject.activeSelf, Is.True);
                Assert.That(view.Summary.text, Does.Not.Contain(notice));
                Assert.That(Reader(values)(M09BerthTableFacts.ConfirmedKey), Is.Zero);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FirstTableOpenShowsAndRecordsSecondWorldNoticeOnlyOncePerArrival()
        {
            var root = new GameObject("M09 second world notice host");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            string previousLanguage = RpgUiLocalization.Language;
            M09BerthTableHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                const string notice = "A runner brought word that the army had \"borrowed\" a friend's cargo ship near Huilan Pass.";
                // Shen Li is here, so the news is read on the opening page
                // and not repeated in the table body after Continue.
                Assert.That(host.ActiveView.OpeningExchangePending, Is.True);
                Assert.That(host.ActiveView.Summary.text, Does.Contain(notice));
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                Assert.That(host.ActiveView.Summary.text, Does.Not.Contain(notice));
                Assert.That(M09SecondWorldNoticeFacts.TryRead(Reader(values), out bool seen), Is.True);
                Assert.That(seen, Is.True);
                host.ActiveView.Dispose();
                Assert.That(host.TryOpen(), Is.True);
                AdvanceBerthOpeningForTableChecks(host.ActiveView);
                Assert.That(host.ActiveView.Summary.text, Does.Not.Contain(notice));
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HostCarriesVerifiedM07RouteCostsIntoTable()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool zh = language == RpgUiLocalization.Chinese;
                    string heading = RpgUiLocalization.Get(
                        "m09.berth_table.route_costs.heading", language).Replace("{0}", string.Empty);
                    foreach (var (route, costs) in new[]
                    {
                        (M07ExecutedRoute.OfficialHandover, M07RouteCostFlags.HarborSupplyDebt),
                        (M07ExecutedRoute.FallbackOfficialHandover,
                            M07RouteCostFlags.HarborSupplyDebt | M07RouteCostFlags.FallbackTransferCost),
                    })
                    {
                        var root = new GameObject("M09 berth table M07 route costs");
                        var values = new Dictionary<string, int>();
                        SeedVerifiedExtraction(values, route, costs);
                        M09BerthTableHost host = null;
                        try
                        {
                            host = NewHost(root.transform, values);
                            Assert.That(host.TryOpen(), Is.True);
                            M09BerthTableView view = host.ActiveView;
                            Assert.That(host.Session.M07RouteCosts, Is.EqualTo(costs));
                            Assert.That(view.OpeningExchangePending, Is.True);
                            Assert.That(view.Summary.text, Does.Not.Contain(heading),
                                "The Olin/Shen opening page carries no ledger row.");

                            AdvanceBerthOpeningForTableChecks(view);
                            string row = M09BerthTableView.RouteCostRow(costs, zh);
                            Assert.That(row, Does.StartWith(heading));
                            Assert.That(view.Summary.text.Split('\n')[1], Is.EqualTo(row),
                                "The route's bill sits right under the berth summary.");
                            Assert.That(host.Session.TotalBerths, Is.EqualTo(18));
                            Assert.That(host.Session.PendingNames, Is.EqualTo(23));
                            Assert.That(host.Session.CurrentShortfall, Is.EqualTo(5));
                        }
                        finally
                        {
                            host?.Dispose();
                            UnityEngine.Object.DestroyImmediate(root);
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void HostOpensNoLedgerWithoutAVerifiedM07Record()
        {
            var root = new GameObject("M09 berth table without M07");
            var values = new Dictionary<string, int>();
            SeedVerifiedExtraction(values);
            values.Remove(M07ExtractionFacts.ConfirmedKey);
            M09BerthTableHost host = null;
            try
            {
                host = NewHost(root.transform, values);
                Assert.That(host.TryOpen(), Is.False,
                    "Without the M07 record there is no table, so no invented bill.");
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
