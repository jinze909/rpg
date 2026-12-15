using System;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    internal static class RC01TestFacts
    {
        // Host and map tests obtain Chen Yan's own answer through the UI.
        internal static void ApproveIdentityRegistration(
            Func<string, int> read, Action<string, int> write, RC01ChenYanOutcome outcome,
            RC01Registrar registrar = RC01Registrar.HanQiao)
        {
            Assert.That(RC01ChenYanFacts.TryRecordHouseholdConsent(
                RC01Household.LinSu, outcome, true, read, write), Is.True);
            Assert.That(RC01ChenYanFacts.TryRecordHouseholdConsent(
                RC01Household.Qiuniang, outcome, true, read, write), Is.True);
            Assert.That(RC01ChenYanFacts.TryRecordAuthorityApproval(
                outcome, registrar, read, write), Is.True);
        }

        internal static void SeedCompleted(
            Func<string, int> read, Action<string, int> write, RC01ChenYanOutcome outcome,
            RC01TalkOrder order = RC01TalkOrder.LinSuFirst)
        {
            Assert.That(RC01ChenYanFacts.TryRecordChenYanConsent(
                outcome, true, RC01FerryClues.All, order, read, write), Is.True);
            if (outcome == RC01ChenYanOutcome.RestoreLivingName ||
                outcome == RC01ChenYanOutcome.IssueNewReturneeName)
                ApproveIdentityRegistration(read, write, outcome);

            Assert.That(RC01ChenYanFacts.TryRecord(new RC01ChenYanRecord(
                RC01FerryClues.All, order, outcome, linSuRegisterNoteRecorded: true),
                read, write), Is.True);
        }
    }
}
