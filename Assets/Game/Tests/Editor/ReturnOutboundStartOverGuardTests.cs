using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class ReturnOutboundStartOverGuardTests
    {
        [Test]
        public void StartOverGuardCoversEveryRawOutboundResetFieldButNotRetainedIdentity()
        {
            var reset = new List<string>();
            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts((key, value) =>
            {
                Assert.That(value, Is.Zero, key);
                reset.Add(key);
            }), Is.True);
            Assert.That(reset, Does.Contain(M07ExtractionFacts.ReturnVoyageKey));
            Assert.That(reset, Does.Contain(M08DockTruthFacts.ShenRelationResponseKey));
            Assert.That(reset, Does.Contain(M06MineCampReconFacts.ObservedMaskKey));
            Assert.That(reset, Does.Contain(M09BerthTableFacts.PendingSignatureKey));
            Assert.That(reset, Does.Contain(M16EpilogueFacts.StandingSpotKey));
            Assert.That(reset, Does.Not.Contain(M04DepartureFacts.SailingSequenceKey));
            var inspected = new List<string>();
            Assert.That(ReturnOpeningContinuation.HasPreviousOutboundFacts(key =>
            {
                inspected.Add(key);
                return 0;
            }), Is.False);
            CollectionAssert.AreEqual(reset, inspected,
                "Inspection and real reset must use the same ordered plan, including repeated markers.");
            Assert.That(ReturnOpeningContinuation.HasPreviousOutboundFacts(
                key => key == M04DepartureFacts.SailingSequenceKey ? 19 : 0), Is.False);
            Assert.That(ReturnOpeningContinuation.HasPreviousOutboundFacts(
                _ => throw new InvalidOperationException("store unavailable")), Is.True);
            foreach (string threatened in reset.Distinct())
                Assert.That(ReturnOpeningContinuation.HasPreviousOutboundFacts(
                    key => key == threatened ? -1 : 0), Is.True, threatened);
        }
    }
}
