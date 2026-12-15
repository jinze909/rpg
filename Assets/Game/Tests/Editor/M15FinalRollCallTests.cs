using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class M15FinalRollCallTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        [Test]
        public void ThreeCallRuleStopsOnFirstAnswerAndUnnamedXiaoqiUsesNumberSeventyTwo()
        {
            Assert.That(M15FinalRollCallSession.CallsSpokenForEntry(answeredInPerson: true), Is.EqualTo(1));
            Assert.That(M15FinalRollCallSession.CallsSpokenForEntry(answeredInPerson: false), Is.EqualTo(3));

            var unnamed = new M15FinalRollCallSession(bridgeTruthSealed: false, consentedVerifiedNamesCount: 3);
            Assert.That(unnamed.XiaoqiHasCustomName, Is.False);
            Assert.That(unnamed.FormatXiaoqiRollCallEntry(zh: true), Does.Contain("七十二"));

            var named = new M15FinalRollCallSession(bridgeTruthSealed: false, consentedVerifiedNamesCount: 3, "陈安");
            Assert.That(named.XiaoqiHasCustomName, Is.True);
            Assert.That(named.FormatXiaoqiRollCallEntry(zh: true), Is.EqualTo("陈安"));
        }

        [Test]
        public void PublicResponseSettlesPensionWhilePrivateResponsePreservesConcealedChoice()
        {
            var pubSave = new Dictionary<string, int>();
            Func<string, int> readPub = Reader(pubSave);
            Action<string, int> writePub = (k, v) => pubSave[k] = v;

            // Public response without StoppedAndReconciled pension must be rejected by facts guard.
            Assert.That(M15FinalRollCallFacts.TryRecord(
                new M15FinalRollCallRecord(
                    M15RollCallReader.HanQiao,
                    M15FinalIdentityResponse.PublicTrueName,
                    M15PensionClosure.UnchangedOrPrivate,
                    M15SteleInscription.KeepOriginal,
                    0,
                    true),
                readPub, writePub), Is.False);

            var pubSession = new M15FinalRollCallSession(bridgeTruthSealed: false, consentedVerifiedNamesCount: 4);
            Assert.That(pubSession.TryCompleteRollCall(
                M15RollCallReader.HanQiao,
                M15FinalIdentityResponse.PublicTrueName,
                M15SteleInscription.CarveConsentedVerifiedNames,
                readPub, writePub), Is.True);

            Assert.That(M15FinalRollCallFacts.TryRead(readPub, out M15FinalRollCallRecord? savedPub), Is.True);
            Assert.That(savedPub.HasValue, Is.True);
            Assert.That(savedPub.Value.PensionClosure, Is.EqualTo(M15PensionClosure.StoppedAndReconciled));
            Assert.That(savedPub.Value.XiaoqiCalledByNumberSeventyTwo, Is.True);

            // Private custodian response under sealed truth allows anonymous returned-alive line.
            var privSave = new Dictionary<string, int>();
            Func<string, int> readPriv = Reader(privSave);
            Action<string, int> writePriv = (k, v) => privSave[k] = v;

            var privSession = new M15FinalRollCallSession(bridgeTruthSealed: true, consentedVerifiedNamesCount: 0);
            Assert.That(privSession.CanChooseSteleInscription(M15SteleInscription.CarveConsentedVerifiedNames), Is.False);
            Assert.That(privSession.CanChooseSteleInscription(M15SteleInscription.AddReturnedAliveLine), Is.True);
            Assert.That(privSession.TryCompleteRollCall(
                M15RollCallReader.AuntJiang,
                M15FinalIdentityResponse.PrivateCustodianResponse,
                M15SteleInscription.AddReturnedAliveLine,
                readPriv, writePriv), Is.True);

            Assert.That(M15FinalRollCallFacts.TryRead(readPriv, out M15FinalRollCallRecord? savedPriv), Is.True);
            Assert.That(savedPriv.Value.IdentityResponse, Is.EqualTo(M15FinalIdentityResponse.PrivateCustodianResponse));
            Assert.That(savedPriv.Value.PensionClosure, Is.EqualTo(M15PensionClosure.UnchangedOrPrivate));
        }

        [Test]
        public void InterruptedSaveRetriesCleanlyAndResetClearsPersistedRollCall()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var session = new M15FinalRollCallSession(bridgeTruthSealed: false, consentedVerifiedNamesCount: 2);
            int failOnce = 0;
            Assert.Throws<InvalidOperationException>(() =>
                session.TryCompleteRollCall(
                    M15RollCallReader.Protagonist,
                    M15FinalIdentityResponse.PublicTrueName,
                    M15SteleInscription.KeepOriginal,
                    read, (k, v) =>
                    {
                        if (k == M15FinalRollCallFacts.SteleInscriptionKey && failOnce++ == 0)
                            throw new InvalidOperationException("Interrupted M15 write");
                        write(k, v);
                    }));
            Assert.That(session.IsCompleted, Is.False);
            Assert.That(M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? partial), Is.True);
            Assert.That(partial, Is.Null);

            Assert.That(session.TryCompleteRollCall(
                M15RollCallReader.Protagonist,
                M15FinalIdentityResponse.PublicTrueName,
                M15SteleInscription.KeepOriginal,
                read, write), Is.True);
            Assert.That(session.IsCompleted, Is.True);

            Assert.That(M15FinalRollCallFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? reset), Is.True);
            Assert.That(reset, Is.Null);

            Assert.That(M15FinalRollCallFacts.TryRead(null, out _), Is.False);
            if (!Maki.Initialized || Maki.Game?.Variables == null)
                Assert.That(M15FinalRollCallFacts.TryRead(out _), Is.False);
        }
        [Test]
        public void ReentrantSubmissionCannotReplaceOrDuplicateTheInFlightRollCall()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            var session = new M15FinalRollCallSession(false, 2);
            int outerWrites = 0;
            int nestedWrites = 0;
            bool attempted = false;
            Action<string, int> nestedWrite = (k, v) =>
            {
                nestedWrites++;
                values[k] = v;
            };
            Action<string, int> write = (k, v) =>
            {
                outerWrites++;
                // Re-enter before the first payload is written, when none
                // of the persisted decision fields can reject a competitor.
                if (!attempted)
                {
                    attempted = true;
                    Assert.That(session.TryCompleteRollCall(M15RollCallReader.AuntJiang,
                        M15FinalIdentityResponse.PrivateCustodianResponse,
                        M15SteleInscription.LeaveBlank, read, nestedWrite), Is.False);
                    Assert.That(session.TryCompleteRollCall(M15RollCallReader.HanQiao,
                        M15FinalIdentityResponse.PublicTrueName,
                        M15SteleInscription.KeepOriginal, read, nestedWrite), Is.False);
                    Assert.That(session.IsCompleted, Is.False);
                }
                values[k] = v;
            };
            Assert.That(session.TryCompleteRollCall(M15RollCallReader.HanQiao,
                M15FinalIdentityResponse.PublicTrueName,
                M15SteleInscription.KeepOriginal, read, write), Is.True);
            Assert.That(attempted, Is.True);
            Assert.That(nestedWrites, Is.Zero);
            Assert.That(outerWrites, Is.EqualTo(7));
            Assert.That(M15FinalRollCallFacts.TryRead(read, out var saved), Is.True);
            Assert.That(saved.Value.Reader, Is.EqualTo(M15RollCallReader.HanQiao));
            Assert.That(saved.Value.IdentityResponse, Is.EqualTo(M15FinalIdentityResponse.PublicTrueName));
            Assert.That(saved.Value.SteleInscription, Is.EqualTo(M15SteleInscription.KeepOriginal));
            Assert.That(session.CompletedRecord.Value.Reader, Is.EqualTo(saved.Value.Reader));
        }

        [Test]
        public void MissingConfirmationReadbackLeavesCeremonyRetryable()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            var session = new M15FinalRollCallSession(false, 3, "Chen");
            bool dropConfirmation = true;
            Action<string, int> write = (k, v) =>
            {
                if (dropConfirmation && k == M15FinalRollCallFacts.ConfirmedKey)
                    return;
                values[k] = v;
            };
            Assert.That(session.TryCompleteRollCall(M15RollCallReader.Protagonist,
                M15FinalIdentityResponse.PrivateCustodianResponse,
                M15SteleInscription.CarveConsentedVerifiedNames, read, write), Is.False);
            Assert.That(session.IsCompleted, Is.False);
            Assert.That(session.CompletedRecord, Is.Null);

            dropConfirmation = false;
            Assert.That(session.TryCompleteRollCall(M15RollCallReader.Protagonist,
                M15FinalIdentityResponse.PrivateCustodianResponse,
                M15SteleInscription.CarveConsentedVerifiedNames, read, write), Is.True);
            Assert.That(session.IsCompleted, Is.True);
            Assert.That(session.CompletedRecord.Value.ConsentedVerifiedNamesCount, Is.EqualTo(3));
            Assert.That(session.CompletedRecord.Value.XiaoqiCalledByNumberSeventyTwo, Is.False);
        }

        [Test]
        public void LostAcknowledgementRequiresExactRecordAndDoesNotRewrite()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            var session = new M15FinalRollCallSession(false, 2);
            int writes = 0;
            Action<string, int> write = (k, v) =>
            {
                writes++;
                values[k] = v;
                if (k == M15FinalRollCallFacts.ConfirmedKey)
                    throw new InvalidOperationException("confirmation acknowledgement lost");
            };
            Assert.Throws<InvalidOperationException>(() => session.TryCompleteRollCall(
                M15RollCallReader.HanQiao, M15FinalIdentityResponse.PublicTrueName,
                M15SteleInscription.KeepOriginal, read, write));
            Assert.That(session.IsCompleted, Is.False);
            int originalWrites = writes;

            Assert.That(session.TryCompleteRollCall(M15RollCallReader.HanQiao,
                M15FinalIdentityResponse.PrivateCustodianResponse,
                M15SteleInscription.KeepOriginal, read, write), Is.False);
            Assert.That(session.TryCompleteRollCall(M15RollCallReader.HanQiao,
                M15FinalIdentityResponse.PublicTrueName,
                M15SteleInscription.LeaveBlank, read, write), Is.False);
            Assert.That(writes, Is.EqualTo(originalWrites));
            Assert.That(session.IsCompleted, Is.False);

            Assert.That(session.TryCompleteRollCall(M15RollCallReader.HanQiao,
                M15FinalIdentityResponse.PublicTrueName,
                M15SteleInscription.KeepOriginal, read, write), Is.True);
            Assert.That(writes, Is.EqualTo(originalWrites));
            Assert.That(session.CompletedRecord.Value.SteleInscription,
                Is.EqualTo(M15SteleInscription.KeepOriginal));
        }

        [Test]
        public void ConfirmedButAlteredConsentCannotBeAcknowledgedAsRequestedRecord()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            var session = new M15FinalRollCallSession(false, 3);
            int writes = 0;
            Action<string, int> write = (k, v) =>
            {
                writes++;
                values[k] = k == M15FinalRollCallFacts.ConsentedNamesCountKey ? 1 : v;
            };
            Assert.That(session.TryCompleteRollCall(M15RollCallReader.AuntJiang,
                M15FinalIdentityResponse.PrivateCustodianResponse,
                M15SteleInscription.CarveConsentedVerifiedNames, read, write), Is.False);
            Assert.That(session.IsCompleted, Is.False);
            Assert.That(session.CompletedRecord, Is.Null);
            Assert.That(M15FinalRollCallFacts.TryRead(read, out var saved), Is.True);
            Assert.That(saved.Value.ConsentedVerifiedNamesCount, Is.EqualTo(1));
            int originalWrites = writes;
            Assert.That(session.TryCompleteRollCall(M15RollCallReader.AuntJiang,
                M15FinalIdentityResponse.PrivateCustodianResponse,
                M15SteleInscription.CarveConsentedVerifiedNames, read, write), Is.False);
            Assert.That(writes, Is.EqualTo(originalWrites));
        }
    }
}
