using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class CombatLockBreakRuntimeDirectorTests
    {
        [Test]
        public void InferBattleModeDistinguishesS00WhitewaterFromRegisteredEchoWellTrial()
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
            // Echo Well is explicit opt-in: the same three-rescuer roster
            // against a "beast" is neutral until the trial registers it.
            Assert.That(
                CombatLockBreakRuntimeDirector.InferBattleModeFromSnapshots(echoWellParty),
                Is.EqualTo(BattleContextMode.Generic));
            Assert.That(
                CombatLockBreakRuntimeDirector.InferBattleModeFromSnapshots(
                    echoWellParty, "EchoWellTrial", echoWellTrialRegistered: true),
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

        private static OrkPartyBridge.BattleUnitSnapshot[] ThreeAllyMainlineBattle() => new[]
        {
            new OrkPartyBridge.BattleUnitSnapshot("Hero", 24, 24, false, true, false),
            new OrkPartyBridge.BattleUnitSnapshot("Companion 1", 20, 20, false, false, false),
            new OrkPartyBridge.BattleUnitSnapshot("Companion 2", 20, 20, false, false, false),
            new OrkPartyBridge.BattleUnitSnapshot("Harbor beast", 40, 40, false, false, true)
        };

        [Test]
        public void UnregisteredThreeAllyOrkBattleGetsNoLockBreakHudOrEchoWellContext()
        {
            var partyRoot = new GameObject("mainline ORK party");
            var trialRoot = new GameObject("other Echo Well trial party");
            var directorRoot = new GameObject("CombatLockBreakRuntimeDirector unregistered test");
            var director = directorRoot.AddComponent<CombatLockBreakRuntimeDirector>();
            OrkPartyBridge trialParty = null;
            try
            {
                var party = partyRoot.AddComponent<OrkPartyBridge>();
                var snapshots = ThreeAllyMainlineBattle();
                Assert.That(EchoWellBattlePresentationScope.IsRegistered, Is.False);

                Assert.That(director.ObserveBattleFrame(party, true, snapshots, "MainlineHarbor"),
                    Is.False);
                Assert.That(director.IsBattleAttached, Is.False,
                    "A three-ally ORK battle is not an Echo Well trial without registration.");
                Assert.That(director.HudView, Is.Null);
                Assert.That(director.Adapter, Is.Null);
                Assert.That(director.ActiveMode, Is.EqualTo(BattleContextMode.Generic));
                Assert.That(directorRoot.transform.childCount, Is.Zero);
                Assert.That(CombatLockBreakRuntimeDirector.ResolveBattleMode(party, snapshots),
                    Is.EqualTo(BattleContextMode.Generic));

                BattleContextMode clash = BattleClashVfxDirector.DetectContextFor(
                    party, whitewaterActive: false, allyCount: 3);
                Assert.That(clash, Is.Not.EqualTo(BattleContextMode.EchoWellParty));
                Assert.That(clash, Is.EqualTo(BattleContextMode.Generic));
                Assert.That(BattleClashVfxDirector.FormatContextSubtitle(clash, zh: true), Is.Empty);
                Assert.That(BattleClashVfxDirector.FormatContextSubtitle(clash, zh: false), Is.Empty);

                // Another party's registration never leaks onto this battle.
                trialParty = trialRoot.AddComponent<OrkPartyBridge>();
                EchoWellBattlePresentationScope.Register(trialParty);
                Assert.That(director.ObserveBattleFrame(party, true, snapshots, "MainlineHarbor"),
                    Is.False);
                Assert.That(director.IsBattleAttached, Is.False);
                Assert.That(director.ActiveMode, Is.EqualTo(BattleContextMode.Generic));
                Assert.That(BattleClashVfxDirector.DetectContextFor(party, false, 3),
                    Is.EqualTo(BattleContextMode.Generic));
                Assert.That(EchoWellBattlePresentationScope.Clear(party), Is.False,
                    "A different party cannot clear the trial's registration.");
                Assert.That(EchoWellBattlePresentationScope.IsRegisteredFor(trialParty), Is.True);
            }
            finally
            {
                EchoWellBattlePresentationScope.Clear(trialParty);
                director.DetachBattle();
                UnityEngine.Object.DestroyImmediate(directorRoot);
                UnityEngine.Object.DestroyImmediate(trialRoot);
                UnityEngine.Object.DestroyImmediate(partyRoot);
            }
        }

        [Test]
        public void RegisteredEchoWellTrialBattleAttachesLockBreakHudAndDetachesAtBattleEnd()
        {
            var partyRoot = new GameObject("Echo Well trial ORK party");
            var directorRoot = new GameObject("CombatLockBreakRuntimeDirector registered test");
            var director = directorRoot.AddComponent<CombatLockBreakRuntimeDirector>();
            OrkPartyBridge party = null;
            try
            {
                party = partyRoot.AddComponent<OrkPartyBridge>();
                EchoWellBattlePresentationScope.Register(party);
                Assert.That(EchoWellBattlePresentationScope.IsRegisteredFor(party), Is.True);

                var s0 = new[]
                {
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 20, 20, false, true, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 2", 20, 20, false, false, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 3", 20, 20, false, false, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Sound-borrowing Beast", 40, 40, false, false, true)
                };
                var s1 = new[]
                {
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 1", 20, 20, true, false, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 2", 20, 20, false, true, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Rescuer 3", 20, 20, false, false, false),
                    new OrkPartyBridge.BattleUnitSnapshot("Sound-borrowing Beast", 40, 40, false, false, true)
                };

                // Not yet running in ORK: nothing attaches.
                Assert.That(director.ObserveBattleFrame(party, false, null, null), Is.False);
                Assert.That(director.IsBattleAttached, Is.False);

                Assert.That(director.ObserveBattleFrame(party, true, s0, "EchoWellTrial"), Is.True);
                Assert.That(director.IsBattleAttached, Is.True);
                Assert.That(director.ActiveMode, Is.EqualTo(BattleContextMode.EchoWellParty));
                Assert.That(director.HudView, Is.Not.Null);
                Assert.That(directorRoot.GetComponentInChildren<GraphicRaycaster>(), Is.Null,
                    "Runtime lock-break HUD must never block ORK battle clicks.");
                Assert.That(BattleClashVfxDirector.DetectContextFor(party, false, 3),
                    Is.EqualTo(BattleContextMode.EchoWellParty));
                Assert.That(BattleClashVfxDirector.FormatContextSubtitle(
                    BattleClashVfxDirector.DetectContextFor(party, false, 3), zh: false),
                    Does.Contain("ECHO WELL"));

                // The same HUD keeps observing ORK snapshots: a verified Guard
                // builds shared momentum exactly as before.
                Assert.That(director.ObserveBattleFrame(party, true, s1, "EchoWellTrial"), Is.True);
                Assert.That(director.Adapter.EchoWellTracker.Momentum.Current, Is.EqualTo(2));
                Assert.That(director.HudView.MomentumLabel.text, Does.Contain("2/3"));

                // ORK reports the battle over: the HUD leaves with it.
                Assert.That(director.ObserveBattleFrame(party, false, null, null), Is.False);
                Assert.That(director.IsBattleAttached, Is.False);
                Assert.That(director.HudView, Is.Null);
                Assert.That(directorRoot.transform.childCount, Is.Zero);

                // A Whitewater scene still never gets the HUD, even if registered.
                Assert.That(director.ObserveBattleFrame(party, true, s0, "S00WhitewaterCrossing"),
                    Is.False);
                Assert.That(director.IsBattleAttached, Is.False);
                Assert.That(directorRoot.transform.childCount, Is.Zero);
            }
            finally
            {
                EchoWellBattlePresentationScope.Clear(party);
                director.DetachBattle();
                UnityEngine.Object.DestroyImmediate(directorRoot);
                UnityEngine.Object.DestroyImmediate(partyRoot);
            }
        }

        [Test]
        public void EchoWellRegistrationClearsWhenTrialBattleOrSceneEnds()
        {
            var partyRoot = new GameObject("Echo Well trial ORK party (lifetime)");
            var directorRoot = new GameObject("CombatLockBreakRuntimeDirector lifetime test");
            var director = directorRoot.AddComponent<CombatLockBreakRuntimeDirector>();
            OrkPartyBridge party = null;
            try
            {
                party = partyRoot.AddComponent<OrkPartyBridge>();
                var snapshots = ThreeAllyMainlineBattle();

                // Trial battle won: the trial clears its own registration.
                EchoWellBattlePresentationScope.Register(party);
                Assert.That(EchoWellBattlePresentationScope.Clear(party), Is.True);
                Assert.That(EchoWellBattlePresentationScope.IsRegistered, Is.False);
                Assert.That(EchoWellBattlePresentationScope.Owner, Is.Null);

                // A live HUD is torn down as soon as the registration ends.
                EchoWellBattlePresentationScope.Register(party);
                Assert.That(director.ObserveBattleFrame(party, true, snapshots, "EchoWellTrial"), Is.True);
                EchoWellBattlePresentationScope.Clear(party);
                Assert.That(director.ObserveBattleFrame(party, true, snapshots, "EchoWellTrial"), Is.False);
                Assert.That(director.IsBattleAttached, Is.False);
                Assert.That(director.ActiveMode, Is.EqualTo(BattleContextMode.Generic));
                Assert.That(directorRoot.transform.childCount, Is.Zero);

                // Scene end: the trial party is destroyed with its scene, and
                // the next scene's battles see no registration.
                EchoWellBattlePresentationScope.Register(party);
                Assert.That(EchoWellBattlePresentationScope.IsRegistered, Is.True);
                UnityEngine.Object.DestroyImmediate(partyRoot);
                partyRoot = null;
                Assert.That(EchoWellBattlePresentationScope.IsRegistered, Is.False,
                    "A destroyed trial party must not keep Echo Well presentation registered.");
                Assert.That(EchoWellBattlePresentationScope.Owner, Is.Null);

                var nextSceneRoot = new GameObject("next scene ORK party");
                try
                {
                    var nextParty = nextSceneRoot.AddComponent<OrkPartyBridge>();
                    Assert.That(director.ObserveBattleFrame(nextParty, true, snapshots, "MainlineHarbor"),
                        Is.False);
                    Assert.That(director.IsBattleAttached, Is.False);
                    Assert.That(BattleClashVfxDirector.DetectContextFor(nextParty, false, 3),
                        Is.EqualTo(BattleContextMode.Generic));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(nextSceneRoot);
                }

                Assert.Throws<System.ArgumentNullException>(() =>
                    EchoWellBattlePresentationScope.Register(null));
            }
            finally
            {
                EchoWellBattlePresentationScope.Clear(party);
                director.DetachBattle();
                UnityEngine.Object.DestroyImmediate(directorRoot);
                if (partyRoot != null)
                    UnityEngine.Object.DestroyImmediate(partyRoot);
            }
        }

        // The trial-only battle directors are created on demand by the Echo
        // Well trial when it registers its own ORK encounter. A scene-load
        // bootstrap would put them (and their per-frame update) into every
        // session, including the mainline Title and S00 flow.
        [Test]
        public void TrialBattleDirectorsHaveNoSceneLoadBootstrapAndCreateNothingOutsidePlayMode()
        {
            Assert.That(RpgLazyEffectHost.CanCreate, Is.False, "EditMode must never create a director host.");
            const BindingFlags anyStatic = BindingFlags.Static | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var problems = new List<string>();
            foreach (System.Type type in new[]
            {
                typeof(CombatLockBreakRuntimeDirector), typeof(BattleClashVfxDirector),
                typeof(BattleFeelAndTelegraphDirector)
            })
            {
                foreach (MethodInfo method in type.GetMethods(anyStatic))
                {
                    foreach (RuntimeInitializeOnLoadMethodAttribute hook in
                             method.GetCustomAttributes<RuntimeInitializeOnLoadMethodAttribute>(false))
                    {
                        if (hook.loadType != RuntimeInitializeLoadType.SubsystemRegistration)
                            problems.Add(type.Name + "." + method.Name + ": " + hook.loadType + " bootstrap");
                    }
                }

                MethodInfo ensure = type.GetMethod("EnsureInstance", anyStatic, null,
                    System.Type.EmptyTypes, null);
                if (ensure == null)
                {
                    problems.Add(type.Name + ": missing on-demand EnsureInstance()");
                    continue;
                }
                var before = new HashSet<UnityEngine.Object>(UnityEngine.Object.FindObjectsByType(type,
                    FindObjectsInactive.Include, FindObjectsSortMode.None));
                ensure.Invoke(null, null);
                foreach (UnityEngine.Object found in UnityEngine.Object.FindObjectsByType(type,
                    FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (before.Contains(found))
                        continue;
                    problems.Add(type.Name + ": EditMode EnsureInstance created a host");
                    UnityEngine.Object.DestroyImmediate(((Component)found).gameObject);
                }
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
