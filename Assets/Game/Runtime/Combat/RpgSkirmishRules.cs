using System;
using System.Collections.Generic;

namespace Rpg.Runtime
{
    /// <summary>The second thing a skirmish ally can do besides striking.</summary>
    public enum RpgSkirmishSpecial
    {
        None = 0,
        /// <summary>Take the hits aimed at one other ally this round, halved (rounded down).</summary>
        Cover = 1,
        /// <summary>Every hit on the party this round lands one point lighter.</summary>
        CountOff = 2,
        /// <summary>One opponent's action this round misses. Not two rounds in a row.</summary>
        CallOut = 3
    }

    public enum RpgSkirmishCommandKind
    {
        Strike = 0,
        Special = 1
    }

    /// <summary>One ally command. Target is an enemy index for Strike and
    /// CallOut, an ally index for Cover, and ignored for CountOff.</summary>
    public readonly struct RpgSkirmishCommand : IEquatable<RpgSkirmishCommand>
    {
        public RpgSkirmishCommand(RpgSkirmishCommandKind kind, int target)
        {
            Kind = kind;
            Target = target;
        }

        public RpgSkirmishCommandKind Kind { get; }
        public int Target { get; }

        public static RpgSkirmishCommand Strike(int enemy) =>
            new RpgSkirmishCommand(RpgSkirmishCommandKind.Strike, enemy);

        public static RpgSkirmishCommand Special(int target = -1) =>
            new RpgSkirmishCommand(RpgSkirmishCommandKind.Special, target);

        public bool Equals(RpgSkirmishCommand other) => Kind == other.Kind && Target == other.Target;
        public override bool Equals(object obj) => obj is RpgSkirmishCommand other && Equals(other);
        public override int GetHashCode() => ((int)Kind * 397) ^ Target;
        public override string ToString() => Kind + "(" + Target + ")";
    }

    public enum RpgSkirmishBeatKind
    {
        /// <summary>Does not hit this round; the next beat is the heavy one.</summary>
        Rally = 0,
        Hit = 1
    }

    /// <summary>One telegraphed opponent action. Opponents repeat their beats in order.</summary>
    public readonly struct RpgSkirmishBeat
    {
        public RpgSkirmishBeat(RpgSkirmishBeatKind kind, int target, int damage)
        {
            Kind = kind;
            Target = target;
            Damage = damage;
        }

        public RpgSkirmishBeatKind Kind { get; }
        /// <summary>Ally index for a hit; -1 for a rally.</summary>
        public int Target { get; }
        public int Damage { get; }

        public static RpgSkirmishBeat Rally() => new RpgSkirmishBeat(RpgSkirmishBeatKind.Rally, -1, 0);
        public static RpgSkirmishBeat Hit(int ally, int damage) =>
            new RpgSkirmishBeat(RpgSkirmishBeatKind.Hit, ally, damage);
    }

    public sealed class RpgSkirmishAlly
    {
        public RpgSkirmishAlly(string nameKey, int maxHp, int strike, RpgSkirmishSpecial special)
        {
            if (string.IsNullOrEmpty(nameKey)) throw new ArgumentNullException(nameof(nameKey));
            if (maxHp <= 0 || strike <= 0) throw new ArgumentOutOfRangeException(nameof(maxHp));
            NameKey = nameKey;
            MaxHp = maxHp;
            StrikeDamage = strike;
            Special = special;
        }

        public string NameKey { get; }
        public int MaxHp { get; }
        public int StrikeDamage { get; }
        public RpgSkirmishSpecial Special { get; }
    }

    public sealed class RpgSkirmishEnemy
    {
        public RpgSkirmishEnemy(string nameKey, int maxHp, params RpgSkirmishBeat[] beats)
        {
            if (string.IsNullOrEmpty(nameKey)) throw new ArgumentNullException(nameof(nameKey));
            if (maxHp <= 0) throw new ArgumentOutOfRangeException(nameof(maxHp));
            if (beats == null || beats.Length == 0) throw new ArgumentException("An opponent needs beats.", nameof(beats));
            NameKey = nameKey;
            MaxHp = maxHp;
            Beats = Array.AsReadOnly((RpgSkirmishBeat[])beats.Clone());
        }

        public string NameKey { get; }
        public int MaxHp { get; }
        public IReadOnlyList<RpgSkirmishBeat> Beats { get; }
    }

    /// <summary>Turn-start numbers of a skirmish. ORK holds the same HP; this is
    /// the rules' mirror and the retry snapshot, never a second authority.</summary>
    public sealed class RpgSkirmishState : IEquatable<RpgSkirmishState>
    {
        private readonly int[] allyHp;
        private readonly int[] enemyHp;
        private readonly int[] specialUsedRound;

        public RpgSkirmishState(int round, int[] allyHp, int[] enemyHp, int[] specialUsedRound)
        {
            Round = round;
            this.allyHp = (int[])allyHp.Clone();
            this.enemyHp = (int[])enemyHp.Clone();
            this.specialUsedRound = (int[])specialUsedRound.Clone();
        }

        /// <summary>0-based round.</summary>
        public int Round { get; }
        public int AllyCount => allyHp.Length;
        public int EnemyCount => enemyHp.Length;
        public int AllyHp(int index) => allyHp[index];
        public int EnemyHp(int index) => enemyHp[index];
        public bool IsAllyUp(int index) => allyHp[index] > 0;
        public bool IsEnemyUp(int index) => enemyHp[index] > 0;
        /// <summary>Round in which this ally last used their special, or -2.</summary>
        public int SpecialUsedRound(int index) => specialUsedRound[index];

        internal int[] CopyAllyHp() => (int[])allyHp.Clone();
        internal int[] CopyEnemyHp() => (int[])enemyHp.Clone();
        internal int[] CopySpecialUsed() => (int[])specialUsedRound.Clone();

        public bool Equals(RpgSkirmishState other)
        {
            if (other == null || other.Round != Round) return false;
            return Same(allyHp, other.allyHp) && Same(enemyHp, other.enemyHp);
        }

        private static bool Same(int[] a, int[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as RpgSkirmishState);
        public override int GetHashCode() => Round;

        public override string ToString() =>
            "R" + (Round + 1) + " allies[" + string.Join(",", allyHp) + "] enemies[" + string.Join(",", enemyHp) + "]";
    }

    public enum RpgSkirmishEventKind
    {
        Strike = 0,
        /// <summary>The strike's target had already been driven back this round.</summary>
        StrikeWasted = 1,
        Special = 2,
        Rally = 3,
        Hit = 4,
        /// <summary>The hit was called out and missed, or its target was already down.</summary>
        HitMissed = 5,
        /// <summary>The rest of the opponents stand down after the leader is driven back.</summary>
        StandDown = 6
    }

    /// <summary>One line of a round, in the order the rules resolve it.</summary>
    public readonly struct RpgSkirmishEvent
    {
        public RpgSkirmishEvent(RpgSkirmishEventKind kind, bool byAlly, int actor, int target,
            int amount, bool covered = false, bool screened = false)
        {
            Kind = kind;
            ByAlly = byAlly;
            Actor = actor;
            Target = target;
            Amount = amount;
            Covered = covered;
            Screened = screened;
        }

        public RpgSkirmishEventKind Kind { get; }
        public bool ByAlly { get; }
        public int Actor { get; }
        /// <summary>Who actually took the result (an enemy for an ally's strike, an ally for a hit).</summary>
        public int Target { get; }
        public int Amount { get; }
        /// <summary>A hit that was taken by the covering ally.</summary>
        public bool Covered { get; }
        /// <summary>A strike on the screened leader that was halved.</summary>
        public bool Screened { get; }
    }

    public enum RpgSkirmishOutcome
    {
        Ongoing = 0,
        Won = 1,
        Lost = 2
    }

    public sealed class RpgSkirmishStep
    {
        public RpgSkirmishStep(RpgSkirmishState previous, RpgSkirmishState next,
            IReadOnlyList<RpgSkirmishEvent> events, RpgSkirmishOutcome outcome)
        {
            Previous = previous;
            Next = next;
            Events = events;
            Outcome = outcome;
        }

        public RpgSkirmishState Previous { get; }
        public RpgSkirmishState Next { get; }
        public IReadOnlyList<RpgSkirmishEvent> Events { get; }
        public RpgSkirmishOutcome Outcome { get; }

        /// <summary>HP the given ally lost this round.</summary>
        public int AllyLoss(int index) => Previous.AllyHp(index) - Next.AllyHp(index);

        /// <summary>HP the given enemy lost this round.</summary>
        public int EnemyLoss(int index) => Previous.EnemyHp(index) - Next.EnemyHp(index);
    }

    /// <summary>
    /// Deterministic, telegraphed party skirmish (docs/gameplay/STORY_ENCOUNTERS.md).
    /// Every opponent shows its beat before the party commits, and the
    /// numbers shown are the numbers dealt. Allies resolve first, in index
    /// order; then every opponent still standing. Holds no HP of its own:
    /// <see cref="RpgSkirmishOrkDirector"/> writes each step into ORK.
    /// </summary>
    public sealed class RpgSkirmishRules
    {
        public const int NeverUsed = -2;

        public RpgSkirmishRules(RpgSkirmishAlly[] allies, RpgSkirmishEnemy[] enemies, int leader)
        {
            if (allies == null || allies.Length < 1 || allies.Length > OrkPartyRoster.MaxPartySize)
                throw new ArgumentOutOfRangeException(nameof(allies));
            if (enemies == null || enemies.Length < 1 || enemies.Length > OrkPartyRoster.MaxEnemySize)
                throw new ArgumentOutOfRangeException(nameof(enemies));
            if (leader < -1 || leader >= enemies.Length)
                throw new ArgumentOutOfRangeException(nameof(leader));
            foreach (RpgSkirmishEnemy enemy in enemies)
                foreach (RpgSkirmishBeat beat in enemy.Beats)
                    if (beat.Kind == RpgSkirmishBeatKind.Hit &&
                        (beat.Target < 0 || beat.Target >= allies.Length || beat.Damage <= 0))
                        throw new ArgumentException("Every hit names an ally and positive damage.", nameof(enemies));
            Allies = Array.AsReadOnly((RpgSkirmishAlly[])allies.Clone());
            Enemies = Array.AsReadOnly((RpgSkirmishEnemy[])enemies.Clone());
            Leader = leader;
        }

        public IReadOnlyList<RpgSkirmishAlly> Allies { get; }
        public IReadOnlyList<RpgSkirmishEnemy> Enemies { get; }
        /// <summary>The screened opponent whose retreat ends the fight; -1 for none.</summary>
        public int Leader { get; }

        public RpgSkirmishState Initial()
        {
            var allyHp = new int[Allies.Count];
            var used = new int[Allies.Count];
            for (int i = 0; i < allyHp.Length; i++)
            {
                allyHp[i] = Allies[i].MaxHp;
                used[i] = NeverUsed;
            }
            var enemyHp = new int[Enemies.Count];
            for (int i = 0; i < enemyHp.Length; i++)
                enemyHp[i] = Enemies[i].MaxHp;
            return new RpgSkirmishState(0, allyHp, enemyHp, used);
        }

        /// <summary>The beat an opponent shows in this state's round.</summary>
        public RpgSkirmishBeat BeatFor(RpgSkirmishState state, int enemy)
        {
            IReadOnlyList<RpgSkirmishBeat> beats = Enemies[enemy].Beats;
            return beats[state.Round % beats.Count];
        }

        /// <summary>True while the leader stands behind at least one other opponent.</summary>
        public bool IsLeaderScreened(RpgSkirmishState state) => IsScreened(state.CopyEnemyHp());

        private bool IsScreened(int[] enemyHp)
        {
            if (Leader < 0 || enemyHp[Leader] <= 0) return false;
            for (int i = 0; i < enemyHp.Length; i++)
                if (i != Leader && enemyHp[i] > 0) return true;
            return false;
        }

        public bool CanUseSpecial(RpgSkirmishState state, int ally) =>
            Allies[ally].Special != RpgSkirmishSpecial.None &&
            (Allies[ally].Special != RpgSkirmishSpecial.CallOut ||
             state.SpecialUsedRound(ally) != state.Round - 1);

        public bool IsLegal(RpgSkirmishState state, int ally, RpgSkirmishCommand command)
        {
            if (state == null || ally < 0 || ally >= Allies.Count || !state.IsAllyUp(ally))
                return false;
            if (command.Kind == RpgSkirmishCommandKind.Strike)
                return command.Target >= 0 && command.Target < Enemies.Count && state.IsEnemyUp(command.Target);
            if (command.Kind != RpgSkirmishCommandKind.Special || !CanUseSpecial(state, ally))
                return false;
            switch (Allies[ally].Special)
            {
                case RpgSkirmishSpecial.Cover:
                    return command.Target >= 0 && command.Target < Allies.Count &&
                        command.Target != ally && state.IsAllyUp(command.Target);
                case RpgSkirmishSpecial.CallOut:
                    return command.Target >= 0 && command.Target < Enemies.Count && state.IsEnemyUp(command.Target);
                case RpgSkirmishSpecial.CountOff:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Damage a strike would deal on this state (the preview).</summary>
        public int StrikePreview(RpgSkirmishState state, int ally, int enemy)
        {
            int damage = Allies[ally].StrikeDamage;
            return enemy == Leader && IsLeaderScreened(state) ? damage / 2 : damage;
        }

        public RpgSkirmishOutcome OutcomeOf(RpgSkirmishState state)
        {
            bool allyUp = false;
            for (int i = 0; i < state.AllyCount; i++)
                allyUp |= state.IsAllyUp(i);
            if (!allyUp) return RpgSkirmishOutcome.Lost;
            if (Leader >= 0 && !state.IsEnemyUp(Leader)) return RpgSkirmishOutcome.Won;
            for (int i = 0; i < state.EnemyCount; i++)
                if (state.IsEnemyUp(i)) return RpgSkirmishOutcome.Ongoing;
            return RpgSkirmishOutcome.Won;
        }

        /// <summary>
        /// Resolves one round. <paramref name="commands"/> has one entry per
        /// ally; a down ally's entry is ignored, and an illegal command for a
        /// standing ally throws.
        /// </summary>
        public RpgSkirmishStep Step(RpgSkirmishState state, IReadOnlyList<RpgSkirmishCommand> commands)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (commands == null || commands.Count != Allies.Count)
                throw new ArgumentException("One command per ally.", nameof(commands));
            if (OutcomeOf(state) != RpgSkirmishOutcome.Ongoing)
                throw new InvalidOperationException("The skirmish is already over.");
            for (int i = 0; i < Allies.Count; i++)
                if (state.IsAllyUp(i) && !IsLegal(state, i, commands[i]))
                    throw new ArgumentException($"Ally {i} cannot {commands[i]} in {state}.", nameof(commands));

            int[] allyHp = state.CopyAllyHp();
            int[] enemyHp = state.CopyEnemyHp();
            int[] used = state.CopySpecialUsed();
            var events = new List<RpgSkirmishEvent>();
            int coverer = -1, covered = -1;
            bool countOff = false;
            var calledOut = new bool[Enemies.Count];

            // Allies, in order. Specials are declared before anyone swings.
            for (int i = 0; i < Allies.Count; i++)
            {
                if (allyHp[i] <= 0 || commands[i].Kind != RpgSkirmishCommandKind.Special) continue;
                used[i] = state.Round;
                switch (Allies[i].Special)
                {
                    case RpgSkirmishSpecial.Cover:
                        coverer = i;
                        covered = commands[i].Target;
                        break;
                    case RpgSkirmishSpecial.CountOff:
                        countOff = true;
                        break;
                    case RpgSkirmishSpecial.CallOut:
                        calledOut[commands[i].Target] = true;
                        break;
                }
                events.Add(new RpgSkirmishEvent(RpgSkirmishEventKind.Special, true, i, commands[i].Target, 0));
            }
            for (int i = 0; i < Allies.Count; i++)
            {
                if (allyHp[i] <= 0 || commands[i].Kind != RpgSkirmishCommandKind.Strike) continue;
                int target = commands[i].Target;
                if (enemyHp[target] <= 0)
                {
                    events.Add(new RpgSkirmishEvent(RpgSkirmishEventKind.StrikeWasted, true, i, target, 0));
                    continue;
                }
                bool screened = target == Leader && IsScreened(enemyHp);
                int damage = screened ? Allies[i].StrikeDamage / 2 : Allies[i].StrikeDamage;
                damage = Math.Min(damage, enemyHp[target]);
                enemyHp[target] -= damage;
                events.Add(new RpgSkirmishEvent(RpgSkirmishEventKind.Strike, true, i, target, damage,
                    screened: screened));
            }

            if (Leader >= 0 && enemyHp[Leader] <= 0)
            {
                // The leader is driven back and the rest stand down.
                for (int e = 0; e < enemyHp.Length; e++)
                    if (enemyHp[e] > 0)
                    {
                        events.Add(new RpgSkirmishEvent(RpgSkirmishEventKind.StandDown, false, e, e, enemyHp[e]));
                        enemyHp[e] = 0;
                    }
            }
            else
            {
                for (int e = 0; e < Enemies.Count; e++)
                {
                    if (state.EnemyHp(e) <= 0 || enemyHp[e] <= 0) continue;
                    RpgSkirmishBeat beat = BeatFor(state, e);
                    if (beat.Kind == RpgSkirmishBeatKind.Rally)
                    {
                        events.Add(new RpgSkirmishEvent(RpgSkirmishEventKind.Rally, false, e, -1, 0));
                        continue;
                    }
                    if (calledOut[e] || allyHp[beat.Target] <= 0)
                    {
                        events.Add(new RpgSkirmishEvent(RpgSkirmishEventKind.HitMissed, false, e, beat.Target, 0));
                        continue;
                    }
                    int victim = beat.Target;
                    int damage = beat.Damage;
                    bool wasCovered = false;
                    if (covered == victim && coverer >= 0 && allyHp[coverer] > 0)
                    {
                        victim = coverer;
                        damage /= 2;
                        wasCovered = true;
                    }
                    if (countOff)
                        damage = Math.Max(0, damage - 1);
                    damage = Math.Min(damage, allyHp[victim]);
                    allyHp[victim] -= damage;
                    events.Add(new RpgSkirmishEvent(RpgSkirmishEventKind.Hit, false, e, victim, damage, wasCovered));
                }
            }

            var next = new RpgSkirmishState(state.Round + 1, allyHp, enemyHp, used);
            return new RpgSkirmishStep(state, next, events.AsReadOnly(), OutcomeOf(next));
        }
    }
}
