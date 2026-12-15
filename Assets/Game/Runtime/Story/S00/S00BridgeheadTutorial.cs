using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>One finished tutorial turn: what was previewed and what ORK actually did.</summary>
    public sealed class S00TutorialTurnRecord
    {
        public S00TutorialTurnRecord(int turn, S00TutorialIntentRow intents, string action,
            int preview, int heroDelta, int expectedHeroDelta, int[] enemyDeltas,
            int[] expectedEnemyDeltas, S00TutorialOutcome outcome, string logLine)
        {
            Turn = turn;
            Intents = intents;
            Action = action;
            Preview = preview;
            HeroDelta = heroDelta;
            ExpectedHeroDelta = expectedHeroDelta;
            EnemyDeltas = enemyDeltas;
            ExpectedEnemyDeltas = expectedEnemyDeltas;
            Outcome = outcome;
            LogLine = logLine;
        }

        /// <summary>0-based tutorial turn (T1 is 0).</summary>
        public int Turn { get; }
        public S00TutorialIntentRow Intents { get; }
        /// <summary>The hero's command ("Attack(0)", "Shield", "Steady"), or "foreign".</summary>
        public string Action { get; }
        /// <summary>Damage the rules previewed for that command; -1 when no command was given.</summary>
        public int Preview { get; }
        /// <summary>HP the hero actually lost in ORK this turn.</summary>
        public int HeroDelta { get; }
        public int ExpectedHeroDelta { get; }
        /// <summary>HP each enemy actually lost in ORK this turn.</summary>
        public IReadOnlyList<int> EnemyDeltas { get; }
        public IReadOnlyList<int> ExpectedEnemyDeltas { get; }
        public S00TutorialOutcome Outcome { get; }
        public string LogLine { get; }
    }

    /// <summary>
    /// Runs the S00 bridgehead tutorial rules inside a native ORK battle.
    ///
    /// ORK keeps the turn order, the action queue, HP and death. This
    /// director owns only the tutorial turn number, the turn-start mirror
    /// (<see cref="S00TutorialState"/>, read back from ORK at every hero
    /// turn start) and the intents frozen for that turn. When an enemy
    /// starts choosing, its frozen intent is queued as ORK's next action
    /// (<see cref="OrkScriptedIntentAction"/>); the hero's command is the
    /// same kind of action. Both apply the result of
    /// <see cref="S00BridgeheadTutorialRules.Step"/> through ORK's own
    /// status pipeline, so the previewed numbers are the numbers dealt.
    ///
    /// Off balance and charged live on the enemies' ORK variables
    /// (<see cref="OffBalanceKey"/>, <see cref="ChargedKey"/>); nothing is
    /// placed on the hero. <see cref="ClearTutorialKeys"/> removes every
    /// <see cref="VariablePrefix"/> key on exit.
    /// </summary>
    public sealed class S00BridgeheadTutorial : IOrkScriptedIntentResolver, IRpgBattleTurnSignals
    {
        public const string VariablePrefix = "rpg.combat.s00.";
        public const string OffBalanceKey = VariablePrefix + "off_balance";
        public const string ChargedKey = VariablePrefix + "charged";
        public const string TurnLogMarker = "RPG_S00_TUTORIAL_TURN";
        public const string FallbackLogMarker = "RPG_S00_INTENT_FALLBACK";
        public const string DesyncLogMarker = "RPG_S00_TUTORIAL_DESYNC";
        public const string ForeignHeroLogMarker = "RPG_S00_TUTORIAL_FOREIGN_HERO_ACTION";

        private const int EnemyCount = S00TutorialState.EnemyCount;

        private readonly S00BridgeheadTutorialRules rules;
        private readonly Combatant[] enemies = new Combatant[EnemyCount];
        private readonly Notify[] enemyChoosingHandlers = new Notify[EnemyCount];
        private readonly Notify[] enemyActionHandlers = new Notify[EnemyCount];
        private readonly int[] enemyHpAtTurnStart = new int[EnemyCount];
        private readonly List<S00TutorialTurnRecord> history = new List<S00TutorialTurnRecord>();
        private Combatant hero;
        private Notify heroChoosingHandler;
        private Notify heroActionHandler;
        private bool prepared;
        private S00TutorialState state;
        private S00TutorialIntentRow intents;
        private S00TutorialStepResult pendingStep;
        private int pendingPreview = -1;
        // The hero ran an ORK action that is not a tutorial command (for
        // example a direct base attack). The turn still advances.
        private bool foreignHeroAction;
        private int heroHpAtTurnStart;

        public S00BridgeheadTutorial(S00BridgeheadTutorialRules rules)
        {
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        public S00BridgeheadTutorialRules Rules => rules;
        public bool IsAttached => hero != null;
        public bool IsPrepared => prepared;

        /// <summary>Turn-start state of the current turn; also the retry snapshot.</summary>
        public S00TutorialState State => state;

        /// <summary>Intents frozen at this turn start (None for a fallen enemy).</summary>
        public S00TutorialIntentRow Intents => intents;

        /// <summary>The hero already chose this turn (a tutorial command or a foreign action).</summary>
        public bool HasCommitted => pendingStep != null || foreignHeroAction;

        public S00TutorialAction? CommittedAction => pendingStep?.Action;
        public IReadOnlyList<S00TutorialTurnRecord> History => history;
        public int FallbackCount { get; private set; }
        public int DesyncCount { get; private set; }

        /// <summary>Counts turn starts, so a view can refresh once per turn.</summary>
        public int TurnSerial { get; private set; }

        /// <summary>Localization key of this turn's one-line hint.</summary>
        public string HintKey => rules.HintFor(state);

        /// <summary>Shen Li shouts only together with the authored T4 hint.</summary>
        public bool ShowsShenLiShout => rules.HintIdFor(state) == S00TutorialHint.Turn4;

        public event Action<int> ActorChanged;
        public event Action TurnStarted;
        public event Action<S00TutorialAction> HeroActed;
        public event Action<int, S00TutorialEnemyResolution> EnemyActed;

        public Combatant Hero => hero;
        public Combatant Enemy(int index) => enemies[index];

        public void Attach(Combatant heroCombatant, IReadOnlyList<Combatant> roster)
        {
            if (heroCombatant == null)
                throw new ArgumentNullException(nameof(heroCombatant));
            if (roster == null || roster.Count < EnemyCount)
                throw new ArgumentException($"The S00 tutorial needs {EnemyCount} ORK enemies.", nameof(roster));
            Detach();
            hero = heroCombatant;
            heroChoosingHandler = OnHeroChoosingChanged;
            heroActionHandler = OnHeroActionChanged;
            hero.Events.ChoosingStateChangedSimple += heroChoosingHandler;
            hero.Events.CurrentActionChangedSimple += heroActionHandler;
            for (int i = 0; i < EnemyCount; i++)
            {
                Combatant enemy = roster[i] ?? throw new ArgumentException($"ORK enemy {i} is missing.", nameof(roster));
                int index = i;
                enemies[i] = enemy;
                enemyChoosingHandlers[i] = () => OnEnemyChoosingChanged(index);
                enemyActionHandlers[i] = () => OnEnemyActionChanged(index);
                enemy.Events.ChoosingStateChangedSimple += enemyChoosingHandlers[i];
                enemy.Events.CurrentActionChangedSimple += enemyActionHandlers[i];
            }
        }

        public void Detach()
        {
            if (hero != null)
            {
                hero.Events.ChoosingStateChangedSimple -= heroChoosingHandler;
                hero.Events.CurrentActionChangedSimple -= heroActionHandler;
            }
            for (int i = 0; i < EnemyCount; i++)
            {
                if (enemies[i] != null)
                {
                    enemies[i].Events.ChoosingStateChangedSimple -= enemyChoosingHandlers[i];
                    enemies[i].Events.CurrentActionChangedSimple -= enemyActionHandlers[i];
                }
                enemies[i] = null;
                enemyChoosingHandlers[i] = null;
                enemyActionHandlers[i] = null;
            }
            hero = null;
            heroChoosingHandler = null;
            heroActionHandler = null;
            prepared = false;
            pendingStep = null;
            pendingPreview = -1;
            foreignHeroAction = false;
        }

        /// <summary>
        /// Writes <paramref name="start"/> into ORK (HP, alive or dead, the
        /// enemy variables) and starts that turn. Call it while no ORK
        /// battle runs: for a new attempt with the rules' initial state, or
        /// for a retry with <see cref="State"/> (the turn-start snapshot).
        /// It may also run at the hero's first chooser of a turn, before any
        /// command: ORK and the tutorial then hold the same numbers.
        /// </summary>
        public void Prepare(in S00TutorialState start)
        {
            if (hero == null)
                throw new InvalidOperationException("Attach the S00 tutorial to ORK before preparing a turn.");
            WriteState(start);
            BeginTurn(start);
        }

        /// <summary>Enemies that are alive in ORK, in roster order.</summary>
        public List<Combatant> LiveEnemies()
        {
            var live = new List<Combatant>(EnemyCount);
            for (int i = 0; i < EnemyCount; i++)
                if (enemies[i] != null && !enemies[i].Status.IsDead)
                    live.Add(enemies[i]);
            return live;
        }

        public bool CanCommit(S00TutorialAction action)
        {
            if (!prepared || hero == null || HasCommitted || hero.Status.IsDead || !hero.Actions.IsChoosing)
                return false;
            if (hero.Actions.BlockActionUse || hero.Actions.ActionState != CombatantActionState.Available ||
                hero.Status.Effects.BlockAllActions ||
                !hero.Battle.CanUse(ORK.Battle.GetNoneActionCost(hero, false)))
                return false;
            if (!rules.IsLegal(state, action))
                return false;
            if (action.Kind == S00TutorialActionKind.Attack)
            {
                Combatant target = enemies[action.Target];
                if (target == null || target.Status.IsDead)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Resolves the turn with the rules and queues the hero's command as
        /// an ORK action. Returns false (and changes nothing) when the
        /// command is not legal now or ORK refused it.
        /// </summary>
        public bool TryCommit(S00TutorialAction action)
        {
            if (!CanCommit(action))
                return false;
            pendingStep = rules.Step(state, action);
            pendingPreview = rules.PreviewDamage(state, action);
            hero.Actions.AddAccess(new OrkScriptedIntentAction(hero, this, state.Turn,
                OrkScriptedIntentAction.HeroSlot, HeroActionName(action)), false);
            if (hero.Actions.IsChoosing)
            {
                // ORK kept the chooser open: it did not take the command.
                pendingStep = null;
                pendingPreview = -1;
                return false;
            }
            return true;
        }

        /// <summary>Records the last turn once ORK ended the battle (win or defeat).</summary>
        public void Conclude()
        {
            if (prepared && HasCommitted)
                FinishTurn();
        }

        void IOrkScriptedIntentResolver.Resolve(OrkScriptedIntentAction action)
        {
            if (action == null || !prepared)
                return;
            if (action.IsHeroAction)
                ResolveHero(action);
            else
                ResolveEnemy(action);
        }

        private void ResolveHero(OrkScriptedIntentAction action)
        {
            S00TutorialStepResult step = pendingStep;
            if (step == null || action.Turn != step.Previous.Turn)
            {
                Debug.LogWarning($"S00 tutorial ignored a stale hero command from T{action.Turn + 1}.");
                return;
            }
            HeroActed?.Invoke(step.Action);
            ActorChanged?.Invoke(-1);
            if (step.Action.Kind == S00TutorialActionKind.Attack && step.HeroDamageDealt > 0)
                OrkScriptedIntentAction.ApplyDamage(enemies[step.Action.Target], hero, step.HeroDamageDealt, action);
        }

        private void ResolveEnemy(OrkScriptedIntentAction action)
        {
            int index = action.Slot;
            if (index < 0 || index >= EnemyCount || enemies[index] == null)
                return;
            Combatant enemy = enemies[index];
            S00TutorialIntent intent;
            int damage;
            bool offBalance;
            bool charged;
            S00TutorialStepResult step = pendingStep;
            if (step != null)
            {
                bool found = false;
                S00TutorialEnemyResolution resolution = default;
                foreach (S00TutorialEnemyResolution candidate in step.EnemyResolutions)
                {
                    if (candidate.EnemyIndex == index)
                    {
                        resolution = candidate;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    // The rules stopped the turn before this enemy: the hero's
                    // blow won it, or an earlier spearman's hit was lethal.
                    // The rules resolve spearmen in index order, but ORK may
                    // run them in its own turn order; that cannot change the
                    // result. Every listed hit still lands once, and an
                    // unlisted spearman deals nothing (the hero falls on the
                    // lethal listed hit whenever ORK runs it).
                    Debug.Log($"S00 tutorial enemy {index} has no hit in decided T{step.Previous.Turn + 1}.");
                    return;
                }
                intent = resolution.Intent;
                damage = resolution.DamageDealt;
                offBalance = resolution.BecameOffBalance;
                charged = resolution.BecameCharged;
            }
            else
            {
                // No tutorial command this turn: the frozen intent lands as if the hero attacked.
                intent = action.Turn == state.Turn ? intents[index] : S00TutorialIntent.Advance;
                if (intent == S00TutorialIntent.None)
                    intent = S00TutorialIntent.Advance;
                damage = rules.IncomingDamage(intent, S00TutorialActionKind.Attack, out offBalance);
                charged = intent == S00TutorialIntent.Brace;
            }

            SetFlag(enemy, OffBalanceKey, offBalance);
            SetFlag(enemy, ChargedKey, charged);
            EnemyActed?.Invoke(index, new S00TutorialEnemyResolution(index, intent, damage, offBalance, charged));
            ActorChanged?.Invoke(index);
            OrkScriptedIntentAction.ApplyDamage(hero, enemy, damage, action);
        }

        private void OnHeroChoosingChanged()
        {
            if (!prepared || hero == null || !hero.Actions.IsChoosing || hero.Status.IsDead)
                return;
            if (HasCommitted)
            {
                // A new hero chooser after a resolved turn: that turn is over.
                S00TutorialStepResult step = pendingStep;
                int nextTurn = state.Turn + 1;
                FinishTurn();
                S00TutorialState read = ReadOrkState(nextTurn);
                if (step != null && !read.Equals(step.Next))
                {
                    DesyncCount++;
                    Debug.LogError($"{DesyncLogMarker} expected {step.Next} but ORK has {read}.");
                }
                BeginTurn(read);
                return;
            }

            // The first chooser of a turn (or the same chooser reopened):
            // ORK's numbers are the truth, for example after a test set HP.
            S00TutorialState current = ReadOrkState(state.Turn);
            if (!current.Equals(state))
                BeginTurn(current);
        }

        private void OnHeroActionChanged()
        {
            BaseAction action = hero?.Actions.Current;
            if (!prepared || action == null || action is OrkScriptedIntentAction || !IsTurnAction(action))
                return;
            if (!HasCommitted)
            {
                foreignHeroAction = true;
                Debug.LogWarning($"{ForeignHeroLogMarker} t={state.Turn + 1} action={action.GetType().Name}");
            }
        }

        private void OnEnemyChoosingChanged(int index)
        {
            Combatant enemy = enemies[index];
            if (!prepared || enemy == null || !enemy.Actions.IsChoosing || enemy.Status.IsDead)
                return;
            S00TutorialIntent intent = intents[index];
            if (intent == S00TutorialIntent.None)
            {
                DesyncCount++;
                Debug.LogError($"{DesyncLogMarker} enemy {index} chooses in T{state.Turn + 1} but the tutorial has it down.");
                return;
            }
            // ORK's Choose consumes the next action before asking the AI.
            enemy.Actions.AddNextAction(new OrkScriptedIntentAction(enemy, this, state.Turn, index,
                EnemyActionName(index, intent)), NextBattleActionChange.Set);
        }

        private void OnEnemyActionChanged(int index)
        {
            BaseAction action = enemies[index]?.Actions.Current;
            if (!prepared || action == null || action is OrkScriptedIntentAction || !IsTurnAction(action))
                return;
            FallbackCount++;
            Debug.LogError($"{FallbackLogMarker} t={state.Turn + 1} enemy={index} action={action.GetType().Name}");
        }

        // The name ORK shows for a scripted action: the same player-facing
        // label as the HUD (for example "Shield" or "Thrust 0"), never a
        // debug form such as "Attack(0)".
        private static string HeroActionName(S00TutorialAction action)
        {
            switch (action.Kind)
            {
                case S00TutorialActionKind.Shield:
                    return Label("s00.tutorial.command.shield", "Shield");
                case S00TutorialActionKind.Steady:
                    return Label("s00.tutorial.command.steady", "Steady");
                default:
                    return Label("s00.bridgehead.command.attack", "Attack");
            }
        }

        private string EnemyActionName(int index, S00TutorialIntent intent)
        {
            // In Classic turns the hero has committed before the spearmen
            // choose, so the frozen number is the one that will land.
            int damage = rules.IntentDamage(intent);
            if (pendingStep != null)
                foreach (S00TutorialEnemyResolution resolution in pendingStep.EnemyResolutions)
                    if (resolution.EnemyIndex == index)
                        damage = resolution.DamageDealt;
            switch (intent)
            {
                case S00TutorialIntent.Advance:
                    return Label("s00.tutorial.intent.advance", "Advance");
                case S00TutorialIntent.Brace:
                    return Label("s00.tutorial.intent.brace", "Winding up");
                case S00TutorialIntent.Thrust:
                    return string.Format(Label("s00.tutorial.intent.thrust", "Thrust {0}"), damage);
                case S00TutorialIntent.Heavy:
                    return string.Format(Label("s00.tutorial.intent.heavy", "Heavy {0}"), damage);
                case S00TutorialIntent.Sway:
                    return string.Format(Label("s00.tutorial.intent.sway", "Sway {0}"), damage);
                default:
                    return "Spear";
            }
        }

        private static string Label(string key, string fallback)
        {
            try
            {
                string text = RpgUiLocalization.Get(key);
                return string.IsNullOrEmpty(text) || text == key ? fallback : text;
            }
            catch (Exception)
            {
                // Without the saved tables (a bare EditMode setup) keep the English name.
                return fallback;
            }
        }

        private static bool IsTurnAction(BaseAction action) =>
            !action.IsType(ActionType.Death) && !action.IsType(ActionType.Join) &&
            !action.IsType(ActionType.ChangeMember) && !action.IsType(ActionType.GridMove);

        private void BeginTurn(in S00TutorialState start)
        {
            state = start;
            intents = rules.ResolveIntents(start);
            pendingStep = null;
            pendingPreview = -1;
            foreignHeroAction = false;
            heroHpAtTurnStart = Hp(hero);
            for (int i = 0; i < EnemyCount; i++)
                enemyHpAtTurnStart[i] = Hp(enemies[i]);
            prepared = true;
            TurnSerial++;
            TurnStarted?.Invoke();
            ActorChanged?.Invoke(-1);
        }

        private void FinishTurn()
        {
            S00TutorialStepResult step = pendingStep;
            int heroDelta = heroHpAtTurnStart - Hp(hero);
            var enemyDeltas = new int[EnemyCount];
            var expectedEnemyDeltas = new int[EnemyCount];
            for (int i = 0; i < EnemyCount; i++)
            {
                enemyDeltas[i] = enemyHpAtTurnStart[i] - Hp(enemies[i]);
                expectedEnemyDeltas[i] = step != null ? step.Previous.EnemyHp(i) - step.Next.EnemyHp(i) : -1;
            }
            int expectedHeroDelta = step != null ? step.HeroHpLost : -1;
            S00TutorialOutcome outcome = step != null ? step.Outcome : S00TutorialOutcome.Continue;
            string action = step != null ? step.Action.ToString() : "foreign";
            string line = $"{TurnLogMarker} t={state.Turn + 1} intents={intents[0]},{intents[1]},{intents[2]} " +
                $"action={action} preview={pendingPreview} heroDelta={heroDelta} " +
                $"enemyDeltas={enemyDeltas[0]},{enemyDeltas[1]},{enemyDeltas[2]} " +
                $"expectedHeroDelta={expectedHeroDelta} " +
                $"expectedEnemyDeltas={expectedEnemyDeltas[0]},{expectedEnemyDeltas[1]},{expectedEnemyDeltas[2]} " +
                $"outcome={outcome} hero={Hp(hero)}";
            Debug.Log(line);
            history.Add(new S00TutorialTurnRecord(state.Turn, intents, action, pendingPreview, heroDelta,
                expectedHeroDelta, enemyDeltas, expectedEnemyDeltas, outcome, line));
            pendingStep = null;
            pendingPreview = -1;
            foreignHeroAction = false;
        }

        private S00TutorialState ReadOrkState(int turn)
        {
            var hp = new int[EnemyCount];
            int offBalance = 0;
            int charged = 0;
            for (int i = 0; i < EnemyCount; i++)
            {
                Combatant enemy = enemies[i];
                hp[i] = Hp(enemy);
                if (hp[i] <= 0)
                    continue;
                if (enemy.Variables.GetBool(OffBalanceKey))
                    offBalance |= 1 << i;
                if (enemy.Variables.GetBool(ChargedKey))
                    charged |= 1 << i;
            }
            return new S00TutorialState(turn, Hp(hero), hp[0], hp[1], hp[2], offBalance, charged);
        }

        private void WriteState(in S00TutorialState target)
        {
            if (hero.Status.IsDead)
                hero.Status.DeathState = CombatantDeathState.Alive;
            SetHealth(hero, target.HeroHp, Math.Max(rules.HeroMaxHp, target.HeroHp));
            for (int i = 0; i < EnemyCount; i++)
            {
                Combatant enemy = enemies[i];
                int maximum = Math.Max(rules.EnemyMaxHp(i), target.EnemyHp(i));
                if (target.IsEnemyAlive(i))
                {
                    if (enemy.Status.IsDead)
                        enemy.Status.DeathState = CombatantDeathState.Alive;
                    SetHealth(enemy, target.EnemyHp(i), maximum);
                }
                else
                {
                    // A fallen enemy stays down across a retry and is left out of the new battle.
                    SetHealth(enemy, 0, maximum);
                    enemy.Status.DeathState = CombatantDeathState.Dead;
                }
                SetFlag(enemy, OffBalanceKey, target.IsOffBalance(i));
                SetFlag(enemy, ChargedKey, target.IsCharged(i));
            }
        }

        /// <summary>Removes every <see cref="VariablePrefix"/> key from one ORK combatant.</summary>
        public static void ClearTutorialKeys(Combatant combatant)
        {
            if (combatant == null)
                return;
            VariableHandler variables = combatant.Variables;
            var keys = new List<string>();
            keys.AddRange(variables.GetBoolKeys());
            keys.AddRange(variables.GetIntKeys());
            keys.AddRange(variables.GetFloatKeys());
            keys.AddRange(variables.GetStringKeys());
            foreach (string key in keys)
                if (key != null && key.StartsWith(VariablePrefix, StringComparison.Ordinal))
                    variables.Remove(key, VariableRemoveType.All);
        }

        private static void SetFlag(Combatant combatant, string key, bool value)
        {
            if (value)
                combatant.Variables.Set(key, true);
            else
                combatant.Variables.Remove(key, VariableRemoveType.Bool);
        }

        private static int Hp(Combatant combatant)
        {
            if (combatant == null || combatant.Status.IsDead)
                return 0;
            return Math.Max(0, combatant.Status[OrkPartyBridge.HealthStatusIndex].GetValue());
        }

        private static void SetHealth(Combatant combatant, int current, int maximum)
        {
            StatusValue health = combatant.Status[OrkPartyBridge.HealthStatusIndex];
            health.MaxStatusValue?.InitValue(maximum);
            health.InitValue(current);
        }
    }
}
