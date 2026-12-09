using System;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class OrkCombatLockBreakAdapterTests
    {
        [Test]
        public void EchoWellAdapterBuildsMomentumOnOrkGuardAndResetsBrokenCycleAfterEnemyStrike()
        {
            var tracker = new EchoWellAcousticBreakTracker(startingMomentum: 1);
            var adapter = new OrkCombatLockBreakAdapter(tracker);
            bool resetFired = false;
            adapter.AcousticCycleReset += () => resetFired = true;

            var s0 = new[]
            {
                new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 20, 20, false, true, false),
                new OrkPartyBridge.BattleUnitSnapshot("Beast", 40, 40, false, false, true)
            };
            Assert.That(adapter.ObserveOrkSnapshots(s0), Is.False);

            // ORK Guard builds +1 shared momentum.
            var s1 = new[]
            {
                new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 20, 20, true, false, false),
                new OrkPartyBridge.BattleUnitSnapshot("Beast", 40, 40, false, false, true)
            };
            Assert.That(adapter.ObserveOrkSnapshots(s1), Is.True);
            Assert.That(tracker.Momentum.Current, Is.EqualTo(2));

            // Break both acoustic locks -> beast broken.
            Assert.That(adapter.ObserveEchoWellAcousticAction(CombatLockKind.WetClothMuffle), Is.True);
            Assert.That(adapter.ObserveEchoWellAcousticAction(CombatLockKind.DecoyBellRing, momentumCost: 1), Is.True);
            Assert.That(tracker.IsBeastBroken, Is.True);
            Assert.That(tracker.Momentum.Current, Is.EqualTo(1));

            // Authoritative ORK enemy strike on ally resets the broken cycle cleanly.
            var s2 = new[]
            {
                new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 15, 20, false, true, false),
                new OrkPartyBridge.BattleUnitSnapshot("Beast", 40, 40, false, false, true)
            };
            Assert.That(adapter.ObserveOrkSnapshots(s2), Is.True);
            Assert.That(tracker.IsBeastBroken, Is.False);
            Assert.That(resetFired, Is.True);
        }

        [Test]
        public void NullTrackersAndEmptySnapshotsHandledSafely()
        {
            Assert.Throws<ArgumentNullException>(() =>
                new OrkCombatLockBreakAdapter(null));

            var tracker = new EchoWellAcousticBreakTracker();
            var adapter = new OrkCombatLockBreakAdapter(tracker);
            Assert.That(adapter.ObserveOrkSnapshots(null), Is.False);
            Assert.That(adapter.ObserveOrkSnapshots(Array.Empty<OrkPartyBridge.BattleUnitSnapshot>()), Is.False);
            Assert.That(tracker.AcousticLocks.RemainingLocks, Is.EqualTo(2));
            Assert.That(tracker.Momentum.Current, Is.EqualTo(1));
        }
    }
}
