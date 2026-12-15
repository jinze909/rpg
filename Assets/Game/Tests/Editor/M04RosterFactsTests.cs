using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class M04RosterFactsTests
    {
        private static M04RosterLedger ReconciledLedger()
        {
            var ledger = new M04RosterLedger();
            ledger.AddEntry("roll-01", "Listed person", M04RosterStatus.ListedDead);
            ledger.MarkConfirmedAtDock("roll-01");
            ledger.ResolveRollCorrection("roll-01");
            ledger.AddEntry("dock-01", "Confirmed 1", M04RosterStatus.ConfirmedAtDock);
            ledger.AddEntry("dock-02", "Confirmed 2", M04RosterStatus.ConfirmedAtDock);
            ledger.AddEntry("unconfirmed-01", "Unconfirmed 1", M04RosterStatus.RansomedUnconfirmed);

            Assert.That(ledger.TryBookForVoyage("roll-01", 2), Is.True);
            ledger.MarkDeclinedVoyage("dock-02");
            return ledger;
        }

        [Test]
        public void NullOrUnresolvedDiscrepancyLedgerIsRejectedWithoutWritingVariables()
        {
            var store = new Dictionary<string, int>();
            Action<string, int> setInt = (key, value) => store[key] = value;

            Assert.Throws<ArgumentNullException>(() =>
                M04RosterFacts.TryRecord(null, setInt));

            var unresolved = new M04RosterLedger();
            unresolved.AddEntry("roll-01", "Listed person", M04RosterStatus.ListedDead);
            unresolved.MarkConfirmedAtDock("roll-01");

            Assert.Throws<InvalidOperationException>(() =>
                M04RosterFacts.TryRecord(unresolved, setInt));
            Assert.That(store, Is.Empty);
        }

        [Test]
        public void MissingStorageGuardsDoNotAssumeGlobalMakinomIsUninitialized()
        {
            M04RosterLedger ledger = ReconciledLedger();

            // Other P0 fixtures can initialize Makinom before this test runs.
            // Null storage delegates must fail independently of test order.
            Assert.That(M04RosterFacts.TryResetForNewVisit((Action<string, int>)null), Is.False);
            Assert.That(M04RosterFacts.TryRecord(ledger, (Action<string, int>)null), Is.False);
            Assert.That(M04RosterFacts.TryRead((Func<string, int>)null,
                out M04RosterSummaryRecord? noStore), Is.False);
            Assert.That(noStore, Is.Null);

            bool hasGlobalStorage = GamingIsLove.Makinom.Maki.Initialized &&
                GamingIsLove.Makinom.Maki.Game?.Variables != null;
            Assert.That(M04RosterFacts.TryRead(out M04RosterSummaryRecord? globalRecord),
                Is.EqualTo(hasGlobalStorage));
            if (!hasGlobalStorage)
            {
                Assert.That(M04RosterFacts.TryResetForNewVisit(), Is.False);
                Assert.That(M04RosterFacts.TryRecord(ledger), Is.False);
                Assert.That(globalRecord, Is.Null);
            }
        }

        [Test]
        public void ReconciledLedgerPersistsAndReadsBackExactCounts()
        {
            var store = new Dictionary<string, int>();
            Action<string, int> setInt = (key, value) => store[key] = value;
            Func<string, int> getInt = key => store.TryGetValue(key, out int value) ? value : 0;

            M04RosterLedger ledger = ReconciledLedger();
            Assert.That(M04RosterFacts.TryRecord(ledger, setInt), Is.True);
            Assert.That(M04RosterFacts.TryRead(getInt, out M04RosterSummaryRecord? record), Is.True);
            Assert.That(record.HasValue, Is.True);
            Assert.That(record.Value.TotalEntries, Is.EqualTo(4));
            Assert.That(record.Value.ConfirmedAtDockCount, Is.EqualTo(1));
            Assert.That(record.Value.BookedCount, Is.EqualTo(1));
            Assert.That(record.Value.DeclinedCount, Is.EqualTo(1));
        }

        [Test]
        public void DockVerifiedTotalPersistsAcrossBookingDecliningAndReconsideration()
        {
            var ledger = new M04RosterLedger();
            ledger.AddEntry("dock-a", "First verified", M04RosterStatus.ConfirmedAtDock);
            ledger.AddEntry("dock-b", "Second verified", M04RosterStatus.ConfirmedAtDock);
            ledger.AddEntry("ransom-c", "Not yet verified", M04RosterStatus.RansomedUnconfirmed);

            var saved = new Dictionary<string, int>();
            Action<string, int> write = (key, value) => saved[key] = value;
            Func<string, int> read = key =>
                saved.TryGetValue(key, out int value) ? value : 0;

            void Verify(int totalVerified, int awaitingBerth, int booked, int declined)
            {
                Assert.That(ledger.TotalConfirmedAtDockCount, Is.EqualTo(totalVerified));
                Assert.That(M04RosterFacts.TryRecord(ledger, write), Is.True);
                Assert.That(M04RosterFacts.TryRead(read, out M04RosterSummaryRecord? record),
                    Is.True);
                Assert.That(record.HasValue, Is.True);
                Assert.That(record.Value.TotalConfirmedAtDockCount, Is.EqualTo(totalVerified));
                Assert.That(record.Value.ConfirmedAtDockCount, Is.EqualTo(awaitingBerth));
                Assert.That(record.Value.BookedCount, Is.EqualTo(booked));
                Assert.That(record.Value.DeclinedCount, Is.EqualTo(declined));
                Assert.That(record.Value.TotalEntries, Is.EqualTo(3));
            }

            Verify(2, 2, 0, 0);
            Assert.That(ledger.TryBookForVoyage("dock-a", 1), Is.True);
            Verify(2, 1, 1, 0);
            ledger.MarkDeclinedVoyage("dock-a");
            Verify(2, 1, 0, 1);
            ledger.ReconsiderDeclinedVoyage("dock-a");
            Verify(2, 2, 0, 0);
            ledger.MarkConfirmedAtDock("ransom-c");
            Verify(3, 3, 0, 0);
        }

        [Test]
        public void ResetForNewVisitClearsPriorRosterSummaryFacts()
        {
            var store = new Dictionary<string, int>();
            Action<string, int> setInt = (key, value) => store[key] = value;
            Func<string, int> getInt = key => store.TryGetValue(key, out int value) ? value : 0;

            Assert.That(M04RosterFacts.TryRecord(ReconciledLedger(), setInt), Is.True);
            Assert.That(M04RosterFacts.TryRead(getInt, out M04RosterSummaryRecord? beforeReset), Is.True);
            Assert.That(beforeReset.HasValue, Is.True);

            Assert.That(M04RosterFacts.TryResetForNewVisit(setInt), Is.True);
            Assert.That(store[M04RosterFacts.ReconciledKey], Is.Zero);
            Assert.That(store[M04RosterFacts.TotalEntriesKey], Is.Zero);
            Assert.That(store[M04RosterFacts.ConfirmedAtDockKey], Is.Zero);
            Assert.That(store[M04RosterFacts.BookedCountKey], Is.Zero);
            Assert.That(store[M04RosterFacts.DeclinedCountKey], Is.Zero);

            Assert.That(M04RosterFacts.TryRead(getInt, out M04RosterSummaryRecord? afterReset), Is.True);
            Assert.That(afterReset, Is.Null);
        }

        [Test]
        public void InterruptedReconciliationWriteCannotRetainEarlierConfirmedRoster()
        {
            var store = new Dictionary<string, int>();
            Action<string, int> setInt = (key, value) => store[key] = value;
            Func<string, int> getInt = key => store.TryGetValue(key, out int value) ? value : 0;

            Assert.That(M04RosterFacts.TryRecord(ReconciledLedger(), setInt), Is.True);
            Assert.That(M04RosterFacts.TryRead(getInt, out M04RosterSummaryRecord? original), Is.True);
            Assert.That(original.HasValue, Is.True);

            Assert.Throws<InvalidOperationException>(() =>
                M04RosterFacts.TryRecord(ReconciledLedger(), (key, value) =>
                {
                    if (key == M04RosterFacts.BookedCountKey)
                        throw new InvalidOperationException("Simulated interrupted roster save");
                    store[key] = value;
                }));

            Assert.That(store[M04RosterFacts.ReconciledKey], Is.Zero);
            Assert.That(M04RosterFacts.TryRead(getInt, out M04RosterSummaryRecord? incomplete), Is.True);
            Assert.That(incomplete, Is.Null,
                "A partially rewritten roster must never inherit the prior reconciled flag.");

            var writes = new List<string>();
            Assert.That(M04RosterFacts.TryRecord(ReconciledLedger(), (key, value) =>
            {
                writes.Add(key);
                store[key] = value;
            }), Is.True);
            Assert.That(writes[0], Is.EqualTo(M04RosterFacts.ReconciledKey));
            Assert.That(writes[writes.Count - 1], Is.EqualTo(M04RosterFacts.ReconciledKey));
            Assert.That(M04RosterFacts.TryRead(getInt, out M04RosterSummaryRecord? restored), Is.True);
            Assert.That(restored.HasValue, Is.True);
            Assert.That(restored.Value.BookedCount, Is.EqualTo(1));
        }

        [Test]
        public void ReadAwareRosterDoesNotPublishMissingCounts()
        {
            M04RosterLedger ledger = ReconciledLedger();
            foreach (string missingKey in new[]
            {
                M04RosterFacts.TotalEntriesKey, M04RosterFacts.ConfirmedAtDockKey,
                M04RosterFacts.BookedCountKey, M04RosterFacts.DeclinedCountKey
            })
            {
                var store = new Dictionary<string, int>();
                Func<string, int> read = key => store.TryGetValue(key, out int value) ? value : 0;
                Action<string, int> write = (key, value) => store[key] = value;
                int published = 0;
                Assert.That(M04RosterFacts.TryRecord(ledger, read, (key, value) =>
                {
                    if (key == M04RosterFacts.ReconciledKey && value == 1)
                        published++;
                    if (key != missingKey)
                        write(key, value);
                }), Is.False, missingKey);
                Assert.That(published, Is.Zero, missingKey);
                Assert.That(M04RosterFacts.TryRead(read, out var incomplete), Is.True);
                Assert.That(incomplete, Is.Null, missingKey);

                Assert.That(M04RosterFacts.TryRecord(ledger, read, write), Is.True);
                Assert.That(M04RosterFacts.TryRead(read, out var restored), Is.True);
                Assert.That(restored.HasValue, Is.True);
                Assert.That(restored.Value.TotalEntries, Is.EqualTo(4));
                Assert.That(restored.Value.BookedCount, Is.EqualTo(1));
                Assert.That(restored.Value.DeclinedCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void ReadAwareRosterRequiresInvalidationAndFinalMarkerAcknowledgement()
        {
            M04RosterLedger ledger = ReconciledLedger();
            var store = new Dictionary<string, int>();
            Func<string, int> read = key => store.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (key, value) => store[key] = value;
            Assert.That(M04RosterFacts.TryRecord(ledger, read, write), Is.True);

            ledger.UnbookFromVoyage("roll-01");
            int payloadWrites = 0;
            Assert.That(M04RosterFacts.TryRecord(ledger, read, (key, value) =>
            {
                if (key == M04RosterFacts.ReconciledKey)
                    return;
                payloadWrites++;
                write(key, value);
            }), Is.False);
            Assert.That(payloadWrites, Is.Zero);
            Assert.That(read(M04RosterFacts.BookedCountKey), Is.EqualTo(1));

            Assert.That(M04RosterFacts.TryRecord(ledger, read, (key, value) =>
            {
                if (key != M04RosterFacts.ReconciledKey || value != 1)
                    write(key, value);
            }), Is.False);
            Assert.That(read(M04RosterFacts.ReconciledKey), Is.Zero);
            Assert.That(M04RosterFacts.TryRecord(ledger, read, write), Is.True);
            Assert.That(M04RosterFacts.TryRead(read, out var saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.BookedCount, Is.Zero);
            Assert.That(saved.Value.ConfirmedAtDockCount, Is.EqualTo(2));
        }

        [Test]
        public void ReadAwareRosterRejectsDownstreamFactsAppearingDuringWrite()
        {
            M04RosterLedger ledger = ReconciledLedger();
            var store = new Dictionary<string, int>();
            Func<string, int> read = key => store.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (key, value) => store[key] = value;
            Assert.That(M04RosterFacts.TryRecord(ledger, read, (key, value) =>
            {
                write(key, value);
                if (key == M04RosterFacts.BookedCountKey)
                    store[M07ExtractionFacts.ExecutedRouteKey] = 1;
            }), Is.False);
            Assert.That(read(M04RosterFacts.ReconciledKey), Is.Zero);
            store.Remove(M07ExtractionFacts.ExecutedRouteKey);
            Assert.That(M04RosterFacts.TryRecord(ledger, read, write), Is.True);
        }

        [Test]
        public void CorruptedOrInflatedSavedVariablesNeverFabricateReconciledRoster()
        {
            var baseStore = new Dictionary<string, int>();
            M04RosterFacts.TryRecord(ReconciledLedger(), (key, value) => baseStore[key] = value);

            void AssertRejected(Action<Dictionary<string, int>> corrupt)
            {
                var copy = new Dictionary<string, int>(baseStore);
                corrupt(copy);
                Func<string, int> getInt = key => copy.TryGetValue(key, out int value) ? value : 0;
                Assert.That(M04RosterFacts.TryRead(getInt, out M04RosterSummaryRecord? record), Is.True);
                Assert.That(record, Is.Null);
            }

            AssertRejected(s => s[M04RosterFacts.ReconciledKey] = 0);
            AssertRejected(s => s[M04RosterFacts.TotalEntriesKey] = -1);
            AssertRejected(s => s[M04RosterFacts.ConfirmedAtDockKey] = -1);
            AssertRejected(s => s[M04RosterFacts.BookedCountKey] = -1);
            AssertRejected(s => s[M04RosterFacts.DeclinedCountKey] = -1);
            AssertRejected(s => s[M04RosterFacts.BookedCountKey] = 3);
        }
    }
}
