using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class M02OfficialDockOrphanedDownstreamTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static M02HarborDeskOutcome StampedOutcome()
        {
            var desk = new M02HarborDesk(M01PensionChoice.RegisterLivingIdentity);
            desk.Begin();
            desk.Act(M02HarborDeskAction.PresentLivingRegistration);
            M02HarborDeskOutcome outcome = desk.Finish();
            Assert.That(outcome.LivingRegistryStamped, Is.True);
            return outcome;
        }

        [Test]
        public void TryRecordLivingRegistrationFailsClosedOnNullDelegatesOrOrphanedDownstreamFacts()
        {
            M02HarborDeskOutcome outcome = StampedOutcome();
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            int dockWrites = 0;
            Action<string, int> write = (key, value) =>
            {
                if (key == M02OfficialDockFacts.LivingRegistrationStampedKey)
                    dockWrites++;
                values[key] = value;
            };

            Assert.That(M02OfficialDockFacts.TryRecordLivingRegistration(
                outcome, null, write), Is.False);
            Assert.That(M02OfficialDockFacts.TryRecordLivingRegistration(
                outcome, read, null), Is.False);
            Assert.That(M02OfficialDockFacts.TryReadEffective(
                null, out bool missing), Is.False);
            Assert.That(missing, Is.False);
            Assert.That(dockWrites, Is.Zero);

            string[] orphanKeys =
            {
                M07ExtractionFacts.ExecutedRouteKey,
                M08FirstWorldNoticeFacts.ConfirmedKey,
                M09BerthTableFacts.ConfirmedKey,
                RC05ThirdSquadFacts.ConfirmedKey,
                M10AssemblyFacts.ConfirmedKey,
                M16EpilogueFacts.ConfirmedKey
            };

            foreach (string orphanKey in orphanKeys)
            {
                values[orphanKey] = 1;
                Assert.That(M02OfficialDockFacts.TryRecordLivingRegistration(
                    outcome, read, write), Is.False, orphanKey);
                Assert.That(dockWrites, Is.Zero, orphanKey);
                values[orphanKey] = 0;
            }

            Assert.That(M02OfficialDockFacts.TryRecordLivingRegistration(
                outcome, read, write), Is.True);
            Assert.That(M02OfficialDockFacts.TryReadEffective(
                read, out bool effective), Is.True);
            Assert.That(effective, Is.True);
        }

        [Test]
        public void TryReadEffectiveRequiresExactOneForBothOfficialPaperSources()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);

            void AssertEffective(int livingStamp, int missingReturnApproval, bool expected)
            {
                values[M02OfficialDockFacts.LivingRegistrationStampedKey] = livingStamp;
                values[M02MissingReturnFacts.ApprovalKey] = missingReturnApproval;
                Assert.That(M02OfficialDockFacts.TryReadEffective(
                    read, out bool effective), Is.True);
                Assert.That(effective, Is.EqualTo(expected),
                    $"living stamp={livingStamp}, missing-return approval={missingReturnApproval}");
            }

            AssertEffective(0, 0, false);
            AssertEffective(2, 0, false);
            AssertEffective(-1, 0, false);
            AssertEffective(0, 2, false);
            AssertEffective(0, -1, false);

            // Either exact, committed approval is sufficient; malformed data
            // in the other source must not turn a valid paper into a denial.
            AssertEffective(1, 0, true);
            AssertEffective(0, 1, true);
            AssertEffective(2, 1, true);
            AssertEffective(1, 2, true);
        }

    }
}
