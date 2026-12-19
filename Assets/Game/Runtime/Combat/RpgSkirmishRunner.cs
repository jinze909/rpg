using System;
using System.Collections.Generic;
using GamingIsLove.ORKFramework;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgSkirmishPhase
    {
        /// <summary>Registering the ORK party and opponents.</summary>
        Loading = 0,
        Fighting = 1,
        /// <summary>ORK ended the battle with every opponent down.</summary>
        Won = 2,
        /// <summary>ORK ended the battle with the whole party down.</summary>
        Lost = 3,
        /// <summary>Waiting for ORK to release the last attempt before a retry.</summary>
        Restarting = 4,
        /// <summary>The fight cannot run here (no scene ORK assets, or ORK refused it).</summary>
        Unavailable = 5
    }

    /// <summary>
    /// Owns one story skirmish: a runtime <see cref="RpgStoryBattleBridge"/>
    /// built from the scene bridge's saved ORK assets, the
    /// <see cref="RpgSkirmishOrkDirector"/> that applies the rules inside
    /// that ORK battle, retries from the opening state, and the hand-back of
    /// ORK's player group. The skirmish grants no experience: the party
    /// that ORK saves is restored as it was before the fight.
    /// </summary>
    public sealed class RpgSkirmishRunner : MonoBehaviour
    {
        private static readonly Vector3 Origin = new Vector3(-20480f, -20480f, 0f);

        private RpgSkirmishRules rules;
        private RpgSkirmishOrkDirector director;
        private RpgStoryBattleBridge bridge;
        private Group previousGroup;
        private int previousActiveGroupId = -1;
        private bool previousGroupCaptured;
        private GameObject previousControlledPlayer;
        private readonly List<Combatant> previousUnspawned = new List<Combatant>();
        private bool attached;
        private int signature;
        private bool stopped;
        private int updates;
        private Action restoreDeathRule;
        private float loadingSince = -1f;
        private const float LoadingTimeout = 40f;

        public RpgSkirmishPhase Phase { get; private set; } = RpgSkirmishPhase.Loading;
        public RpgSkirmishRules Rules => rules;
        public RpgSkirmishOrkDirector Director => director;
        public OrkPartyBridge Bridge => bridge;
        public string Error { get; private set; }
        public int Attempts { get; private set; }

        /// <summary>Raised whenever what a view shows may have changed.</summary>
        public event Action Changed;

        /// <summary>
        /// Starts a skirmish beside the scene's own ORK party bridge. Returns
        /// a runner in <see cref="RpgSkirmishPhase.Unavailable"/> when the
        /// scene has no bridge to borrow ORK assets from.
        /// </summary>
        public static RpgSkirmishRunner Begin(RpgSkirmishRules rules,
            Func<int, string> allyActionName = null,
            Func<int, RpgSkirmishBeat, string> enemyActionName = null)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            var root = new GameObject("Story skirmish");
            root.SetActive(false);
            root.transform.position = Origin;
            var runner = root.AddComponent<RpgSkirmishRunner>();
            runner.rules = rules;
            runner.director = new RpgSkirmishOrkDirector(rules, allyActionName, enemyActionName);
            runner.director.RoundResolved += runner.RaiseChanged;

            OrkPartyBridge template = FindSceneBridge();
            var leader = new GameObject("Skirmish lead").transform;
            leader.SetParent(root.transform, false);
            var opponent = new GameObject("Skirmish opponent").transform;
            opponent.SetParent(root.transform, false);
            opponent.localPosition = new Vector3(3f, 0f, 0f);
            if (template == null)
            {
                runner.MarkUnavailable("No scene ORK party bridge to borrow assets from.");
                root.SetActive(true);
                return runner;
            }
            root.AddComponent<PartyMovement2D>();
            var storyBridge = root.AddComponent<RpgStoryBattleBridge>();
            if (!storyBridge.TryAdoptSceneAssets(template, leader, opponent) ||
                !storyBridge.TryConfigure(CreateRoster(rules)))
            {
                DestroyImmediate(storyBridge);
                runner.MarkUnavailable("The scene ORK party bridge has no saved assets to share.");
                root.SetActive(true);
                return runner;
            }
            runner.bridge = storyBridge;
            root.SetActive(true);
            return runner;
        }

        private static OrkPartyBridge FindSceneBridge()
        {
            foreach (OrkPartyBridge candidate in FindObjectsByType<OrkPartyBridge>(FindObjectsInactive.Include))
                if (candidate != null && !(candidate is RpgStoryBattleBridge))
                    return candidate;
            return null;
        }

        private static OrkPartyRoster CreateRoster(RpgSkirmishRules rules)
        {
            var allies = new OrkBattleSeat[rules.Allies.Count];
            for (int i = 0; i < allies.Length; i++)
                allies[i] = new OrkBattleSeat("Skirmish ally " + i, new Vector2(-0.9f * i, 0f));
            var enemies = new OrkBattleSeat[rules.Enemies.Count];
            for (int i = 0; i < enemies.Length; i++)
                enemies[i] = new OrkBattleSeat("Skirmish opponent " + i, new Vector2(0.9f * i, 0f));
            return new OrkPartyRoster(allies, enemies);
        }

        private void MarkUnavailable(string reason)
        {
            Error = reason;
            Phase = RpgSkirmishPhase.Unavailable;
            Debug.LogWarning("Story skirmish unavailable: " + reason);
            RaiseChanged();
        }

        /// <summary>One line on where the skirmish stands, for logs and failed tests.</summary>
        public string Describe()
        {
            string bridgeState = bridge == null ? "none" :
                $"enabled={bridge.enabled} active={bridge.isActiveAndEnabled} started={bridge.RegistrationStarted} " +
                $"ready={bridge.IsReady} members={bridge.Members.Count} enemies={bridge.Enemies.Count} " +
                $"error={bridge.InitializationError ?? "-"}";
            return $"phase={Phase} stopped={stopped} updates={updates} rootActive={(this != null && gameObject.activeInHierarchy)} " +
                $"ork={ORK.Initialized} bridge[{bridgeState}]";
        }

        private void Update()
        {
            if (stopped) return;
            updates++;
            switch (Phase)
            {
                case RpgSkirmishPhase.Loading:
                    if (bridge == null) break;
                    if (loadingSince < 0f) loadingSince = Time.realtimeSinceStartup;
                    if (bridge.InitializationError == null && !bridge.IsReady &&
                        Time.realtimeSinceStartup - loadingSince > LoadingTimeout)
                        MarkUnavailable("The ORK party never became ready: " + Describe());
                    else if (bridge.InitializationError != null)
                        MarkUnavailable(bridge.InitializationError);
                    else if (bridge.IsReady)
                        StartAttempt();
                    break;
                case RpgSkirmishPhase.Restarting:
                    if (!ORK.Control.InBattle && ORK.Game.Combatants.GetInBattle().Count == 0)
                        StartAttempt();
                    break;
                case RpgSkirmishPhase.Fighting:
                    if (bridge.EncounterWon)
                        Finish(RpgSkirmishPhase.Won);
                    else if (bridge.EncounterFailed)
                        Finish(RpgSkirmishPhase.Lost);
                    else if (bridge.EncounterStartFailed)
                    {
                        RestorePlayerGroup();
                        MarkUnavailable("ORK did not start the skirmish.");
                    }
                    break;
            }
            int now = Signature();
            if (now != signature)
            {
                signature = now;
                RaiseChanged();
            }
        }

        private int Signature()
        {
            if (director == null) return (int)Phase;
            int committed = 0;
            for (int i = 0; i < rules.Allies.Count; i++)
                if (director.CommittedCommand(i).HasValue) committed |= 1 << i;
            return (int)Phase * 1000003 + director.RoundSerial * 1009 + (director.ChoosingAlly + 1) * 17 + committed;
        }

        private void StartAttempt()
        {
            if (!previousGroupCaptured)
            {
                previousGroup = ORK.Game.PlayerHandler.GetGroup(0);
                // The bridge puts its fighters in slot 0 and makes slot 0
                // active; the story's party may have been active elsewhere.
                Group active = ORK.Game.PlayerHandler.ActiveGroup;
                previousActiveGroupId = ORK.Game.PlayerHandler.GetGroupID(active);
                previousControlledPlayer = ORK.Control.ControlledPlayer;
                previousUnspawned.Clear();
                CollectUnspawned(previousGroup);
                if (active != previousGroup)
                    CollectUnspawned(active);
                previousGroupCaptured = true;
            }
            KeepDefeatedOpponentsInScene();
            if (!attached)
            {
                director.Attach(bridge.Members, bridge.Enemies);
                attached = true;
            }
            director.Prepare(rules.Initial());
            Attempts++;
            if (!bridge.TryStartDirectEncounter())
            {
                MarkUnavailable("ORK refused to start the skirmish.");
                return;
            }
            Phase = RpgSkirmishPhase.Fighting;
            RaiseChanged();
        }

        private void CollectUnspawned(Group group)
        {
            if (group == null) return;
            foreach (Combatant member in group.GetGroup())
                if (member != null && member.GameObject == null && !previousUnspawned.Contains(member))
                    previousUnspawned.Add(member);
        }

        // ORK may destroy a defeated combatant's prefab root, which here is
        // the skirmish root (runner, bridge and every fighter). Keep the
        // objects, not the fighters: HP, defeat and victory remain ORK's.
        // The death settings are shared, so restore them when the fight ends.
        private void KeepDefeatedOpponentsInScene()
        {
            if (restoreDeathRule != null) return;
            var settings = new List<CombatantDeathSettings>();
            foreach (Combatant unit in bridge.Members)
                if (unit?.Setting?.Death != null && !settings.Contains(unit.Setting.Death)) settings.Add(unit.Setting.Death);
            foreach (Combatant unit in bridge.Enemies)
                if (unit?.Setting?.Death != null && !settings.Contains(unit.Setting.Death)) settings.Add(unit.Setting.Death);
            var changed = new List<CombatantDeathSettings>();
            foreach (CombatantDeathSettings death in settings)
                if (!death.deathKeepPrefab)
                {
                    death.deathKeepPrefab = true;
                    changed.Add(death);
                }
            restoreDeathRule = () =>
            {
                foreach (CombatantDeathSettings death in changed)
                    death.deathKeepPrefab = false;
            };
        }

        private void RestoreDeathRule()
        {
            Action restore = restoreDeathRule;
            restoreDeathRule = null;
            restore?.Invoke();
        }

        private void Finish(RpgSkirmishPhase result)
        {
            Phase = result;
            RestorePlayerGroup();
            RaiseChanged();
        }

        /// <summary>After a loss: the same fight again, from its opening state.</summary>
        public bool TryRetry()
        {
            if (stopped || Phase != RpgSkirmishPhase.Lost || bridge == null)
                return false;
            bridge.ResetEncounter();
            Phase = RpgSkirmishPhase.Restarting;
            RaiseChanged();
            return true;
        }

        // The party ORK saves is the one the story had before the fight.
        private void RestorePlayerGroup()
        {
            if (!previousGroupCaptured || previousGroup == null || !ORK.Initialized)
                return;
            if (ORK.Game.PlayerHandler.GetGroup(0) != previousGroup)
                ORK.Game.PlayerHandler.SetGroup(0, previousGroup, false);
            if (previousActiveGroupId >= 0 && !ORK.Game.PlayerHandler.IsActiveGroup(previousActiveGroupId))
                ORK.Game.PlayerHandler.SetActiveGroup(previousActiveGroupId, false, false);
            // ORK spawns an unspawned leader where the skirmish lead stands
            // (off screen). The story party was not on the map before; keep it so.
            foreach (Combatant member in previousUnspawned)
                if (member.GameObject != null)
                    member.Object.DestroyPrefabAccess();
            GameObject controlled = previousControlledPlayer != null ? previousControlledPlayer : null;
            if (ORK.Control.ControlledPlayer != controlled)
                ORK.Control.ControlledPlayer = controlled;
        }

        private void RaiseChanged() => Changed?.Invoke();

        /// <summary>Ends the skirmish, releases its ORK combatants and restores the party.</summary>
        public void Stop()
        {
            if (stopped) return;
            stopped = true;
            if (bridge != null && ORK.Initialized)
            {
                if (bridge.BattleStarted)
                    bridge.ResetEncounter();
                RestorePlayerGroup();
                bridge.ReleaseExtraEnemies();
                var units = new List<Combatant>(bridge.Members);
                if (bridge.PrimaryEnemy != null) units.Add(bridge.PrimaryEnemy);
                gameObject.SetActive(false);
                foreach (Combatant unit in units)
                    if (unit != null)
                        ORK.Game.Combatants.Remove(unit);
            }
            director?.Detach();
            RestoreDeathRule();
            Changed = null;
            if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }

        private void OnDestroy()
        {
            if (!stopped)
            {
                stopped = true;
                if (bridge != null && ORK.Initialized && bridge.BattleStarted)
                    bridge.ResetEncounter();
                RestorePlayerGroup();
                director?.Detach();
                RestoreDeathRule();
            }
        }
    }
}
