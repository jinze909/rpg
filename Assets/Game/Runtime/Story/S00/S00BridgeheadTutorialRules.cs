using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>What one bridgehead spearman shows (and then does) this turn.</summary>
    public enum S00TutorialIntent
    {
        /// <summary>No intent: the enemy is down.</summary>
        None = 0,
        Advance = 1,
        Thrust = 2,
        /// <summary>Winds up (charges) for a heavy thrust next turn. Deals no damage.</summary>
        Brace = 3,
        Heavy = 4,
        /// <summary>Sways the bridge cable.</summary>
        Sway = 5,
    }

    public enum S00TutorialActionKind
    {
        Attack = 0,
        Shield = 1,
        Steady = 2,
    }

    public enum S00TutorialOutcome
    {
        Continue = 0,
        Win = 1,
        Defeat = 2,
    }

    /// <summary>
    /// Which hint line the HUD shows at a turn start. Turn1..Turn7 are the
    /// authored per-turn hints; the rest are fallbacks chosen from the live
    /// intents whenever the authored line would not describe the board.
    /// </summary>
    public enum S00TutorialHint
    {
        Turn1 = 0,
        Turn2 = 1,
        Turn3 = 2,
        Turn4 = 3,
        Turn5 = 4,
        Turn6 = 5,
        Turn7 = 6,
        FallbackHeavy = 7,
        FallbackSway = 8,
        FallbackOpenAndThrust = 9,
        FallbackOpen = 10,
        FallbackThrust = 11,
        FallbackQuiet = 12,
    }

    /// <summary>
    /// Three intents, one per enemy slot. Used both for authored script rows
    /// (serialized in the tuning asset) and for resolved per-turn intents.
    /// </summary>
    [Serializable]
    public struct S00TutorialIntentRow : IEquatable<S00TutorialIntentRow>
    {
        [SerializeField] private S00TutorialIntent enemy0;
        [SerializeField] private S00TutorialIntent enemy1;
        [SerializeField] private S00TutorialIntent enemy2;

        public S00TutorialIntentRow(S00TutorialIntent enemy0, S00TutorialIntent enemy1, S00TutorialIntent enemy2)
        {
            this.enemy0 = enemy0;
            this.enemy1 = enemy1;
            this.enemy2 = enemy2;
        }

        public S00TutorialIntent this[int enemyIndex]
        {
            get
            {
                switch (enemyIndex)
                {
                    case 0: return enemy0;
                    case 1: return enemy1;
                    case 2: return enemy2;
                    default: throw new ArgumentOutOfRangeException(nameof(enemyIndex));
                }
            }
        }

        public bool Contains(S00TutorialIntent intent)
        {
            return enemy0 == intent || enemy1 == intent || enemy2 == intent;
        }

        public bool Equals(S00TutorialIntentRow other)
        {
            return enemy0 == other.enemy0 && enemy1 == other.enemy1 && enemy2 == other.enemy2;
        }

        public override bool Equals(object obj) => obj is S00TutorialIntentRow other && Equals(other);

        public override int GetHashCode() => ((int)enemy0 * 8 + (int)enemy1) * 8 + (int)enemy2;

        public override string ToString() => $"({enemy0}, {enemy1}, {enemy2})";
    }

    public readonly struct S00TutorialAction : IEquatable<S00TutorialAction>
    {
        public readonly S00TutorialActionKind Kind;
        /// <summary>Enemy index for <see cref="S00TutorialActionKind.Attack"/>; -1 otherwise.</summary>
        public readonly int Target;

        private S00TutorialAction(S00TutorialActionKind kind, int target)
        {
            Kind = kind;
            Target = target;
        }

        public static S00TutorialAction Attack(int target) => new S00TutorialAction(S00TutorialActionKind.Attack, target);
        public static S00TutorialAction Shield => new S00TutorialAction(S00TutorialActionKind.Shield, -1);
        public static S00TutorialAction Steady => new S00TutorialAction(S00TutorialActionKind.Steady, -1);

        public bool Equals(S00TutorialAction other) => Kind == other.Kind && Target == other.Target;
        public override bool Equals(object obj) => obj is S00TutorialAction other && Equals(other);
        public override int GetHashCode() => (int)Kind * 8 + Target + 1;
        public override string ToString() => Kind == S00TutorialActionKind.Attack ? $"Attack({Target})" : Kind.ToString();
    }

    /// <summary>
    /// Immutable turn-start state. Enemy and hero HP are clamped at zero so
    /// that equal boards compare equal (the simulator's state key).
    /// </summary>
    public readonly struct S00TutorialState : IEquatable<S00TutorialState>
    {
        public const int EnemyCount = 3;

        /// <summary>0-based turn index (T1 is 0).</summary>
        public readonly int Turn;
        public readonly int HeroHp;
        private readonly int enemyHp0;
        private readonly int enemyHp1;
        private readonly int enemyHp2;
        /// <summary>Bit i set: enemy i is off balance for this whole turn.</summary>
        public readonly int OffBalanceMask;
        /// <summary>Bit i set: enemy i really braced last turn, so a scripted heavy thrust lands as heavy.</summary>
        public readonly int ChargedMask;

        public S00TutorialState(int turn, int heroHp, int enemyHp0, int enemyHp1, int enemyHp2, int offBalanceMask, int chargedMask)
        {
            if (turn < 0)
                throw new ArgumentOutOfRangeException(nameof(turn));
            Turn = turn;
            HeroHp = Math.Max(0, heroHp);
            this.enemyHp0 = Math.Max(0, enemyHp0);
            this.enemyHp1 = Math.Max(0, enemyHp1);
            this.enemyHp2 = Math.Max(0, enemyHp2);
            OffBalanceMask = offBalanceMask & 7;
            ChargedMask = chargedMask & 7;
        }

        public int EnemyHp(int enemyIndex)
        {
            switch (enemyIndex)
            {
                case 0: return enemyHp0;
                case 1: return enemyHp1;
                case 2: return enemyHp2;
                default: throw new ArgumentOutOfRangeException(nameof(enemyIndex));
            }
        }

        public bool IsEnemyAlive(int enemyIndex) => EnemyHp(enemyIndex) > 0;
        public bool IsOffBalance(int enemyIndex) => (OffBalanceMask & (1 << enemyIndex)) != 0;
        public bool IsCharged(int enemyIndex) => (ChargedMask & (1 << enemyIndex)) != 0;
        public bool IsHeroDown => HeroHp <= 0;
        public bool AllEnemiesDown => enemyHp0 <= 0 && enemyHp1 <= 0 && enemyHp2 <= 0;

        public int LiveEnemyCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < EnemyCount; i++)
                    if (IsEnemyAlive(i))
                        count++;
                return count;
            }
        }

        public S00TutorialState WithTurn(int turn)
        {
            return new S00TutorialState(turn, HeroHp, enemyHp0, enemyHp1, enemyHp2, OffBalanceMask, ChargedMask);
        }

        public bool Equals(S00TutorialState other)
        {
            return Turn == other.Turn && HeroHp == other.HeroHp
                && enemyHp0 == other.enemyHp0 && enemyHp1 == other.enemyHp1 && enemyHp2 == other.enemyHp2
                && OffBalanceMask == other.OffBalanceMask && ChargedMask == other.ChargedMask;
        }

        public override bool Equals(object obj) => obj is S00TutorialState other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Turn;
                hash = hash * 31 + HeroHp;
                hash = hash * 31 + enemyHp0;
                hash = hash * 31 + enemyHp1;
                hash = hash * 31 + enemyHp2;
                hash = hash * 31 + OffBalanceMask;
                hash = hash * 31 + ChargedMask;
                return hash;
            }
        }

        public override string ToString()
        {
            return $"T{Turn + 1} hero {HeroHp} enemies [{enemyHp0}, {enemyHp1}, {enemyHp2}] offBalance {OffBalanceMask} charged {ChargedMask}";
        }
    }

    /// <summary>What one live enemy did during the enemy phase of a step.</summary>
    public readonly struct S00TutorialEnemyResolution
    {
        public readonly int EnemyIndex;
        public readonly S00TutorialIntent Intent;
        /// <summary>Damage this enemy dealt to the hero (after shield/steady, before clamping hero HP).</summary>
        public readonly int DamageDealt;
        public readonly bool BecameOffBalance;
        public readonly bool BecameCharged;

        public S00TutorialEnemyResolution(int enemyIndex, S00TutorialIntent intent, int damageDealt, bool becameOffBalance, bool becameCharged)
        {
            EnemyIndex = enemyIndex;
            Intent = intent;
            DamageDealt = damageDealt;
            BecameOffBalance = becameOffBalance;
            BecameCharged = becameCharged;
        }
    }

    public sealed class S00TutorialStepResult
    {
        public S00TutorialStepResult(
            S00TutorialOutcome outcome,
            S00TutorialState previous,
            S00TutorialState next,
            S00TutorialAction action,
            int heroDamageDealt,
            bool targetWasOffBalance,
            bool targetDefeated,
            IReadOnlyList<S00TutorialEnemyResolution> enemyResolutions)
        {
            Outcome = outcome;
            Previous = previous;
            Next = next;
            Action = action;
            HeroDamageDealt = heroDamageDealt;
            TargetWasOffBalance = targetWasOffBalance;
            TargetDefeated = targetDefeated;
            EnemyResolutions = enemyResolutions;
        }

        public S00TutorialOutcome Outcome { get; }
        public S00TutorialState Previous { get; }
        /// <summary>The next turn-start state (turn already advanced, also on win/defeat).</summary>
        public S00TutorialState Next { get; }
        public S00TutorialAction Action { get; }
        /// <summary>Damage the hero's attack dealt (0 for shield/steady).</summary>
        public int HeroDamageDealt { get; }
        public bool TargetWasOffBalance { get; }
        public bool TargetDefeated { get; }
        /// <summary>Enemies that acted, in acting order. Enemies after a fatal hit do not act.</summary>
        public IReadOnlyList<S00TutorialEnemyResolution> EnemyResolutions { get; }
        public int HeroHpLost => Previous.HeroHp - Next.HeroHp;
    }

    /// <summary>
    /// Deterministic rules of the S00 bridgehead solo tutorial battle; a
    /// port of the design simulator (engine.py / report.py FINAL).
    ///
    /// The hero acts first, then each live enemy in index order. Attack deals
    /// the attack value to one live enemy, plus the off-balance bonus when that
    /// enemy is off balance this turn. Shield reduces every spear hit (thrust
    /// or heavy) and puts every enemy that struck with one off balance; it
    /// does not reduce sway. Steady is legal only when a live enemy's resolved
    /// intent is sway; it zeroes sway damage and puts every swayer off balance.
    /// Off balance set on turn N lasts all of turn N+1, forces that enemy's
    /// intent to advance and adds the bonus. A scripted heavy thrust without a
    /// real brace on the previous turn lands as a plain thrust. Dead enemies
    /// have no intent. The hero at 0 HP loses at once; the last enemy down
    /// wins at once. Past the script, the last loop-length rows repeat.
    ///
    /// Immutable: copies everything it needs from the tuning asset, so it does
    /// not depend on that asset's lifetime.
    /// </summary>
    public sealed class S00BridgeheadTutorialRules
    {
        /// <summary>Number of authored per-turn hints (T1..T7); the scripted hint conditions below are written for these turns.</summary>
        public const int ScriptedHintCount = 7;

        private readonly int heroMaxHp;
        private readonly int[] enemyMaxHp;
        private readonly int heroAttack;
        private readonly int offBalanceBonus;
        private readonly int shieldReduction;
        private readonly int advanceDamage;
        private readonly int thrustDamage;
        private readonly int braceDamage;
        private readonly int heavyDamage;
        private readonly int swayDamage;
        private readonly S00TutorialIntentRow[] script;
        private readonly int loopLength;
        private readonly int attackUnlockTurn;
        private readonly int shieldUnlockTurn;
        private readonly int steadyUnlockTurn;
        private readonly int targetWinTurns;
        private readonly string[] hintKeys;
        private readonly string shenLiTurn4ShoutKey;

        public S00BridgeheadTutorialRules(S00BridgeheadTutorialTuning tuning)
        {
            if (tuning == null)
                throw new ArgumentNullException(nameof(tuning));
            if (!tuning.Validate(out string error))
                throw new ArgumentException("Invalid S00 bridgehead tutorial tuning: " + error, nameof(tuning));

            heroMaxHp = tuning.HeroHp;
            enemyMaxHp = new int[S00TutorialState.EnemyCount];
            for (int i = 0; i < enemyMaxHp.Length; i++)
                enemyMaxHp[i] = tuning.EnemyHp(i);
            heroAttack = tuning.HeroAttack;
            offBalanceBonus = tuning.OffBalanceBonus;
            shieldReduction = tuning.ShieldReduction;
            advanceDamage = tuning.AdvanceDamage;
            thrustDamage = tuning.ThrustDamage;
            braceDamage = tuning.BraceDamage;
            heavyDamage = tuning.HeavyDamage;
            swayDamage = tuning.SwayDamage;
            script = new S00TutorialIntentRow[tuning.ScriptLength];
            for (int t = 0; t < script.Length; t++)
                script[t] = tuning.ScriptRow(t);
            loopLength = tuning.LoopLength;
            attackUnlockTurn = tuning.AttackUnlockTurn;
            shieldUnlockTurn = tuning.ShieldUnlockTurn;
            steadyUnlockTurn = tuning.SteadyUnlockTurn;
            targetWinTurns = tuning.TargetWinTurns;
            hintKeys = new string[ScriptedHintCount + 6];
            for (int t = 0; t < ScriptedHintCount; t++)
                hintKeys[t] = tuning.TurnHintKey(t);
            hintKeys[(int)S00TutorialHint.FallbackHeavy] = tuning.FallbackHeavyHintKey;
            hintKeys[(int)S00TutorialHint.FallbackSway] = tuning.FallbackSwayHintKey;
            hintKeys[(int)S00TutorialHint.FallbackOpenAndThrust] = tuning.FallbackOpenAndThrustHintKey;
            hintKeys[(int)S00TutorialHint.FallbackOpen] = tuning.FallbackOpenHintKey;
            hintKeys[(int)S00TutorialHint.FallbackThrust] = tuning.FallbackThrustHintKey;
            hintKeys[(int)S00TutorialHint.FallbackQuiet] = tuning.FallbackQuietHintKey;
            shenLiTurn4ShoutKey = tuning.ShenLiTurn4ShoutKey;
        }

        public int HeroMaxHp => heroMaxHp;
        public int ScriptLength => script.Length;
        public int LoopLength => loopLength;
        public int TargetWinTurns => targetWinTurns;
        public string ShenLiTurn4ShoutKey => shenLiTurn4ShoutKey;
        public int EnemyMaxHp(int enemyIndex) => enemyMaxHp[enemyIndex];

        public S00TutorialState Initial => new S00TutorialState(0, heroMaxHp, enemyMaxHp[0], enemyMaxHp[1], enemyMaxHp[2], 0, 0);

        public int UnlockTurn(S00TutorialActionKind kind)
        {
            switch (kind)
            {
                case S00TutorialActionKind.Attack: return attackUnlockTurn;
                case S00TutorialActionKind.Shield: return shieldUnlockTurn;
                case S00TutorialActionKind.Steady: return steadyUnlockTurn;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>Script row used on a 0-based turn; past the script the last <see cref="LoopLength"/> rows repeat.</summary>
        public int RowIndex(int turn)
        {
            if (turn < 0)
                throw new ArgumentOutOfRangeException(nameof(turn));
            if (turn < script.Length)
                return turn;
            return script.Length - loopLength + (turn - script.Length) % loopLength;
        }

        /// <summary>Turn index folded onto the loop phase, so the state space is finite.</summary>
        public int FoldTurn(int turn)
        {
            if (turn < script.Length)
                return turn;
            return script.Length + (turn - script.Length) % loopLength;
        }

        public S00TutorialState Fold(in S00TutorialState state)
        {
            int folded = FoldTurn(state.Turn);
            return folded == state.Turn ? state : state.WithTurn(folded);
        }

        public S00TutorialIntentRow ScriptRowForTurn(int turn) => script[RowIndex(turn)];

        public int IntentDamage(S00TutorialIntent intent)
        {
            switch (intent)
            {
                case S00TutorialIntent.None: return 0;
                case S00TutorialIntent.Advance: return advanceDamage;
                case S00TutorialIntent.Thrust: return thrustDamage;
                case S00TutorialIntent.Brace: return braceDamage;
                case S00TutorialIntent.Heavy: return heavyDamage;
                case S00TutorialIntent.Sway: return swayDamage;
                default: throw new ArgumentOutOfRangeException(nameof(intent));
            }
        }

        /// <summary>
        /// The single source of every enemy's intent this turn, used by the
        /// HUD preview, <see cref="PreviewDamage(in S00TutorialState, S00TutorialAction)"/>
        /// and <see cref="Step"/> alike.
        /// </summary>
        public S00TutorialIntentRow ResolveIntents(in S00TutorialState state)
        {
            S00TutorialIntentRow row = script[RowIndex(state.Turn)];
            return new S00TutorialIntentRow(
                ResolveIntent(state, row, 0),
                ResolveIntent(state, row, 1),
                ResolveIntent(state, row, 2));
        }

        private static S00TutorialIntent ResolveIntent(in S00TutorialState state, S00TutorialIntentRow row, int enemyIndex)
        {
            if (!state.IsEnemyAlive(enemyIndex))
                return S00TutorialIntent.None;
            if (state.IsOffBalance(enemyIndex))
                return S00TutorialIntent.Advance;
            S00TutorialIntent scripted = row[enemyIndex];
            if (scripted == S00TutorialIntent.Heavy && !state.IsCharged(enemyIndex))
                return S00TutorialIntent.Thrust;
            return scripted;
        }

        public bool IsTerminal(in S00TutorialState state) => state.IsHeroDown || state.AllEnemiesDown;

        public bool IsLegal(in S00TutorialState state, S00TutorialAction action)
        {
            if (IsTerminal(state))
                return false;
            switch (action.Kind)
            {
                case S00TutorialActionKind.Attack:
                    return state.Turn >= attackUnlockTurn
                        && action.Target >= 0 && action.Target < S00TutorialState.EnemyCount
                        && state.IsEnemyAlive(action.Target);
                case S00TutorialActionKind.Shield:
                    return action.Target == -1 && state.Turn >= shieldUnlockTurn;
                case S00TutorialActionKind.Steady:
                    return action.Target == -1 && state.Turn >= steadyUnlockTurn
                        && ResolveIntents(state).Contains(S00TutorialIntent.Sway);
                default:
                    return false;
            }
        }

        /// <summary>Legal actions in simulator order: attacks on live enemies 0..2, then shield, then steady.</summary>
        public IReadOnlyList<S00TutorialAction> LegalActions(in S00TutorialState state)
        {
            var actions = new List<S00TutorialAction>(5);
            if (IsTerminal(state))
                return actions;
            for (int i = 0; i < S00TutorialState.EnemyCount; i++)
            {
                S00TutorialAction attack = S00TutorialAction.Attack(i);
                if (IsLegal(state, attack))
                    actions.Add(attack);
            }
            if (IsLegal(state, S00TutorialAction.Shield))
                actions.Add(S00TutorialAction.Shield);
            if (IsLegal(state, S00TutorialAction.Steady))
                actions.Add(S00TutorialAction.Steady);
            return actions;
        }

        /// <summary>
        /// Damage one enemy with the given resolved intent deals to a hero who
        /// chose <paramref name="kind"/>, and whether that hit leaves it off balance.
        /// </summary>
        public int IncomingDamage(S00TutorialIntent intent, S00TutorialActionKind kind, out bool becomesOffBalance)
        {
            becomesOffBalance = false;
            if (intent == S00TutorialIntent.None)
                return 0;
            int damage = IntentDamage(intent);
            if ((intent == S00TutorialIntent.Thrust || intent == S00TutorialIntent.Heavy) && kind == S00TutorialActionKind.Shield)
            {
                damage = Math.Max(0, damage - shieldReduction);
                becomesOffBalance = true;
            }
            if (intent == S00TutorialIntent.Sway && kind == S00TutorialActionKind.Steady)
            {
                damage = 0;
                becomesOffBalance = true;
            }
            return damage;
        }

        /// <summary>
        /// Total damage the hero would take this turn for an exact action,
        /// through the same resolution as <see cref="Step"/>. An attack that
        /// downs its target removes that enemy's hit; a winning attack previews
        /// 0. Unlike Step, the preview keeps summing past a fatal hit, so for a
        /// lethal action it is at least the hero's current HP.
        /// </summary>
        public int PreviewDamage(in S00TutorialState state, S00TutorialAction action)
        {
            if (!IsLegal(state, action))
                throw new ArgumentException($"Illegal action {action} at {state}", nameof(action));
            return Resolve(state, action.Kind, action.Target, stopAtDefeat: false, events: null).IncomingDamage;
        }

        /// <summary>
        /// Simulator preview by action kind (report.py preview_damage): the
        /// damage every live enemy would deal, assuming an attack downs no one.
        /// </summary>
        public int PreviewDamage(in S00TutorialState state, S00TutorialActionKind kind)
        {
            if (IsTerminal(state))
                return 0;
            return Resolve(state, kind, -1, stopAtDefeat: false, events: null).IncomingDamage;
        }

        public S00TutorialStepResult Step(in S00TutorialState state, S00TutorialAction action)
        {
            if (!IsLegal(state, action))
                throw new ArgumentException($"Illegal action {action} at {state}", nameof(action));
            var events = new List<S00TutorialEnemyResolution>(S00TutorialState.EnemyCount);
            Resolution resolution = Resolve(state, action.Kind, action.Target, stopAtDefeat: true, events: events);
            return new S00TutorialStepResult(
                resolution.Outcome,
                state,
                resolution.Next,
                action,
                resolution.HeroDamageDealt,
                resolution.TargetWasOffBalance,
                resolution.TargetDefeated,
                events.AsReadOnly());
        }

        private readonly struct Resolution
        {
            public readonly S00TutorialOutcome Outcome;
            public readonly S00TutorialState Next;
            public readonly int IncomingDamage;
            public readonly int HeroDamageDealt;
            public readonly bool TargetWasOffBalance;
            public readonly bool TargetDefeated;

            public Resolution(S00TutorialOutcome outcome, S00TutorialState next, int incomingDamage, int heroDamageDealt, bool targetWasOffBalance, bool targetDefeated)
            {
                Outcome = outcome;
                Next = next;
                IncomingDamage = incomingDamage;
                HeroDamageDealt = heroDamageDealt;
                TargetWasOffBalance = targetWasOffBalance;
                TargetDefeated = targetDefeated;
            }
        }

        // The only place a turn is resolved. Step uses stopAtDefeat = true;
        // previews use false so they report the full incoming damage. A
        // target of -1 with Attack is the kind-level preview (nobody is hit).
        private Resolution Resolve(in S00TutorialState state, S00TutorialActionKind kind, int target, bool stopAtDefeat, List<S00TutorialEnemyResolution> events)
        {
            S00TutorialIntentRow intents = ResolveIntents(state);
            int hp0 = state.EnemyHp(0);
            int hp1 = state.EnemyHp(1);
            int hp2 = state.EnemyHp(2);
            int heroDamage = 0;
            bool targetWasOffBalance = false;
            bool targetDefeated = false;
            int nextTurn = state.Turn + 1;

            if (kind == S00TutorialActionKind.Attack && target >= 0)
            {
                targetWasOffBalance = state.IsOffBalance(target);
                heroDamage = heroAttack + (targetWasOffBalance ? offBalanceBonus : 0);
                if (target == 0) hp0 -= heroDamage;
                else if (target == 1) hp1 -= heroDamage;
                else hp2 -= heroDamage;
                int targetHp = target == 0 ? hp0 : target == 1 ? hp1 : hp2;
                targetDefeated = targetHp <= 0;
                if (hp0 <= 0 && hp1 <= 0 && hp2 <= 0)
                {
                    return new Resolution(
                        S00TutorialOutcome.Win,
                        new S00TutorialState(nextTurn, state.HeroHp, hp0, hp1, hp2, 0, 0),
                        0, heroDamage, targetWasOffBalance, targetDefeated);
                }
            }

            int hero = state.HeroHp;
            int incoming = 0;
            int nextOffBalance = 0;
            int nextCharged = 0;
            for (int i = 0; i < S00TutorialState.EnemyCount; i++)
            {
                int hp = i == 0 ? hp0 : i == 1 ? hp1 : hp2;
                if (hp <= 0)
                    continue;
                S00TutorialIntent intent = intents[i];
                int damage = IncomingDamage(intent, kind, out bool becomesOffBalance);
                bool becomesCharged = intent == S00TutorialIntent.Brace;
                if (becomesOffBalance)
                    nextOffBalance |= 1 << i;
                if (becomesCharged)
                    nextCharged |= 1 << i;
                hero -= damage;
                incoming += damage;
                events?.Add(new S00TutorialEnemyResolution(i, intent, damage, becomesOffBalance, becomesCharged));
                if (hero <= 0 && stopAtDefeat)
                {
                    return new Resolution(
                        S00TutorialOutcome.Defeat,
                        new S00TutorialState(nextTurn, hero, hp0, hp1, hp2, nextOffBalance, nextCharged),
                        incoming, heroDamage, targetWasOffBalance, targetDefeated);
                }
            }

            return new Resolution(
                hero <= 0 ? S00TutorialOutcome.Defeat : S00TutorialOutcome.Continue,
                new S00TutorialState(nextTurn, hero, hp0, hp1, hp2, nextOffBalance, nextCharged),
                incoming, heroDamage, targetWasOffBalance, targetDefeated);
        }

        /// <summary>
        /// Hint shown at a turn start (report.py hint_for). The authored line
        /// for T1..T7 is used only while it still describes the live intents;
        /// otherwise the first matching fallback wins: heavy, sway, open and
        /// thrust, open, thrust, quiet.
        /// </summary>
        public S00TutorialHint HintIdFor(in S00TutorialState state)
        {
            S00TutorialIntentRow intents = ResolveIntents(state);
            int kinds = 0;
            for (int i = 0; i < S00TutorialState.EnemyCount; i++)
            {
                if (intents[i] != S00TutorialIntent.None)
                    kinds |= KindBit(intents[i]);
            }
            int alive = 0;
            int opened = 0;
            for (int i = 0; i < S00TutorialState.EnemyCount; i++)
            {
                if (!state.IsEnemyAlive(i))
                    continue;
                alive++;
                if (state.IsOffBalance(i))
                    opened++;
            }

            int advance = KindBit(S00TutorialIntent.Advance);
            int thrust = KindBit(S00TutorialIntent.Thrust);
            int brace = KindBit(S00TutorialIntent.Brace);
            int heavy = KindBit(S00TutorialIntent.Heavy);
            int sway = KindBit(S00TutorialIntent.Sway);

            if (state.Turn < ScriptedHintCount)
            {
                bool scriptedOk;
                switch (state.Turn)
                {
                    case 0: scriptedOk = true; break;
                    case 1: scriptedOk = kinds == (thrust | advance); break;
                    case 2: scriptedOk = opened > 0 && (kinds & ~advance) == 0; break;
                    case 3: scriptedOk = (kinds & sway) != 0 && (kinds & ~(sway | advance)) == 0; break;
                    case 4: scriptedOk = alive == 2 && opened == 1 && kinds == (advance | brace); break;
                    case 5: scriptedOk = (kinds & heavy) != 0; break;
                    case 6: scriptedOk = alive == 1 && opened == 1; break;
                    default: scriptedOk = false; break;
                }
                if (scriptedOk)
                    return (S00TutorialHint)state.Turn;
            }

            if ((kinds & heavy) != 0)
                return S00TutorialHint.FallbackHeavy;
            if ((kinds & sway) != 0)
                return S00TutorialHint.FallbackSway;
            if (opened > 0 && (kinds & thrust) != 0)
                return S00TutorialHint.FallbackOpenAndThrust;
            if (opened > 0)
                return S00TutorialHint.FallbackOpen;
            if ((kinds & thrust) != 0)
                return S00TutorialHint.FallbackThrust;
            return S00TutorialHint.FallbackQuiet;
        }

        /// <summary>Localization key of the hint shown at this turn start.</summary>
        public string HintFor(in S00TutorialState state) => HintKey(HintIdFor(state));

        public string HintKey(S00TutorialHint hint) => hintKeys[(int)hint];

        private static int KindBit(S00TutorialIntent intent) => 1 << (int)intent;
    }
}
