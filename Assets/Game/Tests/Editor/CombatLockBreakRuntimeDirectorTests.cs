using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class CombatLockBreakRuntimeDirectorTests
    {
        [Test]
        public void InferBattleModeDistinguishesS00WhitewaterFromEchoWellBeast()
        {
            var s00Solo = new[]
            {
                new OrkPartyBridge.BattleUnitSnapshot("Hero", 24, 24, false, true, false),
                new OrkPartyBridge.BattleUnitSnapshot("Spear squad", 30, 30, false, false, true)
            };
            Assert.That(
                CombatLockBreakRuntimeDirector.InferBattleModeFromSnapshots(s00Solo),
                Is.EqualTo(BattleContextMode.WhitewaterSolo));

            var echoWellParty = new[]
            {
                new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 20, 20, false, true, false),
                new OrkPartyBridge.BattleUnitSnapshot("Rescuer 2", 20, 20, false, false, false),
                new OrkPartyBridge.BattleUnitSnapshot("Rescuer 3", 20, 20, false, false, false),
                new OrkPartyBridge.BattleUnitSnapshot("Sound-borrowing Beast", 40, 40, false, false, true)
            };
            Assert.That(
                CombatLockBreakRuntimeDirector.InferBattleModeFromSnapshots(echoWellParty),
                Is.EqualTo(BattleContextMode.EchoWellParty));

            var whitewaterByScene = new[]
            {
                new OrkPartyBridge.BattleUnitSnapshot("Hero", 24, 24, false, true, false),
                new OrkPartyBridge.BattleUnitSnapshot("Enemy", 30, 30, false, false, true)
            };
            Assert.That(
                CombatLockBreakRuntimeDirector.InferBattleModeFromSnapshots(
                    whitewaterByScene, "WhitewaterCrossing"),
                Is.EqualTo(BattleContextMode.WhitewaterSolo));
        }

        [Test]
        public void DirectorAttachesVisualOnlyHudProcessesOrkSnapshotsAndDetachesCleanly()
        {
            var go = new GameObject("CombatLockBreakRuntimeDirector test");
            var director = go.AddComponent<CombatLockBreakRuntimeDirector>();
            try
            {
                // Whitewater (S00) battles run on the bridgehead tutorial and
                // never get the retired three-bell lock-break HUD.
                foreach (var whitewater in new[]
                    { BattleContextMode.WhitewaterSolo, BattleContextMode.WhitewaterBridgehead })
                {
                    Assert.That(director.AttachForBattle(whitewater, startingMomentum: 1), Is.False);
                    Assert.That(director.IsBattleAttached, Is.False);
                    Assert.That(director.HudView, Is.Null);
                    Assert.That(go.transform.childCount, Is.Zero);
                }

                Assert.That(director.AttachForBattle(BattleContextMode.EchoWellParty, startingMomentum: 1), Is.True);
                Assert.That(director.IsBattleAttached, Is.True);
                Assert.That(director.ActiveMode, Is.EqualTo(BattleContextMode.EchoWellParty));
                Assert.That(director.HudView, Is.Not.Null);
                Assert.That(go.GetComponentInChildren<GraphicRaycaster>(), Is.Null,
                    "Runtime lock-break HUD must never block ORK battle clicks.");

                // A verified ORK Guard builds shared momentum.
                var s0 = new[]
                {
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 20, 20, false, true, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Sound-borrowing Beast", 40, 40, false, false, true)
                };
                var s1 = new[]
                {
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 20, 20, true, false, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Sound-borrowing Beast", 40, 40, false, false, true)
                };
                Assert.That(director.ObserveSnapshots(s0), Is.False);
                Assert.That(director.ObserveSnapshots(s1), Is.True);
                Assert.That(director.Adapter.EchoWellTracker.Momentum.Current, Is.EqualTo(2));
                Assert.That(director.HudView.MomentumLabel.text, Does.Contain("2/3"));

                // Acoustic actions are forwarded to the EchoWell tracker.
                Assert.That(director.ObserveEchoWellAcousticAction(CombatLockKind.WetClothMuffle), Is.True);
                Assert.That(director.ObserveEchoWellAcousticAction(CombatLockKind.DecoyBellRing, 1), Is.True);
                Assert.That(director.Adapter.EchoWellTracker.IsBeastBroken, Is.True);
                Assert.That(director.HudView.ObjectiveLabel.text, Does.Contain("BEAST BROKEN"));

                // A Whitewater battle tears down a live Echo Well HUD and attaches nothing.
                Assert.That(director.AttachForBattle(BattleContextMode.WhitewaterSolo, startingMomentum: 1), Is.False);
                Assert.That(director.IsBattleAttached, Is.False);
                Assert.That(director.HudView, Is.Null);
                Assert.That(go.transform.childCount, Is.Zero);
                Assert.That(director.AttachForBattle(BattleContextMode.EchoWellParty, startingMomentum: 1), Is.True);

                director.DetachBattle();
                Assert.That(director.IsBattleAttached, Is.False);
                Assert.That(director.HudView, Is.Null);
                Assert.That(go.transform.childCount, Is.Zero);
            }
            finally
            {
                director.DetachBattle();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
