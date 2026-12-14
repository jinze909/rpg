using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Runs <see cref="RpgSkirmishRules"/> inside a native ORK battle.
    ///
    /// ORK keeps the turn order, the action queue, HP and death. Each ally's
    /// command is queued as that ally's ORK action
    /// (<see cref="OrkScriptedIntentAction"/>); each opponent's telegraphed
    /// beat replaces its AI choice the same way. Once every standing ally
    /// has committed, the round is resolved by the rules and every result is
    /// applied at once through ORK's own status pipeline
    /// (<see cref="OrkScriptedIntentAction.ApplyDamage"/>), so the order in
    /// which ORK later runs the queued actions cannot change the numbers and
    /// the preview is the result. ORK's death check then ends the battle.
    /// </summary>
    public sealed class RpgSkirmishOrkDirector : IOrkScriptedIntentResolver
    {
        public const string RoundLogMarker = "RPG_SKIRMISH_ROUND";
        public const string DesyncLogMarker = "RPG_SKIRMISH_DESYNC";
        public const string FallbackLogMarker = "RPG_SKIRMISH_INTENT_FALLBACK";

        private readonly RpgSkirmishRules rules;
        private readonly Func<int, string> allyActionName;
        private readonly Func<int, RpgSkirmishBeat, string> enemyActionName;
        private Combatant[] allies = Array.Empty<Combatant>();
        private Combatant[] enemies = Array.Empty<Combatant>();
        private Notify[] enemyChoosingHandlers = Array.Empty<Notify>();
        private Notify[] enemyActionHandlers = Array.Empty<Notify>();
        private RpgSkirmishCommand?[] committed = Array.Empty<RpgSkirmishCommand?>();
        private readonly List<RpgSkirmishStep> history = new List<RpgSkirmishStep>();
        private bool prepared;

        public RpgSkirmishOrkDirector(RpgSkirmishRules rules,
            Func<int, string> allyActionName = null,
            Func<int, RpgSkirmishBeat, string> enemyActionName = null)
        {
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
            this.allyActionName = allyActionName;
            this.enemyActionName = enemyActionName;
        }

        public RpgSkirmishRules Rules => rules;
        public bool IsAttached => allies.Length > 0;
        public bool IsPrepared => prepared;
        /// <summary>Turn-start numbers of the current round.</summary>
        public RpgSkirmishState State { get; private set; }
        /// <summary>The last resolved round, or null before the first.</summary>
        public RpgSkirmishStep LastStep { get; private set; }
        public IReadOnlyList<RpgSkirmishStep> History => history;
        public int DesyncCount { get; private set; }
        public int FallbackCount { get; private set; }
        /// <summary>Counts rounds started, so a view can refresh once per round.</summary>
        public int RoundSerial { get; private set; }

        public event Action RoundResolved;

        public RpgSkirmishCommand? CommittedCommand(int ally) =>
            ally >= 0 && ally < committed.Length ? committed[ally] : null;

        public void Attach(IReadOnlyList<Combatant> partyMembers, IReadOnlyList<Combatant> opponents)
        {
            if (partyMembers == null || partyMembers.Count != rules.Allies.Count)
                throw new ArgumentException("One ORK combatant per skirmish ally.", nameof(partyMembers));
            if (opponents == null || opponents.Count != rules.Enemies.Count)
                throw new ArgumentException("One ORK combatant per skirmish opponent.", nameof(opponents));
            Detach();
            allies = new Combatant[partyMembers.Count];
            for (int i = 0; i < allies.Length; i++)
                allies[i] = partyMembers[i] ?? throw new ArgumentException($"ORK ally {i} is missing.", nameof(partyMembers));
            enemies = new Combatant[opponents.Count];
            enemyChoosingHandlers = new Notify[opponents.Count];
            enemyActionHandlers = new Notify[opponents.Count];
            for (int i = 0; i < enemies.Length; i++)
            {
                Combatant enemy = opponents[i] ?? throw new ArgumentException($"ORK opponent {i} is missing.", nameof(opponents));
                int index = i;
                enemies[i] = enemy;
                enemyChoosingHandlers[i] = () => OnEnemyChoosingChanged(index);
                enemyActionHandlers[i] = () => OnEnemyActionChanged(index);
                enemy.Events.ChoosingStateChangedSimple += enemyChoosingHandlers[i];
                enemy.Events.CurrentActionChangedSimple += enemyActionHandlers[i];
            }
            committed = new RpgSkirmishCommand?[allies.Length];
        }

        public void Detach()
        {
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] == null) continue;
                enemies[i].Events.ChoosingStateChangedSimple -= enemyChoosingHandlers[i];
                enemies[i].Events.CurrentActionChangedSimple -= enemyActionHandlers[i];
            }
            allies = Array.Empty<Combatant>();
            enemies = Array.Empty<Combatant>();
            enemyChoosingHandlers = Array.Empty<Notify>();
            enemyActionHandlers = Array.Empty<Notify>();
            committed = Array.Empty<RpgSkirmishCommand?>();
            prepared = false;
        }

        public Combatant Ally(int index) => allies[index];
        public Combatant Enemy(int index) => enemies[index];

        /// <summary>
        /// Writes <paramref name="start"/> into ORK (HP, alive or down) and
        /// starts that round. Call it while no ORK battle runs: for a new
        /// attempt or a retry from the rules' initial state.
        /// </summary>
        public void Prepare(RpgSkirmishState start)
        {
            if (!IsAttached)
                throw new InvalidOperationException("Attach the skirmish to ORK before preparing it.");
            if (start == null) throw new ArgumentNullException(nameof(start));
            for (int i = 0; i < allies.Length; i++)
                WriteHealth(allies[i], start.AllyHp(i), Math.Max(rules.Allies[i].MaxHp, start.AllyHp(i)));
            for (int i = 0; i < enemies.Length; i++)
                WriteHealth(enemies[i], start.EnemyHp(i), Math.Max(rules.Enemies[i].MaxHp, start.EnemyHp(i)));
            history.Clear();
            LastStep = null;
            BeginRound(start);
            prepared = true;
        }

        /// <summary>The first standing ally whom ORK is asking for a command and who has not given one.</summary>
        public int ChoosingAlly
        {
            get
            {
                if (!prepared || Outcome != RpgSkirmishOutcome.Ongoing) return -1;
                for (int i = 0; i < allies.Length; i++)
                    if (committed[i] == null && State.IsAllyUp(i) && IsChoosing(allies[i]))
                        return i;
                return -1;
            }
        }

        public RpgSkirmishOutcome Outcome => State == null ? RpgSkirmishOutcome.Ongoing : rules.OutcomeOf(State);

        public bool CanCommit(int ally, RpgSkirmishCommand command)
        {
            if (!prepared || ally < 0 || ally >= allies.Length || committed[ally] != null ||
                Outcome != RpgSkirmishOutcome.Ongoing || !rules.IsLegal(State, ally, command))
                return false;
            Combatant member = allies[ally];
            return IsChoosing(member) && !member.Actions.BlockActionUse &&
                member.Actions.ActionState == CombatantActionState.Available &&
                !member.Status.Effects.BlockAllActions &&
                member.Battle.CanUse(ORK.Battle.GetNoneActionCost(member, false));
        }

        /// <summary>
        /// Queues the ally's command as its ORK action. When it was the last
        /// standing ally to commit, the round resolves and ORK receives
        /// every result. Returns false (and changes nothing) when the command
        /// is not legal now or ORK refused it.
        /// </summary>
        public bool TryCommit(int ally, RpgSkirmishCommand command)
        {
            if (!CanCommit(ally, command))
                return false;
            Combatant member = allies[ally];
            member.Actions.AddAccess(new OrkScriptedIntentAction(member, this, State.Round,
                OrkScriptedIntentAction.HeroSlot, allyActionName?.Invoke(ally)), false);
            if (member.Actions.IsChoosing)
                return false; // ORK kept the chooser open: it did not take the command.
            committed[ally] = command;
            if (AllStandingAlliesCommitted())
                ResolveRound();
            return true;
        }

        private bool AllStandingAlliesCommitted()
        {
            for (int i = 0; i < allies.Length; i++)
                if (State.IsAllyUp(i) && committed[i] == null)
                    return false;
            return true;
        }

        private void ResolveRound()
        {
            var commands = new RpgSkirmishCommand[allies.Length];
            for (int i = 0; i < commands.Length; i++)
                commands[i] = committed[i] ?? RpgSkirmishCommand.Strike(-1);
            RpgSkirmishStep step = rules.Step(State, commands);
            foreach (RpgSkirmishEvent line in step.Events)
            {
                switch (line.Kind)
                {
                    case RpgSkirmishEventKind.Strike:
                        OrkScriptedIntentAction.ApplyDamage(enemies[line.Target], allies[line.Actor], line.Amount, this);
                        break;
                    case RpgSkirmishEventKind.StandDown:
                        OrkScriptedIntentAction.ApplyDamage(enemies[line.Target], allies[0], line.Amount, this);
                        break;
                    case RpgSkirmishEventKind.Hit:
                        OrkScriptedIntentAction.ApplyDamage(allies[line.Target], enemies[line.Actor], line.Amount, this);
                        break;
                }
            }
            history.Add(step);
            LastStep = step;
            Debug.Log($"{RoundLogMarker} {step.Previous} -> {step.Next} {step.Outcome}");
            RpgSkirmishState read = ReadOrk(step.Next.Round, step.Next);
            if (!read.Equals(step.Next))
            {
                DesyncCount++;
                Debug.LogError($"{DesyncLogMarker} expected {step.Next} but ORK has {read}.");
            }
            BeginRound(step.Next);
            RoundResolved?.Invoke();
        }

        void IOrkScriptedIntentResolver.Resolve(OrkScriptedIntentAction action)
        {
            // Every result of the round was applied when the last ally
            // committed; the queued ORK actions only carry turn and cost.
        }

        private void BeginRound(RpgSkirmishState start)
        {
            State = start;
            for (int i = 0; i < committed.Length; i++)
                committed[i] = null;
            RoundSerial++;
        }

        private void OnEnemyChoosingChanged(int index)
        {
            Combatant enemy = enemies[index];
            if (!prepared || enemy == null || !enemy.Actions.IsChoosing || enemy.Status.IsDead)
                return;
            // ORK's Choose consumes the next action before asking the AI,
            // so the telegraphed beat replaces any native attack.
            RpgSkirmishBeat beat = rules.BeatFor(State, index);
            enemy.Actions.AddNextAction(new OrkScriptedIntentAction(enemy, this, State.Round, index,
                enemyActionName?.Invoke(index, beat)), NextBattleActionChange.Set);
        }

        private void OnEnemyActionChanged(int index)
        {
            BaseAction action = index < enemies.Length ? enemies[index]?.Actions.Current : null;
            if (!prepared || action == null || action is OrkScriptedIntentAction ||
                action.IsType(ActionType.Death) || action.IsType(ActionType.Join) ||
                action.IsType(ActionType.ChangeMember) || action.IsType(ActionType.GridMove))
                return;
            FallbackCount++;
            Debug.LogError($"{FallbackLogMarker} r={State.Round + 1} enemy={index} action={action.GetType().Name}");
        }

        private RpgSkirmishState ReadOrk(int round, RpgSkirmishState like)
        {
            var allyHp = new int[allies.Length];
            for (int i = 0; i < allyHp.Length; i++)
                allyHp[i] = Hp(allies[i]);
            var enemyHp = new int[enemies.Length];
            for (int i = 0; i < enemyHp.Length; i++)
                enemyHp[i] = Hp(enemies[i]);
            var used = new int[allies.Length];
            for (int i = 0; i < used.Length; i++)
                used[i] = like.SpecialUsedRound(i);
            return new RpgSkirmishState(round, allyHp, enemyHp, used);
        }

        private static bool IsChoosing(Combatant combatant) =>
            combatant != null && !combatant.Status.IsDead && combatant.Actions.IsChoosing &&
            OrkPartyBridge.IsActiveBattleSceneActor(combatant.GameObject);

        /// <summary>HP as ORK holds it; a dead combatant counts as 0.</summary>
        public static int Hp(Combatant combatant)
        {
            if (combatant == null || combatant.Status.IsDead)
                return 0;
            return Math.Max(0, combatant.Status[OrkPartyBridge.HealthStatusIndex].GetValue());
        }

        private static void WriteHealth(Combatant combatant, int current, int maximum)
        {
            if (current > 0 && combatant.Status.IsDead)
                combatant.Status.DeathState = CombatantDeathState.Alive;
            StatusValue health = combatant.Status[OrkPartyBridge.HealthStatusIndex];
            health.MaxStatusValue?.InitValue(maximum);
            health.InitValue(current);
            if (current <= 0)
                combatant.Status.DeathState = CombatantDeathState.Dead;
        }
    }
}
