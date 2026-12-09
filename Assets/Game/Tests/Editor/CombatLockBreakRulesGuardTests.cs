using System;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class CombatLockBreakRulesGuardTests
    {
        [Test]
        public void MomentumGauge_LargeGainDoesNotOverflow_AndNegativeSpendIsRejected()
        {
            var gauge = new MomentumGauge(startingPoints: 1);
            gauge.Gain(int.MaxValue);
            Assert.That(gauge.Current, Is.EqualTo(MomentumGauge.MaxPoints));

            Assert.That(gauge.TrySpend(-1), Is.False);
            Assert.That(gauge.Current, Is.EqualTo(MomentumGauge.MaxPoints));
            Assert.That(gauge.TrySpend(0), Is.True);
        }

        [Test]
        public void EnemyLockBar_RejectsNullEmptyOrUndefinedLockKinds()
        {
            Assert.Throws<ArgumentException>(() => new EnemyLockBar(null));
            Assert.Throws<ArgumentException>(() => new EnemyLockBar(Array.Empty<CombatLockKind>()));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyLockBar((CombatLockKind)999));
        }

        [Test]
        public void EchoWellAcousticBreakTracker_RejectsNegativeMomentumCostAndUndefinedAction()
        {
            var tracker = new EchoWellAcousticBreakTracker(startingMomentum: 1);
            Assert.That(tracker.ApplyAcousticCounter(CombatLockKind.WetClothMuffle, momentumCost: -1), Is.False);
            Assert.That(tracker.ApplyAcousticCounter((CombatLockKind)999, momentumCost: 0), Is.False);
            Assert.That(tracker.AcousticLocks.RemainingLocks, Is.EqualTo(2));
            Assert.That(tracker.Momentum.Current, Is.EqualTo(1));
        }
    }
}
