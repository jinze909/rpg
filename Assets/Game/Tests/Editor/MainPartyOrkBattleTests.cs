using System.Collections;
using System.Linq;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    public sealed class MainPartyOrkBattleTests
    {
        [Test]
        public void RosterCopiesSeatsAndRejectsMissingOrUnsupportedFormations()
        {
            var first = new OrkBattleSeat("Lead");
            var allies = new[] { first, new OrkBattleSeat("Support", Vector2.left) };
            var enemies = new[] { new OrkBattleSeat("Scout") };
            var roster = new OrkPartyRoster(allies, enemies);
            allies[1] = first;
            enemies[0] = first;
            Assert.That(roster.Allies[1].Name, Is.EqualTo("Support"));
            Assert.That(roster.Allies[1].Offset, Is.EqualTo(Vector2.left));
            Assert.That(roster.Enemies[0].Name, Is.EqualTo("Scout"));
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new OrkPartyRoster(allies, new OrkBattleSeat[0]));
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new OrkPartyRoster(new[] { first, first, first, first }, enemies));
            Assert.Throws<System.ArgumentException>(() =>
                new OrkPartyRoster(new[] { new OrkBattleSeat("Lead", reserve: true) }, enemies));
        }

        [UnityTest]
        public IEnumerator TwoAlliesDefeatTwoEnemiesThroughOrkBaseAttacks()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return RunBattle();
        }

        private static IEnumerator RunBattle()
        {
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);

            // Borrow only the serialized ORK assets and scene anchors. No
            // chapter entry, tutorial commands, trial controller or HUD input.
            var party = Object.FindAnyObjectByType<OrkPartyBridge>();
            Assert.That(party != null, Is.True);
            var roster = new OrkPartyRoster(
                new[] { new OrkBattleSeat("Lead"), new OrkBattleSeat("Partner", Vector2.left) },
                new[] { new OrkBattleSeat("Scout"), new OrkBattleSeat("Sentry", Vector2.right) });
            Assert.That(party.TryConfigure(roster), Is.True);
            party.enabled = true;
            deadline = EditorApplication.timeSinceStartup + 35;
            while (!party.IsReady && party.InitializationError == null && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(party.IsReady, Is.True, party.InitializationError ?? "Roster initialization timed out.");
            Assert.That(party.TryConfigure(roster), Is.False);
            Assert.That(party.Members.Count, Is.EqualTo(2));
            Assert.That(party.Enemies.Count, Is.EqualTo(2));
            Assert.That(party.Actors[1].name, Is.EqualTo("Partner"));
            Assert.That(party.Enemies[1].GameObject.name, Does.Contain("Sentry"));
            var enemies = party.Enemies.ToArray();
            var units = party.Members.Concat(enemies).ToArray();
            Assert.That(units.Distinct().Count(), Is.EqualTo(4));
            var death = party.PrimaryEnemy.Setting.Death;
            bool keep = death.deathKeepPrefab;
            try
            {
                // The saved first opponent shares the Bootstrap prefab root.
                // Preserve it for inspection after ORK retires the combatant.
                death.deathKeepPrefab = true;
                foreach (var ally in party.Members)
                    PrepareHealth(ally, 20);
                foreach (var enemy in enemies)
                    PrepareHealth(enemy, 1);
                Assert.That(party.TryStartDirectEncounter(), Is.True);
                deadline = EditorApplication.timeSinceStartup + 15;
                while (ORK.Game.Combatants.GetInBattle().Count < 4 && EditorApplication.timeSinceStartup < deadline)
                    yield return null;
                CollectionAssert.AreEquivalent(units, ORK.Game.Combatants.GetInBattle());
                Assert.That(party.BattleInProgress, Is.True);
                Assert.That(party.EncounterWon, Is.False);
                // Defeat the original enemy first. The second must still
                // have an independent turn and remain a legal ORK target.
                foreach (var target in enemies)
                {
                    deadline = EditorApplication.timeSinceStartup + 15;
                    // Turn Based queues the entire party before resolving
                    // attacks. Give the other member a real, non-damaging
                    // action so each round tests precisely one target.
                    while (!party.CanGuard(party.ChoosingMemberIndex) && EditorApplication.timeSinceStartup < deadline)
                        yield return null;
                    int defender = party.ChoosingMemberIndex;
                    Assert.That(party.TryGuard(), Is.True, "The first chooser must commit a defence.");
                    while (party.GetReadyBaseAttackerIndex(target) != 1 - defender &&
                           EditorApplication.timeSinceStartup < deadline)
                        yield return null;
                    int attacker = party.GetReadyBaseAttackerIndex(target);
                    Assert.That(attacker, Is.EqualTo(1 - defender), "The other member must have the next command.");
                    Assert.That(party.FirstLiveEnemy, Is.SameAs(target));
                    Assert.That(party.TryAttackEnemy(target), Is.True);
                    Debug.Log($"RPG_PARTY_ORDER defence={defender} attack={attacker} target={target.GameObject.name}");
                    while (!target.Status.IsDead && EditorApplication.timeSinceStartup < deadline)
                        yield return null;
                    Assert.That(target.Status.IsDead, Is.True, "The ORK base attack must retire this opponent. " +
                        $"HP={target.Status[OrkPartyBridge.HealthStatusIndex].GetValue()} " +
                        $"chooser={party.ChoosingMemberIndex} inBattle={party.BattleInProgress}");
                    Debug.Log($"RPG_PARTY_RESOLVED dead={enemies.Count(e => e.Status.IsDead)}");
                    if (target == enemies[0])
                    {
                        Assert.That(enemies[1].Status.IsDead, Is.False);
                        Assert.That(party.BattleInProgress, Is.True);
                        Assert.That(party.EncounterWon, Is.False);
                    }
                }
                deadline = EditorApplication.timeSinceStartup + 12;
                while (!party.EncounterWon && EditorApplication.timeSinceStartup < deadline)
                    yield return null;
                Assert.That(party.EncounterWon, Is.True);
                Assert.That(party.EncounterFailed || party.BattleInProgress, Is.False);
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
            }
            finally
            {
                death.deathKeepPrefab = keep;
                if (party != null)
                {
                    party.ResetEncounter();
                    party.ReleaseExtraEnemies();
                }
            }
        }

        private static void PrepareHealth(Combatant unit, int value)
        {
            var hp = unit.Status[OrkPartyBridge.HealthStatusIndex];
            hp.MaxStatusValue?.InitValue(value);
            hp.InitValue(value);
        }

        [UnityTearDown]
        public IEnumerator ExitBattle()
        {
            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
