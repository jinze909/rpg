using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RC04DingYueReefHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedM08RosterCasesAvailable(Dictionary<string, int> values)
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

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
        }

        [Test]
        public void HostCannotOpenBeforeM08FirstNoticeOrWhenConfirmedKeyNonZero()
        {
            var root = new GameObject("RC04 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC04DingYueReefHost host = null;
            try
            {
                host = new RC04DingYueReefHost(
                    root.transform, () => true, _ => true, read, write);
                Assert.That(host.TryOpenListening(), Is.False);
                Assert.That(host.ActiveListeningView, Is.Null);

                SeedM08RosterCasesAvailable(values);
                values[RC04DingYueReefFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpenListening(), Is.False);

                values[RC04DingYueReefFacts.ConfirmedKey] = 0;
                Assert.That(host.TryOpenListening(), Is.True);
                Assert.That(host.TryOpenListening(), Is.False);
                Assert.That(host.ActiveListeningView, Is.Not.Null);
                Assert.That(host.ActiveResolutionView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TornUnconfirmedReefOutcomeCannotReopenAsFreshListeningEncounter()
        {
            var root = new GameObject("RC04 torn reef record");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            RC04DingYueReefHost host = null;
            try
            {
                host = new RC04DingYueReefHost(root.transform,
                    () => true, _ => true, read, write);
                foreach (string orphanedKey in new[]
                {
                    RC04DingYueReefFacts.PendingSignatureKey,
                    RC04DingYueReefFacts.RoundsCompletedKey,
                    RC04DingYueReefFacts.AyuanSongUsedKey,
                    RC04DingYueReefFacts.ResolutionKey,
                    RC04DingYueReefFacts.DecoyPreparedKey
                })
                {
                    values[orphanedKey] = 1;
                    Assert.That(host.TryOpenListening(), Is.False,
                        "Partially persisted reef outcomes cannot restart the story: " + orphanedKey);
                    Assert.That(host.ActiveListeningView, Is.Null);
                    values[orphanedKey] = 0;
                }

                Assert.That(host.TryOpenListening(), Is.True,
                    "A genuinely clean voyage may start fog listening.");
                Assert.That(host.ActiveListeningView, Is.Not.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ListeningHandoffRequiresVerifiedApproachAndTransitionsToResolutionView()
        {
            var root = new GameObject("RC04 host handoff");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool boatReady = false;
            RC04DingYueReefHost host = null;
            try
            {
                host = new RC04DingYueReefHost(
                    root.transform, () => boatReady, _ => true, read, write);
                Assert.That(host.TryOpenListening(), Is.True);
                var listening = host.ActiveListeningView;
                for (int i = 0; i < 3; i++)
                    listening.SlowEchoButton.onClick.Invoke();

                listening.ApproachButton.onClick.Invoke();
                Assert.That(host.ApproachConfirmed, Is.False);
                Assert.That(host.ActiveListeningView, Is.Not.Null);
                Assert.That(host.ActiveResolutionView, Is.Null);

                boatReady = true;
                listening.ApproachButton.onClick.Invoke();
                Assert.That(host.ApproachConfirmed, Is.True);
                Assert.That(host.ActiveListeningView, Is.Null);
                Assert.That(host.ActiveResolutionView, Is.Not.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ApproachHandoffRejectsLostOwnershipOrTideWindow_Dispose()
        {
            ApproachHandoffRejectsLostOwnershipOrTideWindow("dispose");
        }

        [Test]
        public void ApproachHandoffRejectsLostOwnershipOrTideWindow_Arrival()
        {
            ApproachHandoffRejectsLostOwnershipOrTideWindow("arrival");
        }

        [Test]
        public void ApproachHandoffRejectsLostOwnershipOrTideWindow_Window()
        {
            ApproachHandoffRejectsLostOwnershipOrTideWindow("window");
        }

        [Test]
        public void ApproachHandoffRejectsLostOwnershipOrTideWindow_Retire()
        {
            ApproachHandoffRejectsLostOwnershipOrTideWindow("retire");
        }

        private void ApproachHandoffRejectsLostOwnershipOrTideWindow(string interruption)
        {
            var root = new GameObject("RC04 interrupted approach");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            var raw = Reader(values);
            bool armed = false;
            bool interrupted = false;
            bool boatReady = true;
            int writes = 0;
            RC04DingYueReefHost host = null;
            RC04ReefListeningView original = null;
            try
            {
                host = new RC04DingYueReefHost(root.transform, () =>
                {
                    if (armed && !interrupted && interruption == "dispose")
                    {
                        interrupted = true;
                        host.Dispose();
                    }
                    return boatReady;
                }, _ => true, key =>
                {
                    int value = raw(key);
                    if (armed && !interrupted && interruption != "dispose" &&
                        key != M05LandingFacts.ArrivalSequenceKey)
                    {
                        interrupted = true;
                        if (interruption == "arrival")
                            values[M05LandingFacts.ArrivalSequenceKey] =
                                raw(M05LandingFacts.ArrivalSequenceKey) + 1;
                        else if (interruption == "window")
                            boatReady = false;
                        else
                            original.Dispose();
                    }
                    return value;
                }, (key, value) => { writes++; values[key] = value; });

                Assert.That(host.TryOpenListening(), Is.True);
                original = host.ActiveListeningView;
                for (int i = 0; i < 3; i++)
                    original.SlowEchoButton.onClick.Invoke();

                Assert.That(host.Session.TidalWindowLocated, Is.True);
                armed = true;
                Assert.DoesNotThrow(() => original.ApproachButton.onClick.Invoke());
                Assert.That(interrupted, Is.True);
                Assert.That(host.ApproachConfirmed, Is.False);
                Assert.That(host.ActiveResolutionView, Is.Null);
                Assert.That(writes, Is.Zero);

                if (interruption == "dispose")
                {
                    Assert.That(host.IsDisposed, Is.True);
                    Assert.That(host.ActiveListeningView, Is.Null);
                }
                else if (interruption == "retire")
                {
                    Assert.That(host.ActiveListeningView, Is.Null);
                    Assert.That(host.TryOpenListening(), Is.True);
                    Assert.That(host.ActiveListeningView, Is.Not.SameAs(original));
                    Assert.That(host.Session.TidalWindowLocated, Is.True);
                    host.ActiveListeningView.ApproachButton.onClick.Invoke();
                    Assert.That(host.ActiveResolutionView, Is.Not.Null);
                }
                else if (interruption == "arrival")
                {
                    Assert.That(host.ActiveListeningView, Is.SameAs(original));
                    original.ApproachButton.onClick.Invoke();
                    Assert.That(host.ActiveResolutionView, Is.Null);
                    original.Dispose();
                    Assert.That(host.TryOpenListening(), Is.False,
                        "Changing only the arrival sequence invalidates the signed upstream facts.");
                    Assert.That(host.ActiveListeningView, Is.Null);

                    // Simulate loading a coherent later voyage, not a torn
                    // save with just its arrival identity changed. Rebuild the
                    // real upstream facts while retaining monotonic identities.
                    int nextArrival = raw(M05LandingFacts.ArrivalSequenceKey);
                    int previousSailing = raw(M04DepartureFacts.SailingSequenceKey);
                    values.Clear();
                    values[M05LandingFacts.ArrivalSequenceKey] = nextArrival - 1;
                    values[M04DepartureFacts.SailingSequenceKey] = previousSailing;
                    SeedM08RosterCasesAvailable(values);
                    Assert.That(raw(M05LandingFacts.ArrivalSequenceKey), Is.EqualTo(nextArrival));
                    Assert.That(host.TryOpenListening(), Is.True);
                    Assert.That(host.ActiveListeningView, Is.Not.SameAs(original));
                    Assert.That(host.Session.CompletedListeningRounds, Is.Zero);
                }
                else
                {
                    Assert.That(host.ActiveListeningView, Is.SameAs(original));
                    boatReady = true;
                    original.ApproachButton.onClick.Invoke();
                    Assert.That(host.ApproachConfirmed, Is.True);
                    Assert.That(host.ActiveResolutionView, Is.Not.Null);
                }
                Assert.That(writes, Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EndToEndDecoyAmbushPersistsOnceAndBlocksReopen()
        {
            var root = new GameObject("RC04 host decoy");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC04DingYueReefHost host = null;
            RC04DingYueReefHost duplicate = null;
            try
            {
                host = new RC04DingYueReefHost(
                    root.transform,
                    () => true,
                    res => res == RC04Resolution.KillMimicBeastWithPreparedDecoy,
                    read,
                    write);
                Assert.That(host.TryOpenListening(), Is.True);
                for (int i = 0; i < 3; i++)
                    host.ActiveListeningView.SlowEchoButton.onClick.Invoke();
                host.ActiveListeningView.ApproachButton.onClick.Invoke();

                Assert.That(host.Session.TryPrepareConsentedDecoyAmbush(
                    true, true, true, true), Is.True);
                Assert.That(host.Session.TryConfirmDecoyBeastDefeat(true), Is.True);
                host.ActiveResolutionView.Refresh();
                Assert.That(host.ActiveResolutionView.DecoyKillButton.interactable, Is.True);

                host.ActiveResolutionView.DecoyKillButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveResolutionView, Is.Null);
                Assert.That(RC04DingYueReefFacts.TryRead(read, out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Resolution,
                    Is.EqualTo(RC04Resolution.KillMimicBeastWithPreparedDecoy));

                duplicate = new RC04DingYueReefHost(
                    root.transform, () => true, _ => true, read, write);
                Assert.That(duplicate.TryOpenListening(), Is.False);
            }
            finally
            {
                duplicate?.Dispose();
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedSaveAndCommitThenThrowRecoverWithoutDuplicateWrites()
        {
            var root = new GameObject("RC04 host retry");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == RC04DingYueReefFacts.ResolutionKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == RC04DingYueReefFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            RC04DingYueReefHost host = null;
            try
            {
                host = new RC04DingYueReefHost(
                    root.transform, () => true, _ => true, read, unstable);
                Assert.That(host.TryOpenListening(), Is.True);
                for (int i = 0; i < 3; i++)
                    host.ActiveListeningView.SlowEchoButton.onClick.Invoke();
                host.ActiveListeningView.ApproachButton.onClick.Invoke();

                var resolutionView = host.ActiveResolutionView;
                Assert.Throws<InvalidOperationException>(() =>
                    resolutionView.BringDingYueButton.onClick.Invoke());
                Assert.That(host.IsResolved, Is.False);
                Assert.That(host.ActiveResolutionView, Is.Not.Null);

                Assert.Throws<InvalidOperationException>(() =>
                    resolutionView.BringDingYueButton.onClick.Invoke());
                Assert.That(host.IsResolved, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                resolutionView.BringDingYueButton.onClick.Invoke();
                Assert.That(confirmCommits, Is.EqualTo(1));
                Assert.That(host.ActiveResolutionView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CompetingConfirmedReefResultWithSameButtonCannotBeAcknowledged()
        {
            var root = new GameObject("RC04 competing reef evidence");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            RC04DingYueReefHost host = null;
            int confirmedWrites = 0;
            Action<string, int> tracked = (key, value) =>
            {
                write(key, value);
                if (key == RC04DingYueReefFacts.ConfirmedKey && value == 1)
                    confirmedWrites++;
            };
            try
            {
                host = new RC04DingYueReefHost(root.transform,
                    () => true, _ => true, read, tracked);
                Assert.That(host.TryOpenListening(), Is.True);
                for (int i = 0; i < 3; i++)
                    host.ActiveListeningView.SlowEchoButton.onClick.Invoke();
                host.ActiveListeningView.ApproachButton.onClick.Invoke();
                Assert.That(host.ActiveResolutionView, Is.Not.Null);
                Assert.That(host.Session.AyuanSongPlayed, Is.False);

                // A competing save used A Yuan's song but selected the same
                // Bring Ding Yue Back button. This panel never heard the song.
                Assert.That(RC04DingYueReefFacts.TryRecord(
                    new RC04ReefRecord(3, true, RC04Resolution.BringDingYueBack),
                    read, tracked), Is.True);
                Assert.That(confirmedWrites, Is.EqualTo(1));
                host.ActiveResolutionView.Refresh();
                host.ActiveResolutionView.BringDingYueButton.onClick.Invoke();
                Assert.That(host.ActiveResolutionView, Is.Not.Null,
                    "A different strategy cannot be acknowledged as ours.");
                Assert.That(host.Session.IsResolved, Is.False);
                Assert.That(confirmedWrites, Is.EqualTo(1));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReefResolutionRequiresLiveEvidenceDuringFactCallbacks_Arrival()
        {
            ReefResolutionRequiresLiveEvidenceDuringFactCallbacks("arrival");
        }

        [Test]
        public void ReefResolutionRequiresLiveEvidenceDuringFactCallbacks_Proof()
        {
            ReefResolutionRequiresLiveEvidenceDuringFactCallbacks("proof");
        }

        [Test]
        public void ReefResolutionRequiresLiveEvidenceDuringFactCallbacks_Retired()
        {
            ReefResolutionRequiresLiveEvidenceDuringFactCallbacks("retired");
        }

        private void ReefResolutionRequiresLiveEvidenceDuringFactCallbacks(string loss)
        {
            var root = new GameObject("RC04 live settlement");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            var originalRead = Reader(values);
            bool proof = true;
            bool armed = false;
            bool lost = false;
            int writes = 0;
            RC04DingYueReefHost host = null;
            Func<string, int> read = key =>
            {
                int value = originalRead(key);
                if (armed && !lost && key == RC04DingYueReefFacts.ConfirmedKey)
                {
                    if (loss == "arrival")
                    {
                        values[M05LandingFacts.ArrivalSequenceKey] =
                            originalRead(M05LandingFacts.ArrivalSequenceKey) + 1;
                        lost = true;
                    }
                    else if (loss == "retired")
                    {
                        lost = true;
                        host.ActiveResolutionView.Dispose();
                    }
                }
                return value;
            };
            Action<string, int> write = (key, value) =>
            {
                writes++;
                values[key] = value;
                if (armed && !lost && loss == "proof" &&
                    key == RC04DingYueReefFacts.PendingSignatureKey)
                {
                    proof = false;
                    lost = true;
                }
            };

            try
            {
                host = new RC04DingYueReefHost(root.transform, () => true,
                    res => res != RC04Resolution.BringDingYueBack || proof, read, write);
                Assert.That(host.TryOpenListening(), Is.True);
                for (int i = 0; i < 3; i++)
                    host.ActiveListeningView.SlowEchoButton.onClick.Invoke();
                host.ActiveListeningView.ApproachButton.onClick.Invoke();
                var view = host.ActiveResolutionView;
                Assert.That(view.BringDingYueButton.interactable, Is.True);

                armed = true;
                view.BringDingYueButton.onClick.Invoke();
                Assert.That(lost, Is.True);
                Assert.That(originalRead(RC04DingYueReefFacts.ConfirmedKey), Is.Zero);
                Assert.That(writes, Is.EqualTo(loss == "proof" ? 1 : 0));
                Assert.That(host.IsResolved, Is.False);

                if (loss == "retired")
                {
                    Assert.That(host.ActiveResolutionView, Is.Null);
                    return;
                }

                Assert.That(host.ActiveResolutionView, Is.SameAs(view));
                if (loss == "arrival")
                {
                    view.BringDingYueButton.onClick.Invoke();
                    Assert.That(writes, Is.Zero);
                    Assert.That(host.IsResolved, Is.False);
                    return;
                }

                int signature = originalRead(RC04DingYueReefFacts.PendingSignatureKey);
                Assert.That(signature, Is.Not.Zero);
                view.BeaconButton.onClick.Invoke();
                Assert.That(writes, Is.EqualTo(1));
                Assert.That(originalRead(RC04DingYueReefFacts.PendingSignatureKey), Is.EqualTo(signature));
                Assert.That(originalRead(RC04DingYueReefFacts.ConfirmedKey), Is.Zero);
                proof = true;
                view.Refresh();
                view.BringDingYueButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveResolutionView, Is.Null);
                Assert.That(RC04DingYueReefFacts.TryRead(originalRead, out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC04Resolution.BringDingYueBack));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MidFlowConditionRevocationAndDisposePreventUnverifiedCommits()
        {
            var root = new GameObject("RC04 host guards");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool patrolReady = true;
            RC04DingYueReefHost host = null;
            try
            {
                host = new RC04DingYueReefHost(
                    root.transform,
                    () => true,
                    res => res == RC04Resolution.LeaveWithSignalBeacon && patrolReady,
                    read,
                    write);
                Assert.That(host.TryOpenListening(), Is.True);
                for (int i = 0; i < 3; i++)
                    host.ActiveListeningView.SlowEchoButton.onClick.Invoke();
                host.ActiveListeningView.ApproachButton.onClick.Invoke();

                var beaconButton = host.ActiveResolutionView.BeaconButton;
                patrolReady = false;
                beaconButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.False);

                patrolReady = true;
                host.ActiveResolutionView.Refresh();
                host.Dispose();
                beaconButton.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.IsResolved, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
