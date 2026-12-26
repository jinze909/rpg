using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Runs the S00 solo bridgehead setup against three real ORK enemies:
    /// each takes its own hits and falls on its own, the hero keeps acting
    /// while any enemy stands, and the extra enemies leave no ORK residue.
    /// Also records the native Turn Based order (hero before enemies).
    /// </summary>
    public sealed class S00MultiEnemyOrkBattleTests
    {
        private const float WaitSeconds = 10f;
        private const int HeroTestHealth = 30;
        // A plain blow (no reeling bonus) in the tuned tutorial.
        private const int Blow = S00BridgeheadTutorialTuning.DefaultHeroAttack;

        [Test]
        public void ChooserStaysAvailableWhileAnyEnemyLives()
        {
            // Every alive/dead combination of one to three enemies. The
            // battle is unresolved (the chooser may still be pending) while
            // any enemy stands, regardless of which enemy fell first.
            for (int count = 1; count <= OrkPartyBridge.MaxEnemyRoster; count++)
            {
                for (int mask = 0; mask < 1 << count; mask++)
                {
                    var dead = new bool[count];
                    float remainingHp = 0f;
                    for (int i = 0; i < count; i++)
                    {
                        dead[i] = (mask & (1 << i)) != 0;
                        if (!dead[i])
                            remainingHp += 2f;
                    }
                    bool anyStanding = dead.Any(isDead => !isDead);
                    string context = $"enemies={count} dead=[{string.Join(",", dead)}]";
                    Assert.That(OrkPartyBridge.AnyEnemyStanding(dead), Is.EqualTo(anyStanding), context);
                    Assert.That(OrkPartyBridge.IsBattleChooserPending(-1, !anyStanding, remainingHp),
                        Is.EqualTo(anyStanding),
                        $"Waiting for the next chooser must last while any enemy stands ({context}).");
                    for (int chooser = 0; chooser < 3; chooser++)
                        Assert.That(OrkPartyBridge.IsBattleChooserPending(chooser, !anyStanding, remainingHp),
                            Is.False, $"An active chooser is never pending ({context}, chooser={chooser}).");
                }
            }
            Assert.That(OrkPartyBridge.AnyEnemyStanding(null), Is.False);
            Assert.That(OrkPartyBridge.AnyEnemyStanding(new bool[0]), Is.False);
        }

        [UnityTest]
        public IEnumerator ThreeOrkEnemiesTakeHitsAndFallIndependently()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworkInitialization();

            // Construct the long-lived battle iterator only after the Play
            // Mode domain reload, as in the Echo Well ORK battle tests.
            yield return RunThreeEnemyBattleAfterInitialization();
        }

        private static IEnumerator RunThreeEnemyBattleAfterInitialization()
        {
            var entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entrance != null, Is.True, "Bootstrap must expose its saved S00 entrance.");
            var party = entrance.GetComponent<OrkPartyBridge>();
            var defence = entrance.GetComponent<WhitewaterDefenseEncounter>();
            Assert.That(party, Is.Not.Null, "The S00 entrance must own the ORK party bridge.");
            Assert.That(defence, Is.Not.Null, "The S00 entrance must own the ORK bridgehead defence.");

            if (!party.enabled)
                party.enabled = true;
            float deadline = Time.realtimeSinceStartup + 35f;
            while (!party.IsReady && string.IsNullOrEmpty(party.InitializationError) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(party.IsReady, Is.True,
                "The ORK party must initialize: " + (party.InitializationError ?? "timeout"));
            Assert.That(party.EnemyGroup.GetGroup().Count, Is.EqualTo(1),
                "The saved enemy group starts with exactly one member.");
            Assert.That(party.Enemies.Count, Is.EqualTo(1));
            Assert.That(party.Enemies[0], Is.SameAs(party.Beast));

            Combatant hero = party.Members[0];
            int heroHpBefore = hero.Status[OrkPartyBridge.HealthStatusIndex].GetValue();
            int heroMaxBefore = hero.Status[OrkPartyBridge.HealthStatusIndex].GetMaxValue();
            bool keepPrefabBefore = party.Beast.Setting.Death.deathKeepPrefab;
            int[] experienceBefore = party.Members
                .Select(member => member.Status[OrkPartyBridge.ExperienceStatus].GetValue()).ToArray();
            int inventoryBefore = InventoryQuantity(hero);
            Assert.That(party.PlayerGroup.GetBattle().Count, Is.EqualTo(3));

            // A spawn/release/spawn cycle must not accumulate enemies.
            yield return party.EnsureEnemyRoster(3);
            Assert.That(party.LastRosterSucceeded, Is.True, "ORK must register three real enemies.");
            Assert.That(party.Enemies.Count, Is.EqualTo(3), "The roster must grow to three real enemies.");
            Assert.That(party.EnemyGroup.GetGroup().Count, Is.EqualTo(3));
            Combatant[] firstBatch = party.Enemies.Skip(1).ToArray();
            GameObject[] firstBatchActors = firstBatch.Select(enemy => enemy.GameObject).ToArray();
            party.ReleaseExtraEnemies();
            yield return null;
            AssertExtrasReleased(party, firstBatch, firstBatchActors, "after the first release");

            yield return party.EnsureEnemyRoster(3);
            Assert.That(party.LastRosterSucceeded, Is.True);
            Assert.That(party.Enemies.Count, Is.EqualTo(3), "A second roster request must yield 3, not 5.");
            Assert.That(party.EnemyGroup.GetGroup().Count, Is.EqualTo(3));
            Combatant[] enemies = party.Enemies.ToArray();
            Combatant[] extras = enemies.Skip(1).ToArray();
            GameObject[] extraActors = extras.Select(enemy => enemy.GameObject).ToArray();
            Assert.That(enemies.Distinct().Count(), Is.EqualTo(3), "The three enemies must be distinct combatants.");
            Assert.That(extraActors.All(actor => actor != null && actor.activeInHierarchy), Is.True);
            foreach (Combatant enemy in enemies)
            {
                Assert.That(party.EnemyGroup.IsMember(enemy), Is.True, "Every enemy must belong to the ORK enemy group.");
                // ORK registers combatants only while Maki.Game.Running; the
                // extras must match the saved Beast either way.
                Assert.That(ORK.Game.Combatants.GetAll().Contains(enemy),
                    Is.EqualTo(ORK.Game.Combatants.GetAll().Contains(party.Beast)),
                    "Every enemy must share the saved Beast's ORK registration state.");
            }
            Assert.That(party.EnemyGroup.BattleSystem, Is.SameAs(party.TurnBasedAsset.Settings));

            var turnBased = party.TurnBasedAsset.Settings.settings as TurnBasedBattleSystem;
            Assert.That(turnBased, Is.Not.Null, "The saved S00 battle system must be Turn Based.");

            BattleSystem runningSystem = null;
            bool? completed = null;
            // Listen to ORK before the battle exists so no turn is missed.
            var recorder = new TurnOrderRecorder(hero, enemies);
            recorder.Attach();
            try
            {
                Assert.That(defence.Begin(victory => completed = victory, null), Is.True);
                // Begin applies the S00 solo setup synchronously.
                CollectionAssert.AreEqual(new[] { hero }, party.PlayerGroup.GetBattle(),
                    "S00 fights with the hero alone.");
                // Test setup only, before any action: give the hero room for
                // five rounds against three spears and distinct enemy HP.
                // The tutorial writes the same numbers into ORK and its own
                // turn state, so the first chooser needs no adoption.
                S00BridgeheadTutorial tutorial = defence.Tutorial;
                Assert.That(tutorial, Is.Not.Null);
                deadline = Time.realtimeSinceStartup + 12f;
                while (!tutorial.IsPrepared && defence.IsActive && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(tutorial.IsPrepared, Is.True, "The tutorial must prepare its first turn.");
                Assert.That(tutorial.HasCommitted, Is.False);
                tutorial.Prepare(new S00TutorialState(0, HeroTestHealth, Blow, 2 * Blow, 2 * Blow, 0, 0));

                deadline = Time.realtimeSinceStartup + 12f;
                while (!party.BattleInProgress && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(party.BattleInProgress, Is.True, "The three-enemy ORK battle must start.");
                // ORK runs the battle system chosen by its battle arena;
                // record it for the turn-order spike below.
                runningSystem = ORK.Battle.System;
                Assert.That(runningSystem, Is.Not.Null);
                List<Combatant> inBattle = ORK.Game.Combatants.GetInBattle();
                Assert.That(inBattle.Contains(hero), Is.True);
                foreach (Combatant enemy in enemies)
                    Assert.That(inBattle.Contains(enemy), Is.True, "Every enemy must join the ORK battle.");
                CollectionAssert.AreEqual(new[] { Blow, 2 * Blow, 2 * Blow }, enemies.Select(Hp).ToArray(),
                    "Each enemy keeps its own HP.");

                // Hit in a non-default order: 1, then 2, then 0.
                yield return HitAndExpectOnlyTarget(party, defence, enemies, 1);
                yield return HitAndExpectOnlyTarget(party, defence, enemies, 2);
                int inBattleBeforeFirstFall = ORK.Game.Combatants.GetInBattle().Count;
                yield return HitAndExpectOnlyTarget(party, defence, enemies, 0);

                // Enemy 0 fell first; the other two still stand.
                deadline = Time.realtimeSinceStartup + WaitSeconds;
                while ((!enemies[0].Status.IsDead || ORK.Game.Combatants.GetInBattle().Contains(enemies[0])) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(enemies[0].Status.IsDead, Is.True);
                Assert.That(enemies[1].Status.IsDead || enemies[2].Status.IsDead, Is.False,
                    "Killing enemy 0 must not kill the others.");
                Assert.That(ORK.Game.Combatants.GetInBattle().Contains(enemies[0]), Is.False,
                    "A fallen enemy leaves the ORK battle.");
                Assert.That(ORK.Game.Combatants.GetInBattle().Count, Is.EqualTo(inBattleBeforeFirstFall - 1));
                Assert.That(party.BattleInProgress, Is.True, "Two live enemies keep the battle running.");
                Assert.That(party.AllEnemiesDefeated, Is.False);
                Assert.That(party.EncounterWon, Is.False);
                Assert.That(party.EncounterFailed, Is.False);

                // The soft-lock regression: the hero must still get a turn.
                yield return WaitForHeroChooser(party, "after enemy 0 fell");
                Assert.That(party.FirstLiveEnemy, Is.SameAs(enemies[1]));
                Assert.That(party.ReadyBaseAttackerIndex, Is.EqualTo(0));
                Assert.That(party.GetReadyBaseAttackerIndex(enemies[0]), Is.EqualTo(-1),
                    "A fallen enemy cannot be targeted.");
                Assert.That(party.TryAttackEnemy(enemies[0]), Is.False);

                yield return HitAndExpectOnlyTarget(party, defence, enemies, 1);
                deadline = Time.realtimeSinceStartup + WaitSeconds;
                while (!enemies[1].Status.IsDead && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(enemies[1].Status.IsDead, Is.True);
                Assert.That(enemies[2].Status.IsDead, Is.False);
                Assert.That(party.EncounterWon, Is.False, "Victory waits for the last enemy.");

                yield return HitAndExpectOnlyTarget(party, defence, enemies, 2);
                deadline = Time.realtimeSinceStartup + WaitSeconds;
                while (!party.EncounterWon && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(enemies.All(enemy => enemy.Status.IsDead), Is.True);
                Assert.That(party.EncounterWon, Is.True,
                    $"Native ORK victory after all three fell. InProgress={party.BattleInProgress}, " +
                    $"Failed={party.EncounterFailed}.");
                Assert.That(hero.Status.IsDead, Is.False);
            }
            finally
            {
                recorder.Detach();
                // Turn-order spike evidence (PR2 depends on the hero acting
                // first) is logged even when an earlier assertion failed.
                var runningTurns = runningSystem?.settings as TurnBasedBattleSystem;
                Debug.Log($"RPG_S00_TURN_ORDER mode={turnBased.mode} " +
                    $"runningMode={(runningTurns != null ? runningTurns.mode.ToString() : "unknown")} " +
                    $"runningIsSavedAsset={ReferenceEquals(runningSystem, party.TurnBasedAsset.Settings)} " +
                    $"invert={turnBased.invertTurnOrder} alternating={turnBased.alternatingTurnOrder} " +
                    $"dynamic={turnBased.dynamicCombat} order={string.Join(",", recorder.Tokens)}");
            }

            var running = runningSystem.settings as TurnBasedBattleSystem;
            Assert.That(turnBased.mode, Is.EqualTo(TurnBasedMode.Classic),
                "The saved S00 battle system is expected to use Classic turns.");
            Assert.That(running, Is.Not.Null, "The running S00 battle must be Turn Based.");
            Assert.That(running.mode, Is.EqualTo(TurnBasedMode.Classic),
                "The running S00 battle is expected to use Classic turns.");
            recorder.AssertHeroActsBeforeEnemies();

            defence.Stop();
            party.ReleaseExtraEnemies();
            yield return null;
            Assert.That(completed, Is.Null, "An external stop must not report a result.");
            Assert.That(defence.IsActive, Is.False);
            AssertExtrasReleased(party, extras, extraActors, "after Stop and release");
            Assert.That(ORK.Game.Combatants.GetInBattle().Count, Is.EqualTo(0));
            Assert.That(party.PlayerGroup.GetBattle().Count, Is.EqualTo(3),
                "Stop restores the native party roster.");
            Assert.That(hero.Status[OrkPartyBridge.HealthStatusIndex].GetMaxValue(), Is.EqualTo(heroMaxBefore),
                "The S00 hero health override must be scoped to the encounter.");
            Assert.That(hero.Status[OrkPartyBridge.HealthStatusIndex].GetValue(), Is.EqualTo(heroHpBefore));
            Assert.That(party.Beast.Setting.Death.deathKeepPrefab, Is.EqualTo(keepPrefabBefore),
                "The shared ORK death rule must be restored.");
            CollectionAssert.AreEqual(experienceBefore, party.Members
                    .Select(member => member.Status[OrkPartyBridge.ExperienceStatus].GetValue()).ToArray(),
                "Three defeated S00 enemies must not change ORK experience.");
            Assert.That(InventoryQuantity(hero), Is.EqualTo(inventoryBefore),
                "Three defeated S00 enemies must not change the ORK inventory.");
            foreach (Combatant combatant in party.Members.Concat(party.Enemies))
                Assert.That(S00VariableKeys(combatant), Is.Empty,
                    "No rpg.combat.s00.* variable may survive the encounter.");
        }

        private static IEnumerator HitAndExpectOnlyTarget(OrkPartyBridge party,
            WhitewaterDefenseEncounter defence, Combatant[] enemies, int target)
        {
            yield return WaitForHeroChooser(party, $"before hitting enemy {target}");
            int[] before = enemies.Select(Hp).ToArray();
            Assert.That(party.GetReadyBaseAttackerIndex(enemies[target]), Is.EqualTo(0),
                $"The hero must be able to target live enemy {target}.");
            // The bridgehead's own Attack command: the tutorial queues it as
            // an ORK action and ORK applies the damage.
            float ready = Time.realtimeSinceStartup + WaitSeconds;
            while (!defence.CanAttackTarget(target) && Time.realtimeSinceStartup < ready)
                yield return null;
            Assert.That(defence.TryAttackTarget(target), Is.True,
                $"ORK must accept the hero's attack on enemy {target}.");
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (Hp(enemies[target]) >= before[target] && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Hp(enemies[target]), Is.EqualTo(before[target] - Blow),
                $"The hero's attack must deal one plain blow of ORK damage to enemy {target}.");
            for (int i = 0; i < enemies.Length; i++)
                if (i != target)
                    Assert.That(Hp(enemies[i]), Is.EqualTo(before[i]),
                        $"Hitting enemy {target} must not change enemy {i}.");
        }

        private static IEnumerator WaitForHeroChooser(OrkPartyBridge party, string context)
        {
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (party.ChoosingRescuerIndex != 0 && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(0),
                $"The hero must get a live ORK turn {context}. InProgress={party.BattleInProgress}, " +
                $"AllDefeated={party.AllEnemiesDefeated}.");
        }

        private static void AssertExtrasReleased(OrkPartyBridge party, Combatant[] extras,
            GameObject[] actors, string context)
        {
            Assert.That(party.Enemies.Count, Is.EqualTo(1), context);
            Assert.That(party.Enemies[0], Is.SameAs(party.Beast), context);
            Assert.That(party.EnemyGroup.GetGroup().Count, Is.EqualTo(1),
                $"The enemy group returns to one member {context}.");
            Assert.That(party.EnemyGroup.IsMember(party.Beast), Is.True, context);
            List<Combatant> registered = ORK.Game.Combatants.GetAll();
            foreach (Combatant extra in extras)
            {
                Assert.That(registered.Contains(extra), Is.False,
                    $"A released enemy must leave ORK.Game.Combatants {context}.");
                Assert.That(party.EnemyGroup.IsMember(extra), Is.False, context);
            }
            foreach (GameObject actor in actors)
                Assert.That(actor == null, Is.True, $"A released enemy actor must be destroyed {context}.");
        }

        private static int Hp(Combatant combatant) =>
            combatant.Status[OrkPartyBridge.HealthStatusIndex].GetValue();

        private static int InventoryQuantity(Combatant combatant)
        {
            var inventory = combatant.Inventory;
            int total = 0;
            foreach (GamingIsLove.ORKFramework.IShortcut item in inventory.Items.GetAll())
                total += item.Quantity;
            foreach (GamingIsLove.ORKFramework.IShortcut item in inventory.Equipment.GetAll())
                total += item.Quantity;
            foreach (GamingIsLove.ORKFramework.IShortcut item in inventory.Currencies.GetAll())
                total += item.Quantity;
            return total;
        }

        private static List<string> S00VariableKeys(Combatant combatant)
        {
            var keys = new List<string>();
            VariableHandler variables = combatant.Variables;
            keys.AddRange(variables.GetIntKeys());
            keys.AddRange(variables.GetFloatKeys());
            keys.AddRange(variables.GetBoolKeys());
            keys.AddRange(variables.GetStringKeys());
            return keys.Where(key => key != null && key.StartsWith("rpg.combat.s00.")).ToList();
        }

        /// <summary>
        /// Records ORK's own choosing/action events: "H?" when the hero starts
        /// choosing, "H" when the hero's action starts, "E{i}" when enemy i's
        /// action starts. Death/join bookkeeping actions are ignored.
        /// </summary>
        private sealed class TurnOrderRecorder
        {
            private const string HeroChoosing = "H?";
            private const string HeroAction = "H";
            private readonly Combatant hero;
            private readonly Combatant[] enemies;
            private readonly Notify onHeroChoosing;
            private readonly Notify onHeroAction;
            private readonly Notify[] onEnemyAction;
            private readonly List<bool[]> aliveAtChoice = new List<bool[]>();
            private bool attached;

            public readonly List<string> Tokens = new List<string>();
            public readonly List<string> Violations = new List<string>();

            public TurnOrderRecorder(Combatant hero, Combatant[] enemies)
            {
                this.hero = hero;
                this.enemies = enemies;
                onHeroChoosing = OnHeroChoosing;
                onHeroAction = OnHeroAction;
                onEnemyAction = new Notify[enemies.Length];
                for (int i = 0; i < enemies.Length; i++)
                {
                    int index = i;
                    onEnemyAction[i] = () => OnEnemyAction(index);
                }
            }

            public void Attach()
            {
                if (attached)
                    return;
                attached = true;
                hero.Events.ChoosingStateChangedSimple += onHeroChoosing;
                hero.Events.CurrentActionChangedSimple += onHeroAction;
                for (int i = 0; i < enemies.Length; i++)
                    enemies[i].Events.CurrentActionChangedSimple += onEnemyAction[i];
            }

            public void Detach()
            {
                if (!attached)
                    return;
                attached = false;
                hero.Events.ChoosingStateChangedSimple -= onHeroChoosing;
                hero.Events.CurrentActionChangedSimple -= onHeroAction;
                for (int i = 0; i < enemies.Length; i++)
                    enemies[i].Events.CurrentActionChangedSimple -= onEnemyAction[i];
            }

            private static bool IsTurnAction(BaseAction action) =>
                action != null && !action.IsType(ActionType.Death) && !action.IsType(ActionType.Join) &&
                !action.IsType(ActionType.ChangeMember) && !action.IsType(ActionType.GridMove);

            private void OnHeroChoosing()
            {
                if (!hero.Actions.IsChoosing)
                    return;
                // ORK may reopen the same chooser; one marker per hero turn.
                if (Tokens.Count > 0 && Tokens[Tokens.Count - 1] == HeroChoosing)
                    return;
                Tokens.Add(HeroChoosing);
                aliveAtChoice.Add(enemies.Select(enemy => !enemy.Status.IsDead).ToArray());
            }

            private void OnHeroAction()
            {
                if (IsTurnAction(hero.Actions.Current))
                    Tokens.Add(HeroAction);
            }

            private void OnEnemyAction(int index)
            {
                if (!IsTurnAction(enemies[index].Actions.Current))
                    return;
                if (hero.Actions.IsChoosing)
                    Violations.Add($"E{index} started an action while the hero was choosing " +
                        $"(battle turn {ORK.Battle.Turn}).");
                Tokens.Add("E" + index);
            }

            public void AssertHeroActsBeforeEnemies()
            {
                int firstChoice = Tokens.IndexOf(HeroChoosing);
                Assert.That(firstChoice, Is.GreaterThanOrEqualTo(0), "The hero never started choosing.");
                for (int i = 0; i < firstChoice; i++)
                    Violations.Add($"{Tokens[i]} acted before the hero's first choice.");

                // A round runs from one hero choice to the next one.
                var starts = new List<int>();
                for (int i = 0; i < Tokens.Count; i++)
                    if (Tokens[i] == HeroChoosing)
                        starts.Add(i);
                int fullRounds = 0;
                for (int round = 0; round + 1 < starts.Count; round++)
                {
                    List<string> actions = Tokens.GetRange(starts[round] + 1,
                        starts[round + 1] - starts[round] - 1);
                    string label = $"round {round + 1} [{string.Join(",", actions)}]";
                    if (actions.Count == 0 || actions[0] != HeroAction)
                        Violations.Add($"The hero did not act first in {label}.");
                    if (actions.Count(token => token == HeroAction) != 1)
                        Violations.Add($"The hero must act exactly once in {label}.");
                    for (int e = 0; e < enemies.Length; e++)
                        if (actions.Count(token => token == "E" + e) > 1)
                            Violations.Add($"E{e} acted more than once in {label}.");

                    // When nobody fell during the round, every live enemy
                    // must act exactly once before the hero chooses again.
                    bool[] aliveBefore = aliveAtChoice[round];
                    bool[] aliveAfter = aliveAtChoice[round + 1];
                    if (!aliveBefore.SequenceEqual(aliveAfter))
                        continue;
                    fullRounds++;
                    for (int e = 0; e < enemies.Length; e++)
                        if (aliveBefore[e] && !actions.Contains("E" + e))
                            Violations.Add($"Live enemy E{e} did not act in {label}.");
                }

                Assert.That(fullRounds, Is.GreaterThanOrEqualTo(2),
                    $"At least two full rounds must be observed: {string.Join(",", Tokens)}");
                Assert.That(Violations, Is.Empty,
                    "ORK must let the hero act before the enemies every round: " +
                    string.Join(" | ", Violations));
            }
        }

        private static IEnumerator WaitForFrameworkInitialization()
        {
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;

            Assert.That(Maki.Initialized, Is.True, "Makinom did not finish loading the saved project.");
            Assert.That(ORK.Initialized, Is.True, "ORK did not initialize from the saved Bootstrap scene.");
        }

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            // Best effort after a failure: stop the S00 encounter, then hand
            // back the extra ORK enemies before leaving Play Mode.
            if (EditorApplication.isPlaying)
            {
                var entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
                var defence = entrance != null ? entrance.GetComponent<WhitewaterDefenseEncounter>() : null;
                var party = entrance != null ? entrance.GetComponent<OrkPartyBridge>() : null;
                try
                {
                    if (defence != null && defence.IsActive)
                        defence.Stop();
                }
                catch (System.Exception error)
                {
                    Debug.LogWarning("S00 multi-enemy teardown could not stop the defence: " + error.Message);
                }
                try
                {
                    if (party != null && party.IsReady && !party.BattleStarted && !party.RosterChanging)
                        party.ReleaseExtraEnemies();
                }
                catch (System.Exception error)
                {
                    Debug.LogWarning("S00 multi-enemy teardown could not release enemies: " + error.Message);
                }
            }

            if (EditorApplication.isPlaying && ORK.Initialized &&
                ORK.Game.Combatants.GetInBattle().Count > 0)
            {
                ORK.Game.Combatants.EndBattle();
                yield return null;
            }

            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
