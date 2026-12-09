using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class CombatLockBreakRulesTests
    {
        [Test]
        public void MomentumGaugeClampsToThreeAndValidatesSpending()
        {
            var gauge = new MomentumGauge(startingPoints: 1);
            gauge.Gain(5);
            Assert.That(gauge.Current, Is.EqualTo(MomentumGauge.MaxPoints));
            Assert.That(gauge.TrySpend(2), Is.True);
            Assert.That(gauge.Current, Is.EqualTo(1));
            Assert.That(gauge.TrySpend(2), Is.False);
            Assert.That(gauge.Current, Is.EqualTo(1));
        }

        [Test]
        public void EnemyLockBarMitigatesPartiallyAndCancelsFullyWhenAllLocksBreak()
        {
            var bar = new EnemyLockBar(CombatLockKind.WetClothMuffle, CombatLockKind.DecoyBellRing);
            Assert.That(bar.ThreatMitigationPercent, Is.Zero);
            Assert.That(bar.IsBroken, Is.False);

            Assert.That(bar.TryBreakLock(CombatLockKind.WetClothMuffle), Is.True);
            Assert.That(bar.TryBreakLock(CombatLockKind.WetClothMuffle), Is.False,
                "A lock that is already broken cannot be broken again.");
            Assert.That(new EnemyLockBar(CombatLockKind.WetClothMuffle).TryBreakLock(CombatLockKind.DecoyBellRing),
                Is.False, "A lock kind the bar does not hold is rejected.");
            Assert.That(bar.RemainingLocks, Is.EqualTo(1));
            Assert.That(bar.ThreatMitigationPercent, Is.EqualTo(25));
            Assert.That(bar.IsBroken, Is.False);

            Assert.That(bar.TryBreakLock(CombatLockKind.DecoyBellRing), Is.True);
            Assert.That(bar.IsBroken, Is.True);
            Assert.That(bar.ThreatMitigationPercent, Is.EqualTo(100));
        }

        [Test]
        public void EchoWellAcousticBreakRequiresBothLocksToOpenNonViolentEscape()
        {
            var echoWell = new EchoWellAcousticBreakTracker(startingMomentum: 1);
            Assert.That(echoWell.CanTriggerNonViolentEscape, Is.False);

            Assert.That(echoWell.ApplyAcousticCounter(CombatLockKind.WetClothMuffle), Is.True);
            Assert.That(echoWell.IsBeastBroken, Is.False);
            Assert.That(echoWell.CanTriggerNonViolentEscape, Is.False);

            Assert.That(echoWell.ApplyAcousticCounter(CombatLockKind.DecoyBellRing, momentumCost: 1), Is.True);
            Assert.That(echoWell.IsBeastBroken, Is.True);
            Assert.That(echoWell.CanTriggerNonViolentEscape, Is.True);
            Assert.That(echoWell.Momentum.Current, Is.Zero);

            echoWell.ResetCycle();
            Assert.That(echoWell.IsBeastBroken, Is.False);
        }
    }
}
