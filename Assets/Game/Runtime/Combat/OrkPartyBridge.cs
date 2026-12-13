using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using GamingIsLove.ORKFramework.Components;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Registers scene actors and a declared formation with ORK. Only ORK
    /// determines who can act, takes damage or leaves the battle.
    /// </summary>
    // Explicit ORK readiness drives movement and formation; no update-order hack.
    public class OrkPartyBridge : MonoBehaviour
    {
        public const string PrototypeCombatantGuid = "5ea2d095-4060-41e4-861d-2b01fc75e933";
        public const int HealthStatusIndex = 1;
        // Generic ORK EXP asset index, independent of instance-specific quest rewards.
        public const int ExperienceStatus = 4;

        // Player-selected comparison rules only; ORK still owns every actor,
        // primary action, HP, turn and victory. Read once when battle starts.
        public const string FixedFormationPreferenceKey = "rpg.settings.fixed-formation.v1";
        public static bool PreferredFixedFormation =>
            PlayerPrefs.GetInt(FixedFormationPreferenceKey, 0) != 0;
        public static void SetPreferredFixedFormation(bool fixedMode)
        {
            PlayerPrefs.SetInt(FixedFormationPreferenceKey, fixedMode ? 1 : 0);
            PlayerPrefs.Save();
        }

        // Lets a subclass carry banked experience from saves that still used
        // ORK combatant 0 for the prototype party. The mainline never does.
        protected virtual bool TransferLegacyPrototypeExperience => false;

        private List<BaseAction> gateActions = new List<BaseAction>(1);
        private static readonly CheckAction IsGateAction = action => action is OpenGateAction;

        private sealed class OpenGateAction : NoneAction
        {
            private readonly Func<Combatant, bool> canReach;
            private readonly Action openGate;

            public OpenGateAction(Combatant user, Func<Combatant, bool> canReach, Action openGate)
                : base(user, false)
            {
                this.canReach = canReach;
                this.openGate = openGate;
            }

            public override string GetName() => RpgUiLocalization.Get("battle.open_gate");

            // Use ORK's ordinary no-target action resolution and turn cost.
            // The starter animation is optional and cannot own the scene latch.
            protected override void ActionStartSetup() { }

            public override bool CanUse() => base.CanUse() && canReach(User);

            public override void Calculate(List<Combatant> targets, float damageFactor,
                ActionCalculationOptions options, GameObject flyingTextTarget, ActionCalculationFinished notify)
            {
                if (CanUse())
                    openGate();
                base.Calculate(targets, damageFactor, options, flyingTextTarget, notify);
            }
        }

        public static float BattleStepDistance => RpgPartyMovementConfig.Load().BattleStepDistance;
        private int?[] lastStepTurn = Array.Empty<int?>();
        private Notify[] guardEventHandlers = Array.Empty<Notify>();
        private const float FrameworkTimeout = 30f;
        private const float RegistrationTimeout = 8f;
        // A story encounter may borrow a few extra real ORK enemies. Keep
        // the roster small and spaced beside the saved enemy actor.
        public const int MaxEnemyRoster = OrkPartyRoster.MaxEnemySize;
        private OrkPartyRoster roster;
        private bool registrationStarted;
        internal event Action<OrkPartyBridge> EncounterReleasing;

        // Explicit chapter configuration takes precedence over scene defaults.
        public bool TryConfigure(OrkPartyRoster lineup)
        {
            if (lineup == null || registrationStarted || roster != null) return false;
            roster = lineup;
            return true;
        }

        /// <summary>
        /// A runtime bridge (a story skirmish) borrows the saved ORK assets of
        /// a scene bridge and stands on its own anchors. Only before Start.
        /// </summary>
        internal bool TryAdoptSceneAssets(OrkPartyBridge template, Transform leaderActor, Transform enemyActor)
        {
            if (template == null || template == this || leaderActor == null || enemyActor == null ||
                registrationStarted || template.playerFaction == null || template.enemyFaction == null ||
                template.defaultCombatant == null || template.turnBasedBattleSystem == null)
                return false;
            leader = leaderActor;
            primaryEnemyActor = enemyActor;
            playerFaction = template.playerFaction;
            enemyFaction = template.enemyFaction;
            defaultCombatant = template.defaultCombatant;
            turnBasedBattleSystem = template.turnBasedBattleSystem;
            return true;
        }

        protected virtual bool CustomFormationActive => false;
        protected virtual string DefaultAllyLabel => null;
        protected virtual string DefaultEnemyLabel => null;

        [SerializeField] private Transform leader;
        [UnityEngine.Serialization.FormerlySerializedAs("beast")]
        [SerializeField] private Transform primaryEnemyActor;
        [SerializeField] private FactionAsset playerFaction;
        [SerializeField] private FactionAsset enemyFaction;
        [SerializeField] private CombatantAsset defaultCombatant;
        [SerializeField] private BattleSystemAsset turnBasedBattleSystem;

        protected readonly List<GameObject> actors = new List<GameObject>(OrkPartyRoster.MaxPartySize);
        protected readonly List<Combatant> members = new List<Combatant>(OrkPartyRoster.MaxPartySize);
        // Index 0 is always the saved scene enemy (PrimaryEnemy). Extra entries are
        // runtime ORK combatants owned by this bridge until released.
        private readonly List<Combatant> enemies = new List<Combatant>(MaxEnemyRoster);
        private readonly List<GameObject> extraEnemyActors = new List<GameObject>(MaxEnemyRoster - 1);
        // The group ORK's Add Combatant created for each extra enemy. It is
        // restored before release so ORK's registry drops that group again.
        private readonly Dictionary<Combatant, Group> extraEnemySpawnGroups =
            new Dictionary<Combatant, Group>(MaxEnemyRoster - 1);
        private readonly List<bool> enemyDeadScratch = new List<bool>(MaxEnemyRoster);
        private bool rosterChanging;
        // A retry can restart the battle with only the enemies that were
        // still standing; the full enemy battle group returns on reset.
        private bool enemyBattleGroupNarrowed;
        // A coroutine stopped mid-spawn never runs its finally block, so the
        // guard is a lease that expires after the longest possible spawn.
        private float rosterLeaseUntil;
        protected bool battleStarted;
        private PartyFormationFollower formation;
        // Persist checkpoint relocation until the next exploration render.
        // ORK scene actors can update after an enemy contact.
        private bool checkpointRegroupQueued;
        private Vector2 checkpointRegroupPosition;
        private PartyMovement2D movementController;
        private RpgPartyMovementConfig config;
        // The party remains ORK-owned for battles, but its exploration input is
        // exclusively handled by the saved 2D Input System adapter.
        private bool playerAssignedToOrk;
        // ORK can spawn or re-enable its 3D controller long after SetPlayer,
        // including during turn changes. Keep suppressing only that movement
        // component for the lifetime of the active 2D player.
        private bool battleObservedActive;
        private bool fixedFormationForEncounter;
        private bool battleEndRequested;
        private float battleStartedAt;
        private BattleComponent activeBattle;
        private const float BattleStartTimeout = 8f;

        public bool IsReady { get; private set; }
        public string InitializationError { get; private set; }
        public Group PlayerGroup { get; private set; }
        public Group EnemyGroup { get; private set; }
        public Combatant PrimaryEnemy { get; private set; }
        public Combatant Beast => PrimaryEnemy; // existing scene and test API
        public Transform Leader => leader;
        public IReadOnlyList<GameObject> Actors => actors;
        public IReadOnlyList<Combatant> Members => members;
        public IReadOnlyList<Combatant> Enemies => enemies;
        public bool AllEnemiesDefeated => AreAllBattleEnemiesDefeated();
        // Result of the last finished EnsureEnemyRoster call.
        public bool LastRosterSucceeded { get; private set; }
        public bool RosterChanging =>
            rosterChanging && Time.realtimeSinceStartup < rosterLeaseUntil;
        public BattleSystemAsset TurnBasedAsset => turnBasedBattleSystem;
        public bool BattleStarted => battleStarted;
        internal bool RegistrationStarted => registrationStarted;
        public bool FixedFormationInBattle => battleStarted && fixedFormationForEncounter;
        public bool BattleInProgress => battleStarted && IsBattleRunning();
        public bool EncounterStartFailed => battleStarted && !battleObservedActive &&
            Time.realtimeSinceStartup - battleStartedAt >= BattleStartTimeout;
        public bool EncounterWon => battleStarted && battleObservedActive && !IsBattleRunning() &&
            enemies.Count > 0 && AreAllRosterEnemiesDead();
        public bool EncounterFailed => battleStarted && battleObservedActive && !IsBattleRunning() &&
            enemies.Count > 0 && !AreAllRosterEnemiesDead();

        private void Start()
        {
            registrationStarted = true;
            StartCoroutine(Initialize());
        }

        private IEnumerator Initialize()
        {
            if (leader == null || primaryEnemyActor == null || playerFaction == null ||
                enemyFaction == null || defaultCombatant == null || turnBasedBattleSystem == null)
            {
                Fail("The battle scene is missing a serialized ORK party asset or actor reference.");
                yield break;
            }

            config = Resources.Load<RpgPartyMovementConfig>(RpgPartyMovementConfig.ResourcePath);
            if (config == null)
            {
                Fail("Missing saved RpgPartyMovementConfig ScriptableObject.");
                yield break;
            }
            if (roster == null)
                roster = GetComponent<IOrkPartyRosterProvider>()?.CreateRoster(config);
            if (roster == null)
            {
                Fail("Supply an ORK roster before enabling the party bridge.");
                yield break;
            }
            lastStepTurn = new int?[roster.Allies.Count];
            guardEventHandlers = new Notify[roster.Allies.Count];
            float frameworkDeadline = Time.realtimeSinceStartup + FrameworkTimeout;
            while (!ORK.Initialized && Time.realtimeSinceStartup < frameworkDeadline)
                yield return null;

            if (!ORK.Initialized)
            {
                Fail("ORK did not initialize before the party timeout.");
                yield break;
            }

            if (ORK.Factions.Get(0) == null || ORK.Factions.Get(1) == null ||
                turnBasedBattleSystem.Settings == null)
            {
                Fail("The saved player/enemy factions or Turn Based settings are unavailable.");
                yield break;
            }

            movementController = GetComponent<PartyMovement2D>();
            if (movementController == null)
            {
                Fail("PartyMovement2D must be configured before ORK registration.");
                yield break;
            }
            formation = GetComponent<PartyFormationFollower>();
            if (formation == null)
                formation = gameObject.AddComponent<PartyFormationFollower>();
            formation.Configure(leader, transform, config);

            EnsureInvisibleActorRenderer(leader.gameObject);
            EnsureInvisibleActorRenderer(primaryEnemyActor.gameObject);
            ConfigureCombatant(leader.gameObject, playerFaction, roster.Allies[0]);
            actors.Add(leader.gameObject);
            for (int index = 1; index < roster.Allies.Count; index++)
            {
                OrkBattleSeat seat = roster.Allies[index];
                GameObject actor = formation.CreateFollower(index, seat.Name, seat.Offset, Color.white);
                AddCombatant follower = actor.AddComponent<AddCombatant>();
                actor.SetActive(true);
                ConfigureCombatant(follower, playerFaction, seat);
                actors.Add(actor);
            }
            ConfigureCombatant(primaryEnemyActor.gameObject, enemyFaction, roster.Enemies[0]);

            float registrationDeadline = Time.realtimeSinceStartup + RegistrationTimeout;
            while (Time.realtimeSinceStartup < registrationDeadline)
            {
                members.Clear();
                foreach (GameObject actor in actors)
                {
                    Combatant member = ORKComponentHelper.GetCombatant(actor);
                    if (member != null)
                        members.Add(member);
                }
                PrimaryEnemy = ORKComponentHelper.GetCombatant(primaryEnemyActor.gameObject);
                if (members.Count == roster.Allies.Count && PrimaryEnemy != null)
                    break;
                yield return null;
            }

            if (members.Count != roster.Allies.Count || PrimaryEnemy == null)
            {
                Fail("ORK Add Combatant did not register the configured party and primary enemy.");
                yield break;
            }

            // ORK may clear Defending as soon as the next member's turn
            // begins. Listen to its *resolved* state transition so the
            // graphical shield remains visible for at least one frame.
            for (int i = 1; i < members.Count; i++)
            {
                int index = i;
                guardEventHandlers[i] = () => OnOrkDefendingStateChanged(index);
                members[i].Events.DefendingStateChangedSimple += guardEventHandlers[i];
            }

            PlayerGroup = new Group(ORK.Factions.Get(0));
            EnemyGroup = new Group(ORK.Factions.Get(1));
            PlayerGroup.BattleSystem = turnBasedBattleSystem.Settings;
            EnemyGroup.BattleSystem = turnBasedBattleSystem.Settings;

            foreach (Combatant member in members)
            {
                if (!PlayerGroup.IsMember(member))
                    PlayerGroup.Join(member, false, false);
            }
            if (!EnemyGroup.IsMember(PrimaryEnemy))
                EnemyGroup.Join(PrimaryEnemy, false, false);
            PlayerGroup.SetLeader(members[0], false);

            if (PlayerGroup.GetGroup().Count != roster.Allies.Count || EnemyGroup.GetGroup().Count != 1)
            {
                Fail("ORK did not retain the configured player group and primary enemy.");
                yield break;
            }

            // Add Combatant assigns the asset's name during registration.
            // Keep scene anchors intact and restore the authored names only
            // on actors spawned by this bridge, after ORK has adopted them.
            for (int i = 1; i < actors.Count; i++)
                actors[i].name = roster.Allies[i].Name;

            var previousGroup = ORK.Game.PlayerHandler.GetGroup(0);
            var previousMembers = previousGroup?.GetGroup();
            if (previousMembers != null && previousMembers.Count == members.Count)
            {
                // A loaded ORK group can reconstruct its BattleSystem wrapper
                // independently of this scene's new Group. Match real actor
                // settings and party size instead of requiring those transient
                // runtime BattleSystem objects to be reference-equal.
                // Transfer only ORK-owned banked experience, never HP.
                var legacySetting = defaultCombatant.Settings.GUID == PrototypeCombatantGuid &&
                    TransferLegacyPrototypeExperience ? ORK.Combatants.Get(0) : null;
                for (int i = 0; i < members.Count; i++)
                    if (previousMembers[i] != null &&
                        (previousMembers[i].Setting == members[i].Setting ||
                        (legacySetting != null && previousMembers[i].Setting == legacySetting)))
                        members[i].Status[ExperienceStatus].LoadGame(
                            previousMembers[i].Status[ExperienceStatus].SaveGame());
            }

            enemies.Clear();
            enemies.Add(PrimaryEnemy);
            if (!roster.DeferExtraEnemies && roster.Enemies.Count > 1)
            {
                yield return GrowEnemyRoster(roster.Enemies.Count);
                if (!LastRosterSucceeded || enemies.Count != roster.Enemies.Count)
                {
                    ReleaseExtraEnemies();
                    Fail("ORK could not register the configured enemy group.");
                    yield break;
                }
            }
            IsReady = true;
            movementController.SetFrameworkReady();
            formation.SetFrameworkReady();
        }

        // The vendor may create its controller several frames AFTER group
        // assignment. Watch only this registration window rather than scan
        // the full scene perpetually inside Update.
        private const float ControllerRegistrationPollSeconds = 0.15f;
        private const int ControllerRegistrationChecks = 12;
        private readonly List<ButtonPlayerController> known3DControllers =
            new List<ButtonPlayerController>(2);
        private Coroutine registrationWatch;

        private void WatchOrkControllerRegistration()
        {
            DisableConflicting3DPlayerControllers();
            if (registrationWatch != null)
                StopCoroutine(registrationWatch);
            registrationWatch = StartCoroutine(WatchLateControllerRegistrations());
        }

        private IEnumerator WatchLateControllerRegistrations()
        {
            for (int check = 0; check < ControllerRegistrationChecks; check++)
            {
                yield return new WaitForSecondsRealtime(ControllerRegistrationPollSeconds);
                if (!playerAssignedToOrk || !ORK.Initialized || !isActiveAndEnabled)
                    break;
                DisableConflicting3DPlayerControllers();
            }
            registrationWatch = null;
        }

        private void Update()
        {
            if (!playerAssignedToOrk || !IsReady || !ORK.Initialized)
                return;
            // Re-disable already discovered motors cheaply, without a scene
            // traversal every frame or any ORK battle/state side effects.
            foreach (ButtonPlayerController controller in known3DControllers)
                if (controller != null && controller.enabled)
                    controller.enabled = false;
        }

        private void DisableConflicting3DPlayerControllers()
        {
            // Preserve ORK's battle, status and action ownership. Disable
            // only vendor 3D movement that conflicts with our Rigidbody2D.
            known3DControllers.RemoveAll(controller => controller == null);
            foreach (ButtonPlayerController controller in
                UnityEngine.Object.FindObjectsByType<ButtonPlayerController>())
            {
                if (controller == null) continue;
                if (!known3DControllers.Contains(controller))
                    known3DControllers.Add(controller);
                if (controller.enabled)
                    controller.enabled = false;
            }
        }

        // Attack availability is not the same as whether ORK currently has
        // an actionable member: Guard, Gate or a movement allowance can
        // remain available even when a base attack cannot target the enemy.
        // Only report the chooser as pending when ORK has no live turn.
        // ORK can keep a combatant reference briefly after its world actor
        // has been deactivated by scene retreat/retry. Unity-null is not
        // enough: inactive objects cannot receive a valid player action.
        public static bool IsActiveBattleSceneActor(GameObject actor) =>
            actor != null && actor.activeInHierarchy;

        // A live ORK status is not enough to enter a playable encounter:
        // retreat/teardown can deactivate the actual world enemy or party
        // actor before ORK's managed references are retired. Refuse a battle
        // that could not display all of its actors.
        public static bool HasLiveEncounterActors(
            IReadOnlyList<GameObject> partyActors, GameObject enemyActor)
        {
            if (partyActors == null || partyActors.Count < 1 || partyActors.Count > OrkPartyRoster.MaxPartySize ||
                !IsActiveBattleSceneActor(enemyActor))
                return false;
            for (int i = 0; i < partyActors.Count; i++)
                if (!IsActiveBattleSceneActor(partyActors[i]))
                    return false;
            return true;
        }

        // Same rule for a roster of real ORK enemies: every enemy actor must
        // still be an active scene object before a battle owner is created.
        public static bool HasLiveEncounterRoster(
            IReadOnlyList<GameObject> partyActors, IReadOnlyList<GameObject> enemyActors)
        {
            if (enemyActors == null || enemyActors.Count == 0 ||
                !HasLiveEncounterActors(partyActors, enemyActors[0]))
                return false;
            for (int i = 1; i < enemyActors.Count; i++)
                if (!IsActiveBattleSceneActor(enemyActors[i]))
                    return false;
            return true;
        }

        // The battle stays unresolved while any enemy still stands, even if
        // the first (saved) enemy has already fallen.
        public static bool IsBattleChooserPending(int chooserIndex, bool allEnemiesDefeated,
            float remainingEnemyHp) =>
            chooserIndex < 0 && !allEnemiesDefeated && remainingEnemyHp > 0f;

        // Pure roster rule shared by the live chooser and its EditMode tests:
        // true while at least one listed enemy is not dead.
        public static bool AnyEnemyStanding(IReadOnlyList<bool> enemyDead)
        {
            if (enemyDead == null)
                return false;
            for (int i = 0; i < enemyDead.Count; i++)
                if (!enemyDead[i])
                    return true;
            return false;
        }

        /// <summary>
        /// Read-only snapshot for the provisional battle HUD. ORK remains the
        /// authority for HP, turn choice, battle outcomes and available actions.
        /// </summary>
        public static bool HasReadoutRoster(int memberCount) => memberCount > 0;

        private string AllyName(string label, int index)
        {
            label ??= DefaultAllyLabel;
            return label == null ? roster.Allies[index].Name : label + " " + (index + 1);
        }

        private string EnemyName(string label, int index) =>
            label == null ? roster.Enemies[index].Name :
                enemies.Count > 1 ? label + " " + (index + 1) : label;

        public string BuildBattleReadout(string heading = null, string allyLabel = null,
            string opponentLabel = null, bool includeMoveBudget = true)
        {
            // Combatant retirement may shrink the ORK roster during a battle.
            // Remaining active members should keep their live HP/action HUD.
            if (!BattleInProgress || !HasReadoutRoster(members.Count) || PrimaryEnemy == null)
                return string.Empty;

            var text = new StringBuilder(heading ?? RpgUiLocalization.Get("battle.heading"))
                .Append(" - ").Append(RpgUiLocalization.Get(
                    fixedFormationForEncounter ? "battle.formation_fixed" :
                    "battle.formation_mobile")).Append('\n');
            for (int i = 0; i < members.Count; i++)
            {
                Combatant member = members[i];
                // The ORK roster can retire a combatant a frame before the
                // world-owned visual disappears (or vice versa) on retreat.
                // Never dereference or advertise an orphan in the live HUD.
                if (member == null || !IsActiveBattleSceneActor(member.GameObject) ||
                    i >= actors.Count || !IsActiveBattleSceneActor(actors[i]))
                    continue;
                text.Append(AllyName(allyLabel, i))
                    .Append("  ").Append(RpgUiLocalization.Get("battle.hp")).Append(' ')
                    .Append(member.Status[HealthStatusIndex].GetValue());
                if (member.Battle.Defending)
                    text.Append("  ").Append(RpgUiLocalization.Get("battle.defending"));
                if (member.Actions.IsChoosing)
                {
                    text.Append("  ").Append(RpgUiLocalization.Get("battle.turn"));
                    // A small ORK-owned mobility allowance is separate from
                    // the primary action. Surface the *real* live-turn budget
                    // without duplicating an action counter in presentation.
                    // 1/1 means unspent, not a promise that every direction is free.
                    if (fixedFormationForEncounter)
                        text.Append("  ").Append(RpgUiLocalization.Get("battle.formation_fixed"));
                    else if (includeMoveBudget && i < lastStepTurn.Length)
                        text.Append("  ").Append(RpgUiLocalization.Get("battle.move"))
                            .Append(' ').Append(CanSpendStep(i) ? "1/1" : "0/1");
                }
                text.Append('\n');
            }
            // One line per roster enemy; a single enemy keeps its unnumbered label.
            string enemyLabel = opponentLabel ?? DefaultEnemyLabel;
            for (int i = 0; i < enemies.Count; i++)
            {
                Combatant enemy = enemies[i];
                if (enemy == null)
                    continue;
                if (i > 0)
                    text.Append('\n');
                text.Append(EnemyName(enemyLabel, i));
                text.Append("  ").Append(RpgUiLocalization.Get("battle.hp")).Append(' ')
                    .Append(enemy.Status[HealthStatusIndex].GetValue());
            }
            // A disabled Attack button is not a pending ORK menu if the
            // current chooser may still Guard, open the Gate or take a step.
            // Preserve the pending cue only while the next turn is unresolved.
            if (IsBattleChooserPending(ChoosingRescuerIndex, AreAllBattleEnemiesDefeated(),
                    RemainingEnemyHp()))
                text.Append('\n').Append(RpgUiLocalization.Get("battle.menu_pending"));
            return text.ToString();
        }

        public readonly struct BattleUnitSnapshot
        {
            public readonly string Name;
            public readonly int Hp;
            public readonly int MaxHp;
            public readonly bool Defending;
            public readonly bool IsChoosing;
            public readonly bool IsEnemy;

            public BattleUnitSnapshot(string name, int hp, int maxHp,
                bool defending, bool isChoosing, bool isEnemy)
            {
                Name = name;
                Hp = hp;
                MaxHp = maxHp;
                Defending = defending;
                IsChoosing = isChoosing;
                IsEnemy = isEnemy;
            }
        }

        public BattleUnitSnapshot[] CaptureBattleSnapshots(string allyLabel = null,
            string opponentLabel = null)
        {
            if (!BattleInProgress || !HasReadoutRoster(members.Count) || enemies.Count == 0)
                return Array.Empty<BattleUnitSnapshot>();

            var snapshots = new List<BattleUnitSnapshot>(members.Count + enemies.Count);
            for (int i = 0; i < members.Count; i++)
            {
                Combatant member = members[i];
                if (member == null || !IsActiveBattleSceneActor(member.GameObject) ||
                    i >= actors.Count || !IsActiveBattleSceneActor(actors[i]))
                    continue;
                int hp = Mathf.Max(0, Mathf.RoundToInt(member.Status[HealthStatusIndex].GetValue()));
                int maxHp = Mathf.Max(hp, Mathf.Max(1, Mathf.RoundToInt(member.Status[HealthStatusIndex].GetMaxValue())));
                string name = AllyName(allyLabel, i);
                snapshots.Add(new BattleUnitSnapshot(name, hp, maxHp,
                    member.Battle.Defending, member.Actions.IsChoosing, false));
            }

            string enemyLabel = opponentLabel ?? DefaultEnemyLabel;
            for (int i = 0; i < enemies.Count; i++)
            {
                Combatant enemy = enemies[i];
                if (enemy == null)
                    continue;
                int enemyHp = Mathf.Max(0, Mathf.RoundToInt(enemy.Status[HealthStatusIndex].GetValue()));
                int enemyMaxHp = Mathf.Max(enemyHp, Mathf.Max(1, Mathf.RoundToInt(enemy.Status[HealthStatusIndex].GetMaxValue())));
                // A single enemy keeps its historic unnumbered label.
                string enemyName = EnemyName(enemyLabel, i);
                snapshots.Add(new BattleUnitSnapshot(enemyName, enemyHp, enemyMaxHp,
                    enemy.Battle.Defending, false, true));
            }
            return snapshots.ToArray();
        }

        // The chooser remains available while ANY enemy stands. Gating on
        // the first enemy alone soft-locks a multi-enemy battle once it falls.
        public int ChoosingRescuerIndex => ChoosingMemberIndex;
        public int ChoosingMemberIndex
        {
            get
            {
                if (BattleInProgress && enemies.Count > 0 && !AreAllBattleEnemiesDefeated())
                    for (int i = 0; i < members.Count; i++)
                    {
                        // ORK's chooser can outlive a scene-owned actor during
                        // retreat/retry. Never return a vanished combatant as
                        // an actionable turn or dereference a retired roster slot.
                        Combatant member = members[i];
                        if (member != null && IsActiveBattleSceneActor(member.GameObject) &&
                            i < actors.Count && IsActiveBattleSceneActor(actors[i]) &&
                            !member.Status.IsDead && member.Actions.IsChoosing)
                            return i;
                    }
                return -1;
            }
        }

        public bool CanGuard(int index) => index >= 0 && index == ChoosingRescuerIndex &&
            index < members.Count &&
            members[index] != null &&
            IsActiveBattleSceneActor(members[index].GameObject) &&
            index < actors.Count && IsActiveBattleSceneActor(actors[index]) &&
            members[index].Shortcuts.DefendShortcut.CanUse(members[index], true, true);

        public bool TryGuard()
        {
            int index = ChoosingRescuerIndex;
            if (!CanGuard(index))
                return false;
            Combatant member = members[index];
            bool accepted = member.Shortcuts.DefendShortcut.Use(
                member, new List<Combatant> { member }, true);
            // This presentation follows a legitimately accepted ORK shortcut.
            // The pinned starter battle does not guarantee a Defending=true
            // notification even though the command spends the real turn.
            if (accepted)
                ShowGuardPose(index);
            return accepted;
        }

        private void OnOrkDefendingStateChanged(int index)
        {
            if (index > 0 && index < members.Count && members[index] != null &&
                members[index].Battle.Defending)
                ShowGuardPose(index);
        }

        private void ShowGuardPose(int index)
        {
            formation?.ShowGuardPose(index,
                PrimaryEnemy != null && PrimaryEnemy.GameObject != null ? PrimaryEnemy.GameObject.transform : null,
                battleStarted);
        }

        private bool TryStepDestination(Combatant member, Vector2 direction, out Vector2 destination)
        {
            destination = default;
            return movementController != null && member != null && member.GameObject != null &&
                movementController.TryStepDestination(member.GameObject, direction, actors,
                    PrimaryEnemy != null ? PrimaryEnemy.GameObject : null, BattleStepDistance, out destination);
        }

        public static bool FitsBattleStepInArena(Vector2 centre, float footprintRadius) =>
            PartyMovement2D.FitsBattleStepInArena(centre, footprintRadius);

        private bool CanSpendStep(int index)
        {
            if (fixedFormationForEncounter || index < 0 || index >= lastStepTurn.Length ||
                index >= members.Count || index != ChoosingRescuerIndex)
                return false;

            Combatant member = members[index];
            return member != null &&
                lastStepTurn[index] != member.Battle.Turn &&
                !member.Actions.BlockActionUse &&
                member.Actions.ActionState == CombatantActionState.Available &&
                !member.Status.Effects.BlockAllActions;
        }

        public bool CanStep(int index, Vector2 direction) =>
            CanSpendStep(index) && TryStepDestination(members[index], direction, out _);

        public bool TryStep(int index, Vector2 direction)
        {
            if (!CanSpendStep(index) || !TryStepDestination(members[index], direction, out Vector2 destination))
                return false;

            // The extra allowance belongs to ORK's current turn. Keep its
            // chooser open for the same single primary action as fixed formation.
            Combatant actor = members[index];
            lastStepTurn[index] = actor.Battle.Turn;
            movementController.MoveBattleActor(actor.GameObject, destination);
            if (index > 0)
                formation?.ShowStepPose(index, direction);
            return true;
        }

        public bool CanOperateGate(int index, Func<Combatant, bool> canReach)
        {
            // UI menus may outlive an ORK chooser for a frame. Reject stale
            // or missing actors and callbacks before dereferencing the group.
            if (index < 0 || index != ChoosingRescuerIndex || index >= members.Count ||
                members[index] == null || canReach == null)
                return false;
            Combatant member = members[index];
            if (!canReach(member) || member.Actions.BlockActionUse ||
                member.Actions.ActionState != CombatantActionState.Available ||
                member.Status.Effects.BlockAllActions ||
                !member.Battle.CanUse(ORK.Battle.GetNoneActionCost(member, false)))
                return false;

            // A queued interaction reserves the latch until ORK resolves or cancels it.
            gateActions.Clear();
            ORK.Battle.Actions.GetActions(ref gateActions, true, true, true, false, 1, IsGateAction, null);
            return gateActions.Count == 0;
        }

        public bool TryOperateGate(Func<Combatant, bool> canReach, Action openGate)
        {
            // A missing scene latch callback must never queue a no-op ORK
            // action that spends a real member turn without opening the gate.
            if (openGate == null)
                return false;
            int index = ChoosingRescuerIndex;
            if (!CanOperateGate(index, canReach))
                return false;
            Combatant member = members[index];
            member.Actions.AddAccess(new OpenGateAction(member, canReach, openGate), false);
            return true;
        }

        // The first enemy in roster order that ORK still reports alive. With
        // a single enemy this is the saved enemy while it stands.
        public Combatant FirstLiveEnemy
        {
            get
            {
                for (int i = 0; i < enemies.Count; i++)
                    if (enemies[i] != null && !enemies[i].Status.IsDead)
                        return enemies[i];
                return null;
            }
        }

        // Determine which ORK combatant has a legal base attack this turn
        // against the default (first live) enemy; never choose turns or
        // maintain a second battle-action queue in the scene.
        public int ReadyBaseAttackerIndex => GetReadyBaseAttackerIndex(FirstLiveEnemy);

        // Only a live enemy of this bridge's roster can be chosen; ORK still
        // decides whether its base attack can reach that target.
        public int GetReadyBaseAttackerIndex(Combatant target)
        {
            int index = ChoosingRescuerIndex;
            if (index < 0 || !IsLiveRosterEnemy(target))
                return -1;
            Combatant member = members[index];
            AbilityShortcut attack = member.Abilities.GetCurrentBaseAttack();
            return attack != null && attack.CanChoose(member, true, true) &&
                attack.CanTarget(member, target) ? index : -1;
        }

        private bool IsLiveRosterEnemy(Combatant target) =>
            target != null && enemies.Contains(target) && !target.Status.IsDead;

        // Historic entry point: attack the first live enemy.
        public bool TryAttackBeast() => TryAttackEnemy(FirstLiveEnemy);

        // Use the configured ORK base attack, its action costs and its turn
        // processing against one chosen real ORK enemy; no manual HP
        // subtraction or locally manufactured damage event.
        public bool TryAttackEnemy(Combatant target)
        {
            int index = GetReadyBaseAttackerIndex(target);
            if (index < 0)
                return false;
            Combatant attacker = members[index];
            AbilityShortcut attack = attacker.Abilities.GetCurrentBaseAttack();
            bool targetAllowed = attack != null && attack.CanTarget(attacker, target);
            bool accepted = targetAllowed &&
                attack.Use(attacker, new List<Combatant> { target }, true);
            if (accepted && index > 0)
                formation?.ShowAttackPose(index,
                    target.GameObject != null ? target.GameObject.transform : null);
            return accepted;
        }

        protected void AssignPlayerGroup()
        {
            if (ORK.Game.PlayerHandler.ActiveGroup == PlayerGroup)
            {
                playerAssignedToOrk = true;
                WatchOrkControllerRegistration();
                return;
            }

            ORK.Game.PlayerHandler.SetGroup(0, PlayerGroup, false);
            ORK.Game.PlayerHandler.SetActiveGroup(0, false, false);
            ORK.Game.PlayerHandler.SetPlayer(members[0], false);
            playerAssignedToOrk = true;
            WatchOrkControllerRegistration();
        }

        public bool TryStartDirectEncounter()
        {
            if (!IsReady || battleStarted || !AreAllRosterEnemiesAlive() ||
                !ORK.Initialized || ORK.Control.InBattle || IsBattleRunning() ||
                PlayerGroup == null || EnemyGroup == null ||
                actors.Count != members.Count || members.Count != roster.Allies.Count ||
                enemies.Count != roster.Enemies.Count ||
                !HasLiveEncounterRoster(actors, EnemyActors()))
                return false;

            return StartBattleWith(new List<Combatant>(enemies));
        }

        /// <summary>
        /// Starts the encounter with only <paramref name="liveEnemies"/>, a
        /// subset of the roster; every other roster enemy must already be
        /// dead in ORK (a retry from a turn where some enemies had fallen).
        /// The enemy battle group is narrowed to that subset until
        /// <see cref="ResetEncounter"/> restores it.
        /// </summary>
        public bool TryStartDirectEncounter(IReadOnlyList<Combatant> liveEnemies)
        {
            if (liveEnemies == null || liveEnemies.Count == 0)
                return false;
            var participants = new List<Combatant>(liveEnemies.Count);
            foreach (Combatant enemy in liveEnemies)
            {
                if (enemy == null || !enemies.Contains(enemy) || enemy.Status.IsDead ||
                    participants.Contains(enemy))
                    return false;
                participants.Add(enemy);
            }
            if (participants.Count == enemies.Count)
                return TryStartDirectEncounter();
            foreach (Combatant enemy in enemies)
                if (enemy != null && !participants.Contains(enemy) && !enemy.Status.IsDead)
                    return false;

            var participantActors = new List<GameObject>(participants.Count);
            foreach (Combatant enemy in participants)
                participantActors.Add(enemy.GameObject);
            if (!IsReady || battleStarted || !ORK.Initialized || ORK.Control.InBattle ||
                IsBattleRunning() || PlayerGroup == null || EnemyGroup == null ||
                actors.Count != members.Count || members.Count != roster.Allies.Count ||
                enemies.Count != roster.Enemies.Count ||
                !HasLiveEncounterRoster(actors, participantActors))
                return false;

            EnemyGroup.SetBattleGroup(participants, false);
            enemyBattleGroupNarrowed = true;
            if (StartBattleWith(participants))
                return true;
            RestoreEnemyBattleGroup();
            return false;
        }

        internal void ApplyBattleFormation()
        {
            var deployed = new List<Combatant>(members.Count);
            for (int i = 0; i < members.Count; i++)
                if (!roster.Allies[i].Reserve) deployed.Add(members[i]);
            var current = PlayerGroup.GetBattle();
            if (current.Count == deployed.Count && current.TrueForAll(deployed.Contains))
                return;
            PlayerGroup.SetBattleGroup(deployed, false);
        }

        private bool StartBattleWith(List<Combatant> participants)
        {
            ApplyBattleFormation();
            AssignPlayerGroup();

            BattleComponent battle = BattleComponent.CreateBattle(participants);
            if (battle == null)
                return false;
            activeBattle = battle;

            // A mode switch outside this encounter must not grant or revoke
            // movement mid-turn. No copied RPG stat or fabricated ORK action.
            fixedFormationForEncounter = PreferredFixedFormation;

            battleStarted = true;
            battleObservedActive = false;
            battleEndRequested = false;
            battleStartedAt = Time.realtimeSinceStartup;
            battle.StartGroup(EnemyGroup, null);
            WatchOrkControllerRegistration();
            return true;
        }

        public void ResetEncounter()
        {
            EncounterReleasing?.Invoke(this);
            if (ORK.Initialized && battleStarted)
            {
                // CombatantHandler.EndBattle() only detaches participants; ORK's
                // battle arena/control state can still block StartInteraction
                // on the next encounter. Clear the actual ORK battle owner only
                // once its participants have left, before reloading the scene.
                if (IsBattleRunning())
                    ORK.Game.Combatants.EndBattle();
                if (ORK.Game.Combatants.GetInBattle().Count == 0)
                    ORK.Battle.ClearBattle();
            }

            if (activeBattle != null)
            {
                if (Application.isPlaying)
                    Destroy(activeBattle);
                else
                    DestroyImmediate(activeBattle);
                activeBattle = null;
            }

            foreach (Combatant enemy in enemies)
            {
                if (enemy != null)
                    enemy.Status.Regenerate(true);
            }
            foreach (Combatant member in members)
            {
                if (member != null)
                    member.Status.Regenerate(true);
            }

            RestoreEnemyBattleGroup();

            battleStarted = false;
            fixedFormationForEncounter = false;
            battleObservedActive = false;
            battleEndRequested = false;
            battleStartedAt = 0f;
            Array.Clear(lastStepTurn, 0, lastStepTurn.Length);
            formation?.ResetPoses();
        }

        private void RestoreEnemyBattleGroup()
        {
            if (!enemyBattleGroupNarrowed)
                return;
            enemyBattleGroupNarrowed = false;
            if (!ORK.Initialized || EnemyGroup == null)
                return;
            var roster = new List<Combatant>(enemies.Count);
            foreach (Combatant enemy in enemies)
                if (enemy != null)
                    roster.Add(enemy);
            EnemyGroup.SetBattleGroup(roster, false);
        }

        public void ReleaseFailedEncounter()
        {
            ResetEncounter();
        }

        /// <summary>
        /// Grows the ORK enemy roster to <paramref name="count"/> real
        /// combatants. Extra enemies are spawned like the member followers
        /// (Add Combatant, enemy faction, invisible actor renderer) and join
        /// the enemy group only until <see cref="ReleaseExtraEnemies"/>.
        /// The roster cannot change while an encounter is running, and only
        /// one request runs at a time. Check <see cref="LastRosterSucceeded"/>
        /// afterwards.
        /// </summary>
        public IEnumerator EnsureEnemyRoster(int count)
        {
            if (RosterChanging)
            {
                Debug.LogError("The ORK enemy roster is already changing.", this);
                yield break;
            }
            LastRosterSucceeded = false;
            if (!IsReady || EnemyGroup == null || PrimaryEnemy == null || primaryEnemyActor == null)
            {
                Debug.LogError("The ORK enemy roster requires an initialized party.", this);
                yield break;
            }
            if (battleStarted)
            {
                Debug.LogError("The ORK enemy roster cannot change during an encounter.", this);
                yield break;
            }

            if (count < 1 || count > roster.Enemies.Count)
            {
                Debug.LogError("The requested enemy count is outside the configured roster.", this);
                yield break;
            }
            rosterChanging = true;
            rosterLeaseUntil = Time.realtimeSinceStartup +
                RegistrationTimeout * (MaxEnemyRoster + 1);
            try
            {
                yield return GrowEnemyRoster(count);
            }
            finally
            {
                rosterChanging = false;
            }
        }

        /// <summary>
        /// Ends the roster guard of an <see cref="EnsureEnemyRoster"/> call
        /// whose iterator its owner stopped mid-spawn (a stopped coroutine
        /// never runs its finally block, so the guard would otherwise hold
        /// until the lease runs out). Only the owner that started that call
        /// may abandon it, and only after it stopped the iterator. A
        /// half-spawned actor stays in the extra actor list, so
        /// <see cref="ReleaseExtraEnemies"/> still destroys it.
        /// </summary>
        public void AbandonRosterChange()
        {
            rosterChanging = false;
            rosterLeaseUntil = 0f;
        }

        private IEnumerator GrowEnemyRoster(int count)
        {
            while (enemies.Count < count)
            {
                int index = enemies.Count;
                OrkBattleSeat seat = roster.Enemies[index];
                var actor = new GameObject(seat.Name);
                actor.SetActive(false);
                actor.transform.SetParent(primaryEnemyActor.parent, false);
                actor.transform.localPosition = primaryEnemyActor.localPosition + (Vector3)seat.Offset;
                EnsureInvisibleActorRenderer(actor);
                AddCombatant enemyOrk = actor.AddComponent<AddCombatant>();
                extraEnemyActors.Add(actor);
                actor.SetActive(true);
                ConfigureCombatant(enemyOrk, enemyFaction, seat);

                // Wait until ORK created the combatant for this actor, like the
                // saved actors. ORK adds it to ORK.Game.Combatants only while
                // Maki.Game.Running, so that registry is not a readiness signal.
                Combatant enemy = null;
                Combatant lastLookup = null;
                bool registered = false;
                float registrationDeadline = Time.realtimeSinceStartup + RegistrationTimeout;
                while (actor != null && !registered &&
                       Time.realtimeSinceStartup < registrationDeadline)
                {
                    yield return null;
                    enemy = actor != null ? ORKComponentHelper.GetCombatant(actor) : null;
                    lastLookup = enemy;
                    // The ORK lookup also searches parents; adopt only the
                    // combatant attached to this actor, never a known one.
                    if (enemy != null && (enemy.GameObject != actor ||
                            enemies.Contains(enemy) || members.Contains(enemy)))
                        enemy = null;
                    registered = enemy != null;
                }

                // A failed or interrupted spawn stays in extraEnemyActors so
                // ReleaseExtraEnemies can still destroy its actor.
                if (!registered)
                {
                    Debug.LogError("ORK Add Combatant did not register extra enemy " + index +
                        " (actor " + (actor == null ? "destroyed" : actor.activeInHierarchy ? "active" : "inactive") +
                        ", lookup " + (lastLookup == null ? "none" : lastLookup.GameObject == actor ? "own" : "foreign") +
                        ", Maki running " + Maki.Game.Running + ").", this);
                    yield break;
                }
                if (battleStarted || EnemyGroup == null)
                {
                    Debug.LogError("The ORK enemy roster changed state while spawning enemy " + index + ".", this);
                    yield break;
                }
                // ORK registered the enemy under its spawn group; remember it.
                Group spawnGroup = enemy.Group;
                if (!EnemyGroup.IsMember(enemy))
                    EnemyGroup.Join(enemy, false, false);
                if (!EnemyGroup.IsMember(enemy))
                {
                    Debug.LogError("ORK did not accept extra enemy " + index + " into the enemy group.", this);
                    yield break;
                }
                actor.name = seat.Name;
                extraEnemySpawnGroups[enemy] = spawnGroup;
                enemies.Add(enemy);
            }
            LastRosterSucceeded = true;
        }

        /// <summary>
        /// Removes every runtime extra enemy from the ORK enemy group and the
        /// ORK combatant registry, then destroys its actor. The saved enemy
        /// (index 0) stays. The owner must stop its encounter first; a
        /// running battle is never reset from here.
        /// </summary>
        public void ReleaseExtraEnemies()
        {
            if (battleStarted)
            {
                Debug.LogError("Stop the encounter before releasing ORK enemies.", this);
                return;
            }
            if (RosterChanging)
            {
                Debug.LogError("The ORK enemy roster is still changing.", this);
                return;
            }

            for (int i = enemies.Count - 1; i >= 1; i--)
            {
                Combatant enemy = enemies[i];
                enemies.RemoveAt(i);
                if (enemy == null)
                    continue;
                extraEnemySpawnGroups.TryGetValue(enemy, out Group spawnGroup);
                if (ORK.Initialized)
                {
                    // Leave the enemy group (setGroup false: ORK's registry
                    // dereferences combatant.Group), then hand the combatant
                    // back to its spawn group so the registry's removal below
                    // releases that group's bookkeeping too.
                    EnemyGroup?.Remove(enemy, false, false, false, false);
                    if (spawnGroup != null)
                        enemy.SetGroup(spawnGroup);
                }
                // Deactivating lets ORK's CombatantComponent unregister it.
                GameObject actor = enemy.GameObject;
                if (actor != null)
                    actor.SetActive(false);
                if (ORK.Initialized)
                    ORK.Game.Combatants.Remove(enemy);
            }
            extraEnemySpawnGroups.Clear();

            foreach (GameObject actor in extraEnemyActors)
            {
                if (actor == null)
                    continue;
                actor.SetActive(false);
                if (Application.isPlaying)
                    Destroy(actor);
                else
                    DestroyImmediate(actor);
            }
            extraEnemyActors.Clear();
        }

        private List<GameObject> EnemyActors()
        {
            var enemyActors = new List<GameObject>(enemies.Count);
            foreach (Combatant enemy in enemies)
                enemyActors.Add(enemy != null ? enemy.GameObject : null);
            return enemyActors;
        }

        private bool AreAllRosterEnemiesAlive()
        {
            if (enemies.Count == 0)
                return false;
            foreach (Combatant enemy in enemies)
                if (enemy == null || enemy.Status.IsDead)
                    return false;
            return true;
        }

        private bool AreAllRosterEnemiesDead()
        {
            if (enemies.Count == 0)
                return false;
            foreach (Combatant enemy in enemies)
                if (enemy != null && !enemy.Status.IsDead)
                    return false;
            return true;
        }

        private float RemainingEnemyHp()
        {
            float total = 0f;
            foreach (Combatant enemy in enemies)
                if (enemy != null && !enemy.Status.IsDead)
                    total += Mathf.Max(0f, enemy.Status[HealthStatusIndex].GetValue());
            return total;
        }

        private bool IsBattleRunning()
        {
            if (!ORK.Initialized)
                return false;

            List<Combatant> participants = ORK.Game.Combatants.GetInBattle();
            foreach (Combatant enemy in enemies)
            {
                if (enemy != null && participants.Contains(enemy))
                    return true;
            }
            foreach (Combatant member in members)
            {
                if (member != null && participants.Contains(member))
                    return true;
            }
            return false;
        }

        // Recover the retired victory candidate's valid battle-end logic,
        // using the real ORK 3.22 Status.IsDead API (Combatant.Dead does
        // not exist in this pinned framework).
        private bool AreAllBattleEnemiesDefeated()
        {
            if (EnemyGroup == null)
                return false;

            List<Combatant> battleEnemies = EnemyGroup.GetBattle();
            if (battleEnemies.Count == 0)
                return AreAllRosterEnemiesDead();

            // GetBattle() returns ORK's own list; copy only the dead flags
            // into a reused buffer and apply the shared, tested rule.
            enemyDeadScratch.Clear();
            for (int i = 0; i < battleEnemies.Count; i++)
                enemyDeadScratch.Add(battleEnemies[i] == null || battleEnemies[i].Status.IsDead);
            return !AnyEnemyStanding(enemyDeadScratch);
        }

        private void ConfigureCombatant(GameObject actor, FactionAsset faction, OrkBattleSeat seat)
        {
            AddCombatant addCombatant = actor.GetComponent<AddCombatant>();
            if (addCombatant == null)
                addCombatant = actor.AddComponent<AddCombatant>();
            ConfigureCombatant(addCombatant, faction, seat);
        }

        private void ConfigureCombatant(AddCombatant addCombatant, FactionAsset faction, OrkBattleSeat seat)
        {
            // Runtime AddComponent does not apply editor Reset defaults. Set
            // the saved asset selections after activation but before Start.
            addCombatant.settings.faction.SetAsset(faction);
            addCombatant.settings.combatantSetting.combatant.SetAsset(seat.Prototype != null ? seat.Prototype : defaultCombatant);
            addCombatant.conditionSetting.autoCheckType = ConditionAutoCheckType.Start;
        }

        private static void EnsureInvisibleActorRenderer(GameObject actor)
        {
            SpriteRenderer renderer = actor.GetComponent<SpriteRenderer>();
            if (renderer == null)
                renderer = actor.AddComponent<SpriteRenderer>();
            renderer.enabled = false;
        }

        // Keep the checkpoint handoff on the ORK party's actual actor owner.
        // Snap immediately and once more at LateUpdate after scene callbacks.
        public void RegroupAfterCheckpoint(Vector2 checkpoint)
        {
            checkpointRegroupPosition = checkpoint;
            checkpointRegroupQueued = true;
            formation?.RegroupAfterCheckpoint(checkpoint);
        }

        private void LateUpdate()
        {
            bool inBattle = IsBattleRunning();
            if (battleStarted && inBattle)
                battleObservedActive = true;

            // The ORK death check, not a test or a parallel combat UI,
            // authoritatively decides whether the whole enemy group fell.
            // End the encounter once, then let the existing gate readout
            // consume ORK's result. Never finish an unfinished battle.
            if (battleStarted && battleObservedActive && !battleEndRequested &&
                inBattle && AreAllBattleEnemiesDefeated())
            {
                battleEndRequested = true;
                ORK.Game.Combatants.EndBattle();
                inBattle = IsBattleRunning();
            }

            if (!IsReady || formation == null || CustomFormationActive)
                return;
            if (checkpointRegroupQueued && !inBattle)
            {
                formation.RegroupAfterCheckpoint(checkpointRegroupPosition);
                checkpointRegroupQueued = false;
            }
            bool secondDefending = members.Count > 1 && members[1] != null &&
                members[1].Battle.Defending;
            bool thirdDefending = members.Count > 2 && members[2] != null &&
                members[2].Battle.Defending;
            // An ORK combatant's status is the only injury source. Companion
            // renderers consume a snapshot for feedback, never write damage.
            for (int i = 1; i < members.Count; i++)
                formation.RefreshCompanionHealth(i,
                    inBattle && i < members.Count && members[i] != null
                        ? members[i].Status[HealthStatusIndex].GetValue() : float.NaN, inBattle);
            formation.RenderFollowers(inBattle, secondDefending, thirdDefending);
        }

        private void Fail(string reason)
        {
            InitializationError = reason;
            Debug.LogError("ORK party initialization failed: " + reason, this);
        }

        private void OnDestroy()
        {
            EncounterReleasing?.Invoke(this);
            if (registrationWatch != null)
            {
                StopCoroutine(registrationWatch);
                registrationWatch = null;
            }
            known3DControllers.Clear();
            activeBattle = null;
            // ORK's own CombatantComponent unregisters each extra enemy as its
            // actor is disabled. Actors under this bridge leave with it;
            // only destroy runtime actors parented elsewhere.
            foreach (GameObject actor in extraEnemyActors)
                if (actor != null && !actor.transform.IsChildOf(transform))
                    Destroy(actor);
            extraEnemyActors.Clear();
            extraEnemySpawnGroups.Clear();
            enemies.Clear();
            for (int i = 1; i < guardEventHandlers.Length; i++)
            {
                if (guardEventHandlers[i] != null && i < members.Count &&
                    members[i] != null)
                    members[i].Events.DefendingStateChangedSimple -= guardEventHandlers[i];
            }
        }
    }
}
