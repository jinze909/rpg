using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class OrkCombatLockBreakAdapterLifecycleTests
    {
        [Test]
        public void ExternallyDestroyedHudDoesNotThrowDuringSnapshotOrAcousticUpdates()
        {
            var root = new GameObject("EchoWell ORK adapter destroyed HUD test");
            var tracker = new EchoWellAcousticBreakTracker(startingMomentum: 1);
            CombatLockBreakHudView hud = null;
            try
            {
                hud = new CombatLockBreakHudView(root.transform, tracker);
                var adapter = new OrkCombatLockBreakAdapter(tracker, hud);

                UnityEngine.Object.DestroyImmediate(hud.ObjectiveLabel.gameObject);
                Assert.That(hud.IsDisposed, Is.True);

                var s0 = new[]
                {
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 20, 20, false, true, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Beast", 40, 40, false, false, true)
                };
                var s1 = new[]
                {
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 20, 20, true, false, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Beast", 40, 40, false, false, true)
                };

                Assert.DoesNotThrow(() => adapter.ObserveOrkSnapshots(s0));
                Assert.That(adapter.ObserveOrkSnapshots(s1), Is.True);
                Assert.That(tracker.Momentum.Current, Is.EqualTo(2));

                Assert.That(adapter.ObserveEchoWellAcousticAction(CombatLockKind.WetClothMuffle), Is.True);
                Assert.That(adapter.ObserveEchoWellAcousticAction(CombatLockKind.DecoyBellRing, momentumCost: 1), Is.True);
                Assert.That(tracker.IsBeastBroken, Is.True);
            }
            finally
            {
                hud?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EchoWellAdapterRejectsUndefinedLockKindAndNegativeMomentumCost()
        {
            var tracker = new EchoWellAcousticBreakTracker(startingMomentum: 2);
            var adapter = new OrkCombatLockBreakAdapter(tracker);
            int eventsFired = 0;
            adapter.CounterObserved += (_, __) => eventsFired++;

            Assert.That(adapter.ObserveEchoWellAcousticAction((CombatLockKind)99), Is.False);
            Assert.That(adapter.ObserveEchoWellAcousticAction(CombatLockKind.WetClothMuffle, momentumCost: -1), Is.False);
            Assert.That(tracker.Momentum.Current, Is.EqualTo(2));
            Assert.That(tracker.IsBeastBroken, Is.False);
            Assert.That(eventsFired, Is.Zero);
        }
    }
}
