using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Every number of the S00 bridgehead solo tutorial battle, plus the
    /// localization keys of its hints. Rules read it through
    /// <see cref="S00BridgeheadTutorialRules"/>; text lives in localization.
    /// The defaults are the 2026-12-26 retune of the simulator's FINAL design
    /// (report.py): a plain blow does 2 and a reeling spearman still drops in
    /// one, the shield takes 5 off a thrust (the heavy one still lands 1), and
    /// an unsteadied sway costs 6 instead of killing outright, so taking it to
    /// land a blow is a choice.
    /// </summary>
    [CreateAssetMenu(menuName = "RPG/Story/S00 Bridgehead Tutorial Tuning", fileName = "S00BridgeheadTutorialTuning")]
    public sealed class S00BridgeheadTutorialTuning : ScriptableObject
    {
        public const string ResourcePath = "Story/S00BridgeheadTutorialTuning";

        private const S00TutorialIntent A = S00TutorialIntent.Advance;
        private const S00TutorialIntent T = S00TutorialIntent.Thrust;
        private const S00TutorialIntent C = S00TutorialIntent.Brace;
        private const S00TutorialIntent H = S00TutorialIntent.Heavy;
        private const S00TutorialIntent S = S00TutorialIntent.Sway;

        public const int DefaultHeroHp = 10;
        public const int DefaultEnemyHp = 7;
        public const int DefaultHeroAttack = 2;
        public const int DefaultOffBalanceBonus = 5;
        public const int DefaultShieldReduction = 5;
        public const int DefaultAdvanceDamage = 0;
        public const int DefaultThrustDamage = 2;
        public const int DefaultBraceDamage = 0;
        public const int DefaultHeavyDamage = 6;
        public const int DefaultSwayDamage = 6;
        public const int DefaultLoopLength = 1;
        public const int DefaultAttackUnlockTurn = 0;
        public const int DefaultShieldUnlockTurn = 1;
        public const int DefaultSteadyUnlockTurn = 3;
        public const int DefaultTargetWinTurns = 7;

        /// <summary>T1..T8, columns enemy 0, 1, 2: AAA, TAA, AAA, ASA, TAC, AAH, AAA, TTT.</summary>
        private static S00TutorialIntentRow[] DefaultScript()
        {
            return new[]
            {
                new S00TutorialIntentRow(A, A, A), // T1 attack unlocks
                new S00TutorialIntentRow(T, A, A), // T2 shield unlocks
                new S00TutorialIntentRow(A, A, A), // T3 practice: hit the off-balance one
                new S00TutorialIntentRow(A, S, A), // T4 steady unlocks
                new S00TutorialIntentRow(T, A, C), // T5 test
                new S00TutorialIntentRow(A, A, H), // T6 test
                new S00TutorialIntentRow(A, A, A), // T7 test (finish)
                new S00TutorialIntentRow(T, T, T), // T8 onward loops: every live, steady enemy thrusts
            };
        }

        private static string[] DefaultTurnHintKeys()
        {
            return new[]
            {
                "s00.tutorial.hint.t1",
                "s00.tutorial.hint.t2",
                "s00.tutorial.hint.t3",
                "s00.tutorial.hint.t4",
                "s00.tutorial.hint.t5",
                "s00.tutorial.hint.t6",
                "s00.tutorial.hint.t7",
            };
        }

        public const string DefaultFallbackHeavyHintKey = "s00.tutorial.hint.fallback.heavy";
        public const string DefaultFallbackSwayHintKey = "s00.tutorial.hint.fallback.sway";
        public const string DefaultFallbackOpenAndThrustHintKey = "s00.tutorial.hint.fallback.open_and_thrust";
        public const string DefaultFallbackOpenHintKey = "s00.tutorial.hint.fallback.open";
        public const string DefaultFallbackThrustHintKey = "s00.tutorial.hint.fallback.thrust";
        public const string DefaultFallbackQuietHintKey = "s00.tutorial.hint.fallback.quiet";
        public const string DefaultShenLiTurn4ShoutKey = "s00.tutorial.shout.shen_li_t4";

        [SerializeField, Min(1)] private int heroHp = DefaultHeroHp;
        [SerializeField] private int[] enemyHp = { DefaultEnemyHp, DefaultEnemyHp, DefaultEnemyHp };
        [SerializeField, Min(1)] private int heroAttack = DefaultHeroAttack;
        [SerializeField, Min(0)] private int offBalanceBonus = DefaultOffBalanceBonus;
        [SerializeField, Min(0)] private int shieldReduction = DefaultShieldReduction;
        [SerializeField, Min(0)] private int advanceDamage = DefaultAdvanceDamage;
        [SerializeField, Min(0)] private int thrustDamage = DefaultThrustDamage;
        [SerializeField, Min(0)] private int braceDamage = DefaultBraceDamage;
        [SerializeField, Min(0)] private int heavyDamage = DefaultHeavyDamage;
        [SerializeField, Min(0)] private int swayDamage = DefaultSwayDamage;
        [SerializeField] private S00TutorialIntentRow[] script = DefaultScript();
        [SerializeField, Min(1)] private int loopLength = DefaultLoopLength;
        [SerializeField, Min(0)] private int attackUnlockTurn = DefaultAttackUnlockTurn;
        [SerializeField, Min(0)] private int shieldUnlockTurn = DefaultShieldUnlockTurn;
        [SerializeField, Min(0)] private int steadyUnlockTurn = DefaultSteadyUnlockTurn;
        [SerializeField, Min(1)] private int targetWinTurns = DefaultTargetWinTurns;
        [SerializeField] private string[] turnHintKeys = DefaultTurnHintKeys();
        [SerializeField] private string fallbackHeavyHintKey = DefaultFallbackHeavyHintKey;
        [SerializeField] private string fallbackSwayHintKey = DefaultFallbackSwayHintKey;
        [SerializeField] private string fallbackOpenAndThrustHintKey = DefaultFallbackOpenAndThrustHintKey;
        [SerializeField] private string fallbackOpenHintKey = DefaultFallbackOpenHintKey;
        [SerializeField] private string fallbackThrustHintKey = DefaultFallbackThrustHintKey;
        [SerializeField] private string fallbackQuietHintKey = DefaultFallbackQuietHintKey;
        [SerializeField] private string shenLiTurn4ShoutKey = DefaultShenLiTurn4ShoutKey;

        private static S00BridgeheadTutorialTuning cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            cached = null;
        }

        /// <summary>Loads the shipped asset from Resources; throws when it is missing or invalid.</summary>
        public static S00BridgeheadTutorialTuning Load()
        {
            if (cached == null)
                cached = Resources.Load<S00BridgeheadTutorialTuning>(ResourcePath);
            if (cached == null)
                throw new InvalidOperationException("Missing Assets/Game/Resources/" + ResourcePath + ".asset");
            if (!cached.Validate(out string error))
                throw new InvalidOperationException("Invalid " + ResourcePath + ": " + error);
            return cached;
        }

        /// <summary>
        /// A transient instance holding the FINAL defaults, independent of
        /// asset import. The caller owns it (DestroyImmediate in edit mode).
        /// </summary>
        public static S00BridgeheadTutorialTuning CreateDefault()
        {
            var tuning = CreateInstance<S00BridgeheadTutorialTuning>();
            tuning.hideFlags = HideFlags.DontSave;
            tuning.ApplyDefaults();
            return tuning;
        }

        public void ApplyDefaults()
        {
            heroHp = DefaultHeroHp;
            enemyHp = new[] { DefaultEnemyHp, DefaultEnemyHp, DefaultEnemyHp };
            heroAttack = DefaultHeroAttack;
            offBalanceBonus = DefaultOffBalanceBonus;
            shieldReduction = DefaultShieldReduction;
            advanceDamage = DefaultAdvanceDamage;
            thrustDamage = DefaultThrustDamage;
            braceDamage = DefaultBraceDamage;
            heavyDamage = DefaultHeavyDamage;
            swayDamage = DefaultSwayDamage;
            script = DefaultScript();
            loopLength = DefaultLoopLength;
            attackUnlockTurn = DefaultAttackUnlockTurn;
            shieldUnlockTurn = DefaultShieldUnlockTurn;
            steadyUnlockTurn = DefaultSteadyUnlockTurn;
            targetWinTurns = DefaultTargetWinTurns;
            turnHintKeys = DefaultTurnHintKeys();
            fallbackHeavyHintKey = DefaultFallbackHeavyHintKey;
            fallbackSwayHintKey = DefaultFallbackSwayHintKey;
            fallbackOpenAndThrustHintKey = DefaultFallbackOpenAndThrustHintKey;
            fallbackOpenHintKey = DefaultFallbackOpenHintKey;
            fallbackThrustHintKey = DefaultFallbackThrustHintKey;
            fallbackQuietHintKey = DefaultFallbackQuietHintKey;
            shenLiTurn4ShoutKey = DefaultShenLiTurn4ShoutKey;
        }

        private void Reset() => ApplyDefaults();

        public bool Validate(out string error)
        {
            if (heroHp < 1) { error = "heroHp must be at least 1"; return false; }
            if (enemyHp == null || enemyHp.Length != S00TutorialState.EnemyCount)
            {
                error = $"enemyHp must list exactly {S00TutorialState.EnemyCount} enemies";
                return false;
            }
            for (int i = 0; i < enemyHp.Length; i++)
            {
                if (enemyHp[i] < 1) { error = $"enemyHp[{i}] must be at least 1"; return false; }
            }
            if (heroAttack < 1) { error = "heroAttack must be at least 1"; return false; }
            if (offBalanceBonus < 0) { error = "offBalanceBonus must not be negative"; return false; }
            if (shieldReduction < 0) { error = "shieldReduction must not be negative"; return false; }
            if (advanceDamage < 0 || thrustDamage < 0 || braceDamage < 0 || heavyDamage < 0 || swayDamage < 0)
            {
                error = "intent damage must not be negative";
                return false;
            }
            if (script == null || script.Length == 0) { error = "script must have at least one row"; return false; }
            for (int t = 0; t < script.Length; t++)
            {
                for (int i = 0; i < S00TutorialState.EnemyCount; i++)
                {
                    S00TutorialIntent intent = script[t][i];
                    if (intent < S00TutorialIntent.Advance || intent > S00TutorialIntent.Sway)
                    {
                        error = $"script row T{t + 1} enemy {i} has no valid intent ({intent})";
                        return false;
                    }
                }
            }
            if (loopLength < 1 || loopLength > script.Length)
            {
                error = "loopLength must be between 1 and the script length";
                return false;
            }
            // Attack is always legal while an enemy stands, so unlocking it on
            // the first turn guarantees every live turn has a legal action.
            if (attackUnlockTurn != 0) { error = "attackUnlockTurn must be 0"; return false; }
            if (shieldUnlockTurn < 0 || steadyUnlockTurn < 0) { error = "unlock turns must not be negative"; return false; }
            if (targetWinTurns < 1) { error = "targetWinTurns must be at least 1"; return false; }
            if (turnHintKeys == null || turnHintKeys.Length != S00BridgeheadTutorialRules.ScriptedHintCount)
            {
                error = $"turnHintKeys must list exactly {S00BridgeheadTutorialRules.ScriptedHintCount} keys";
                return false;
            }
            for (int t = 0; t < turnHintKeys.Length; t++)
            {
                if (string.IsNullOrWhiteSpace(turnHintKeys[t])) { error = $"turnHintKeys[{t}] is empty"; return false; }
            }
            if (string.IsNullOrWhiteSpace(fallbackHeavyHintKey)
                || string.IsNullOrWhiteSpace(fallbackSwayHintKey)
                || string.IsNullOrWhiteSpace(fallbackOpenAndThrustHintKey)
                || string.IsNullOrWhiteSpace(fallbackOpenHintKey)
                || string.IsNullOrWhiteSpace(fallbackThrustHintKey)
                || string.IsNullOrWhiteSpace(fallbackQuietHintKey))
            {
                error = "every fallback hint key must be set";
                return false;
            }
            if (string.IsNullOrWhiteSpace(shenLiTurn4ShoutKey)) { error = "shenLiTurn4ShoutKey is empty"; return false; }
            error = null;
            return true;
        }

        public int HeroHp => heroHp;
        public int EnemyHp(int enemyIndex) => enemyHp[enemyIndex];
        public int HeroAttack => heroAttack;
        public int OffBalanceBonus => offBalanceBonus;
        public int ShieldReduction => shieldReduction;
        public int AdvanceDamage => advanceDamage;
        public int ThrustDamage => thrustDamage;
        public int BraceDamage => braceDamage;
        public int HeavyDamage => heavyDamage;
        public int SwayDamage => swayDamage;
        public int ScriptLength => script == null ? 0 : script.Length;
        public S00TutorialIntentRow ScriptRow(int turn) => script[turn];
        public int LoopLength => loopLength;
        public int AttackUnlockTurn => attackUnlockTurn;
        public int ShieldUnlockTurn => shieldUnlockTurn;
        public int SteadyUnlockTurn => steadyUnlockTurn;
        public int TargetWinTurns => targetWinTurns;
        public int TurnHintKeyCount => turnHintKeys == null ? 0 : turnHintKeys.Length;
        public string TurnHintKey(int turn) => turnHintKeys[turn];
        public string FallbackHeavyHintKey => fallbackHeavyHintKey;
        public string FallbackSwayHintKey => fallbackSwayHintKey;
        public string FallbackOpenAndThrustHintKey => fallbackOpenAndThrustHintKey;
        public string FallbackOpenHintKey => fallbackOpenHintKey;
        public string FallbackThrustHintKey => fallbackThrustHintKey;
        public string FallbackQuietHintKey => fallbackQuietHintKey;
        public string ShenLiTurn4ShoutKey => shenLiTurn4ShoutKey;
    }
}
