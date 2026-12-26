using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Ports the hard checks of the S00 bridgehead tutorial simulator.
    /// Every expected count below is the number printed by
    /// `python3 tools/gameplay/s00_bridgehead_sim.py` for the tuning asset
    /// (2026-12-26 retune: plain blow 2, enemies 7, reeling bonus 5, the
    /// shield takes 5 off a thrust, sway 6).
    /// </summary>
    public sealed class S00BridgeheadTutorialRulesTests
    {
        private const int AttackBit = 1 << (int)S00TutorialActionKind.Attack;
        private const int ShieldBit = 1 << (int)S00TutorialActionKind.Shield;
        private const int SteadyBit = 1 << (int)S00TutorialActionKind.Steady;
        private const int AllKinds = AttackBit | ShieldBit | SteadyBit;

        private const S00TutorialIntent A = S00TutorialIntent.Advance;
        private const S00TutorialIntent T = S00TutorialIntent.Thrust;
        private const S00TutorialIntent C = S00TutorialIntent.Brace;
        private const S00TutorialIntent H = S00TutorialIntent.Heavy;
        private const S00TutorialIntent S = S00TutorialIntent.Sway;

        private static readonly S00TutorialAction[] OptimalLine =
        {
            S00TutorialAction.Attack(0),
            S00TutorialAction.Shield,
            S00TutorialAction.Attack(0),
            S00TutorialAction.Steady,
            S00TutorialAction.Attack(1),
            S00TutorialAction.Shield,
            S00TutorialAction.Attack(2),
        };

        [Test]
        public void IntentPreviewEqualsResolutionForEveryReachableState()
        {
            var rules = CreateDefaultRules();
            Dictionary<S00TutorialState, List<Edge>> graph = BuildGraph(rules, AllKinds);
            Assert.That(graph.Count, Is.EqualTo(2084), "report.py [5]: reachable turn-start states");
            Assert.That(graph.Values.Sum(edges => edges.Count), Is.EqualTo(7037), "simulator: legal (state, action) pairs");

            foreach (S00TutorialState state in graph.Keys)
            {
                S00TutorialIntentRow intents = rules.ResolveIntents(state);
                for (int i = 0; i < S00TutorialState.EnemyCount; i++)
                {
                    Assert.That(intents[i] == S00TutorialIntent.None, Is.EqualTo(!state.IsEnemyAlive(i)),
                        $"{state}: enemy {i} must have an intent exactly while alive");
                    if (state.IsEnemyAlive(i) && state.IsOffBalance(i))
                        Assert.That(intents[i], Is.EqualTo(A), $"{state}: off-balance enemy {i} must advance");
                }

                foreach (S00TutorialAction action in rules.LegalActions(state))
                {
                    string where = $"{state} action {action}";
                    int preview = rules.PreviewDamage(state, action);
                    int kindPreview = rules.PreviewDamage(state, action.Kind);
                    S00TutorialStepResult result = rules.Step(state, action);
                    Assert.That(result.Next.Turn, Is.EqualTo(state.Turn + 1), where);

                    int dealt = 0;
                    int lastIndex = -1;
                    foreach (S00TutorialEnemyResolution resolution in result.EnemyResolutions)
                    {
                        Assert.That(resolution.EnemyIndex, Is.GreaterThan(lastIndex), $"{where}: enemies act in index order");
                        lastIndex = resolution.EnemyIndex;
                        Assert.That(resolution.Intent, Is.EqualTo(intents[resolution.EnemyIndex]),
                            $"{where}: enemy {resolution.EnemyIndex} resolved a different intent than it previewed");
                        Assert.That(result.Next.IsEnemyAlive(resolution.EnemyIndex), Is.True,
                            $"{where}: enemy {resolution.EnemyIndex} acted although it was down");
                        Assert.That(result.Next.IsOffBalance(resolution.EnemyIndex), Is.EqualTo(resolution.BecameOffBalance),
                            $"{where}: enemy {resolution.EnemyIndex} off-balance event disagrees with the next state");
                        dealt += resolution.DamageDealt;
                    }

                    switch (result.Outcome)
                    {
                        case S00TutorialOutcome.Continue:
                            Assert.That(result.HeroHpLost, Is.EqualTo(preview), $"{where}: preview must equal HP lost");
                            Assert.That(dealt, Is.EqualTo(preview), $"{where}: enemy damage events must sum to the preview");
                            Assert.That(result.Next.HeroHp, Is.GreaterThan(0), where);
                            break;
                        case S00TutorialOutcome.Defeat:
                            Assert.That(preview, Is.GreaterThanOrEqualTo(state.HeroHp), $"{where}: a lethal action must preview lethal damage");
                            Assert.That(dealt, Is.GreaterThanOrEqualTo(state.HeroHp), where);
                            Assert.That(result.Next.HeroHp, Is.EqualTo(0), where);
                            break;
                        case S00TutorialOutcome.Win:
                            Assert.That(preview, Is.EqualTo(0), $"{where}: a winning attack must preview no damage");
                            Assert.That(result.EnemyResolutions.Count, Is.EqualTo(0), $"{where}: nobody acts after the last enemy falls");
                            Assert.That(result.Next.AllEnemiesDown, Is.True, where);
                            Assert.That(result.HeroHpLost, Is.EqualTo(0), where);
                            break;
                    }

                    if (action.Kind == S00TutorialActionKind.Attack)
                    {
                        Assert.That(kindPreview, Is.GreaterThanOrEqualTo(preview), $"{where}: downing a target can only remove damage");
                        if (!result.TargetDefeated)
                            Assert.That(kindPreview, Is.EqualTo(preview), $"{where}: kind and exact previews must agree without a knockout");
                    }
                    else
                    {
                        Assert.That(kindPreview, Is.EqualTo(preview), $"{where}: kind and exact previews must agree");
                    }
                }
            }
        }

        [Test]
        public void OptimalLineWinsInSevenTurns()
        {
            var rules = CreateDefaultRules();
            Assert.That(rules.TargetWinTurns, Is.EqualTo(7));
            // Only 1 of the T6 heavy thrust gets past the shield (6 - 5).
            int[] heroHpAfter = { 10, 10, 10, 10, 10, 9, 9 };
            int[][] enemyHpAfter =
            {
                new[] { 5, 7, 7 }, new[] { 5, 7, 7 }, new[] { 0, 7, 7 }, new[] { 0, 7, 7 },
                new[] { 0, 0, 7 }, new[] { 0, 0, 7 }, new[] { 0, 0, 0 },
            };

            S00TutorialState state = rules.Initial;
            for (int turn = 0; turn < OptimalLine.Length; turn++)
            {
                Assert.That(state.Turn, Is.EqualTo(turn));
                Assert.That(rules.IsLegal(state, OptimalLine[turn]), Is.True, $"T{turn + 1}: {OptimalLine[turn]} must be legal");
                S00TutorialStepResult result = rules.Step(state, OptimalLine[turn]);
                S00TutorialOutcome expected = turn == OptimalLine.Length - 1 ? S00TutorialOutcome.Win : S00TutorialOutcome.Continue;
                Assert.That(result.Outcome, Is.EqualTo(expected), $"T{turn + 1}");
                Assert.That(result.Next.HeroHp, Is.EqualTo(heroHpAfter[turn]), $"T{turn + 1}: hero HP");
                for (int i = 0; i < S00TutorialState.EnemyCount; i++)
                    Assert.That(result.Next.EnemyHp(i), Is.EqualTo(enemyHpAfter[turn][i]), $"T{turn + 1}: enemy {i} HP");
                state = result.Next;
            }

            Assert.That(ShortestWinTurns(rules, AllKinds, 40), Is.EqualTo(7), "report.py [1]: shortest win");
            int[] horizons = { 6, 7, 8, 9, 10, 12 };
            long[] wins = { 0, 3, 6, 141, 407, 7723 };
            for (int h = 0; h < horizons.Length; h++)
                Assert.That(CountWins(rules, horizons[h], AllKinds), Is.EqualTo(wins[h]), $"report.py [1]: wins within {horizons[h]} turns");

            List<List<S00TutorialAction>> lines = EnumerateWins(rules, 7);
            Assert.That(lines.Count, Is.EqualTo(3), "report.py [1]: winning lines within 7 turns");
            for (int first = 0; first < lines.Count; first++)
            {
                List<S00TutorialAction> line = lines[first];
                Assert.That(line[0], Is.EqualTo(S00TutorialAction.Attack(first)), $"line {first}: T1 may attack any enemy");
                for (int turn = 1; turn < OptimalLine.Length; turn++)
                    Assert.That(line[turn], Is.EqualTo(OptimalLine[turn]), $"line {first}: T{turn + 1}");
            }
        }

        [Test]
        public void AttackOnlyNeverWins()
        {
            var rules = CreateDefaultRules();
            int wins = 0;
            int deaths = 0;
            var deathTurns = new Dictionary<int, int>();
            var stack = new Stack<S00TutorialState>();
            stack.Push(rules.Initial);
            while (stack.Count > 0)
            {
                S00TutorialState state = stack.Pop();
                Assert.That(state.Turn, Is.LessThan(40), $"attack-only play did not terminate at {state}");
                foreach (S00TutorialAction action in rules.LegalActions(state))
                {
                    if (action.Kind != S00TutorialActionKind.Attack)
                        continue;
                    S00TutorialStepResult result = rules.Step(state, action);
                    if (result.Outcome == S00TutorialOutcome.Win)
                    {
                        wins++;
                    }
                    else if (result.Outcome == S00TutorialOutcome.Defeat)
                    {
                        deaths++;
                        deathTurns.TryGetValue(result.Next.Turn, out int count);
                        deathTurns[result.Next.Turn] = count + 1;
                    }
                    else
                    {
                        stack.Push(result.Next);
                    }
                }
            }

            Assert.That(wins, Is.EqualTo(0), "report.py [2]: attack-only wins");
            Assert.That(deaths, Is.EqualTo(252), "report.py [2]: attack-only target sequences");
            Assert.That(deathTurns.Count, Is.EqualTo(2), "report.py [2]: attack-only lines fall on T5 or T6");
            Assert.That(deathTurns.TryGetValue(5, out int atFive) ? atFive : 0, Is.EqualTo(228), "report.py [2]: falls on T5");
            Assert.That(deathTurns.TryGetValue(6, out int atSix) ? atSix : 0, Is.EqualTo(24), "report.py [2]: falls on T6 (heavy)");
        }

        [Test]
        public void AttackAloneNeverWinsButTakingTheSwayIsAChoice()
        {
            var rules = CreateDefaultRules();
            Assert.That(CountWins(rules, 8, AttackBit), Is.EqualTo(0), "report.py [3] attack only: wins within 8 turns");
            Assert.That(CountWins(rules, 20, AttackBit), Is.EqualTo(0), "report.py [3] attack only: wins within 20 turns");
            Assert.That(EverWinnable(rules, AttackBit), Is.False, "report.py [3] attack only: win on the folded finite graph");

            // Without the shield there is one narrow line (kill the swayer before T4).
            Assert.That(CountWins(rules, 12, AttackBit | SteadyBit), Is.EqualTo(1), "report.py [3] no shield: wins within 12 turns");
            // Taking the sway instead of steadying is a real option that costs HP.
            Assert.That(CountWins(rules, 8, AttackBit | ShieldBit), Is.EqualTo(1), "report.py [3] no steady: wins within 8 turns");
            Assert.That(CountWins(rules, 12, AttackBit | ShieldBit), Is.EqualTo(2158), "report.py [3] no steady: wins within 12 turns");

            Assert.That(CountWins(rules, 12, AllKinds), Is.EqualTo(7723), "report.py: wins within 12 turns");
            Assert.That(CountWinsUsingShieldAndSteady(rules, 12), Is.EqualTo(5564),
                "report.py [3]: wins within 12 turns that use both shield and steady");

            foreach (List<S00TutorialAction> line in EnumerateWins(rules, 7))
            {
                string shown = string.Join(" > ", line);
                Assert.That(line.Any(a => a.Kind == S00TutorialActionKind.Shield), Is.True, shown + " lacks shield");
                Assert.That(line.Any(a => a.Kind == S00TutorialActionKind.Steady), Is.True, shown + " lacks steady");
            }
        }

        [Test]
        public void EachActionIsSafeOnItsIntroductionTurn()
        {
            var rules = CreateDefaultRules();
            var cases = new[]
            {
                (Kind: S00TutorialActionKind.Attack, Turn: 0, States: 1, Uses: 3, HeroHp: new[] { 10 }),
                (Kind: S00TutorialActionKind.Shield, Turn: 1, States: 3, Uses: 3, HeroHp: new[] { 10 }),
                (Kind: S00TutorialActionKind.Steady, Turn: 3, States: 27, Uses: 27, HeroHp: new[] { 8, 10 }),
            };
            foreach (var unlock in cases)
            {
                Assert.That(rules.UnlockTurn(unlock.Kind), Is.EqualTo(unlock.Turn), $"{unlock.Kind} unlock turn");
                List<S00TutorialState> states = ReachableStatesAt(rules, unlock.Turn);
                Assert.That(states.Count, Is.EqualTo(unlock.States), $"report.py [4] {unlock.Kind} @T{unlock.Turn + 1}: reachable states");
                Assert.That(states.Select(s => s.HeroHp).Distinct().OrderBy(hp => hp).ToArray(), Is.EqualTo(unlock.HeroHp),
                    $"report.py [4] {unlock.Kind} @T{unlock.Turn + 1}: hero HP values");
                int uses = 0;
                foreach (S00TutorialState state in states)
                {
                    List<S00TutorialAction> actions = rules.LegalActions(state).Where(a => a.Kind == unlock.Kind).ToList();
                    Assert.That(actions.Count, Is.GreaterThan(0), $"{unlock.Kind} unavailable on its introduction turn at {state}");
                    foreach (S00TutorialAction action in actions)
                    {
                        uses++;
                        Assert.That(rules.Step(state, action).Outcome, Is.Not.EqualTo(S00TutorialOutcome.Defeat),
                            $"{action} is fatal on its introduction turn at {state}");
                    }
                    if (unlock.Turn > 0)
                    {
                        S00TutorialState early = state.WithTurn(unlock.Turn - 1);
                        foreach (S00TutorialAction action in actions)
                            Assert.That(rules.IsLegal(early, action), Is.False, $"{action} must stay locked before T{unlock.Turn + 1}");
                    }
                }
                Assert.That(uses, Is.EqualTo(unlock.Uses), $"report.py [4] {unlock.Kind}: checked uses");
            }
        }

        [Test]
        public void NoReachableTurnStartIsADeadEnd()
        {
            var rules = CreateDefaultRules();
            Dictionary<S00TutorialState, List<Edge>> graph = BuildGraph(rules, AllKinds);
            HashSet<S00TutorialState> winnable = WinnableSet(graph);
            List<S00TutorialState> deadEnds = graph.Keys.Where(k => !winnable.Contains(k)).ToList();
            Assert.That(graph.Count, Is.EqualTo(2084), "report.py [5]: reachable turn-start states");
            Assert.That(deadEnds, Is.Empty,
                "report.py [5]: retry from turn start must never soft-lock; first dead end " +
                (deadEnds.Count > 0 ? deadEnds[0].ToString() : "none"));
            foreach (S00TutorialState state in graph.Keys)
                Assert.That(rules.LegalActions(state).Count, Is.GreaterThan(0), $"{state} has no legal action");
        }

        [Test]
        public void BeginnerReadingThePreviewWinsWithinEightTurns()
        {
            var rules = CreateDefaultRules();
            S00TutorialState state = rules.Initial;
            var chosen = new List<S00TutorialAction>();
            S00TutorialOutcome outcome = S00TutorialOutcome.Continue;
            while (state.Turn < 20 && outcome == S00TutorialOutcome.Continue)
            {
                S00TutorialAction action = BeginnerReader(rules, state);
                chosen.Add(action);
                S00TutorialStepResult result = rules.Step(state, action);
                outcome = result.Outcome;
                state = result.Next;
            }

            Assert.That(outcome, Is.EqualTo(S00TutorialOutcome.Win), "report.py [6]: preview-reading beginner wins");
            Assert.That(state.Turn, Is.LessThanOrEqualTo(8), "report.py [6]: within 8 turns");
            Assert.That(state.Turn, Is.EqualTo(7), "report.py [6]: the beginner finishes in 7 turns");
            Assert.That(chosen, Is.EqualTo(OptimalLine), "report.py [6]: the beginner follows the optimal line");
        }

        [Test]
        public void SteadyOnlyLegalOnSwayTurns()
        {
            var rules = CreateDefaultRules();
            Dictionary<S00TutorialState, List<Edge>> graph = BuildGraph(rules, AllKinds);
            int swayStates = 0;
            foreach (S00TutorialState state in graph.Keys)
            {
                bool sway = rules.ResolveIntents(state).Contains(S);
                if (sway)
                    swayStates++;
                bool expected = state.Turn >= rules.UnlockTurn(S00TutorialActionKind.Steady) && sway;
                Assert.That(rules.IsLegal(state, S00TutorialAction.Steady), Is.EqualTo(expected), $"{state}: steady legality");
                Assert.That(rules.LegalActions(state).Contains(S00TutorialAction.Steady), Is.EqualTo(expected), $"{state}: steady listed");
            }
            Assert.That(swayStates, Is.GreaterThan(0), "the reachable graph must contain sway turns");

            S00TutorialState initial = rules.Initial;
            Assert.That(rules.IsLegal(initial, S00TutorialAction.Steady), Is.False);
            Assert.That(rules.IsLegal(initial, S00TutorialAction.Shield), Is.False, "shield is locked on T1");
            Assert.Throws<ArgumentException>(() => rules.Step(initial, S00TutorialAction.Steady));
            Assert.Throws<ArgumentException>(() => rules.PreviewDamage(initial, S00TutorialAction.Steady));

            // T4 board with the swayer knocked off balance: no sway, so no steady.
            var steadySwayer = new S00TutorialState(3, 10, 5, 5, 5, 1 << 1, 0);
            Assert.That(rules.ResolveIntents(steadySwayer)[1], Is.EqualTo(A));
            Assert.That(rules.IsLegal(steadySwayer, S00TutorialAction.Steady), Is.False);
        }

        [Test]
        public void HintKeysMatchSimulator()
        {
            var rules = CreateDefaultRules();
            string[] turnKeys =
            {
                "s00.tutorial.hint.t1", "s00.tutorial.hint.t2", "s00.tutorial.hint.t3", "s00.tutorial.hint.t4",
                "s00.tutorial.hint.t5", "s00.tutorial.hint.t6", "s00.tutorial.hint.t7",
            };

            S00TutorialState state = rules.Initial;
            for (int turn = 0; turn < OptimalLine.Length; turn++)
            {
                Assert.That(rules.HintIdFor(state), Is.EqualTo((S00TutorialHint)turn), $"T{turn + 1}: optimal line hint");
                Assert.That(rules.HintFor(state), Is.EqualTo(turnKeys[turn]), $"T{turn + 1}: optimal line hint key");
                state = rules.Step(state, OptimalLine[turn]).Next;
            }

            const int F = 0;
            var spotChecks = new[]
            {
                (State: new S00TutorialState(2, 10, 4, 5, 5, F, F), Hint: S00TutorialHint.FallbackQuiet, Key: "s00.tutorial.hint.fallback.quiet"),
                (State: new S00TutorialState(4, 10, 5, 5, 5, 1, F), Hint: S00TutorialHint.FallbackOpen, Key: "s00.tutorial.hint.fallback.open"),
                (State: new S00TutorialState(7, 10, 5, 5, 5, 1, F), Hint: S00TutorialHint.FallbackOpenAndThrust, Key: "s00.tutorial.hint.fallback.open_and_thrust"),
                (State: new S00TutorialState(7, 10, 5, 5, 5, F, F), Hint: S00TutorialHint.FallbackThrust, Key: "s00.tutorial.hint.fallback.thrust"),
                (State: new S00TutorialState(3, 10, 5, 5, 5, 1 << 1, F), Hint: S00TutorialHint.FallbackOpen, Key: "s00.tutorial.hint.fallback.open"),
                (State: new S00TutorialState(5, 8, 4, 5, 5, F, F), Hint: S00TutorialHint.FallbackThrust, Key: "s00.tutorial.hint.fallback.thrust"),
                (State: new S00TutorialState(5, 8, 4, 5, 5, F, 1 << 2), Hint: S00TutorialHint.Turn6, Key: "s00.tutorial.hint.t6"),
                (State: new S00TutorialState(1, 10, 5, 5, 5, 1, F), Hint: S00TutorialHint.FallbackOpen, Key: "s00.tutorial.hint.fallback.open"),
            };
            foreach (var check in spotChecks)
            {
                Assert.That(rules.HintIdFor(check.State), Is.EqualTo(check.Hint), $"{check.State}: hint");
                Assert.That(rules.HintFor(check.State), Is.EqualTo(check.Key), $"{check.State}: hint key");
            }

            // Uncharged scripted heavy lands as a thrust; a real brace keeps it heavy.
            Assert.That(rules.ResolveIntents(new S00TutorialState(5, 8, 4, 5, 5, F, F)), Is.EqualTo(new S00TutorialIntentRow(A, A, T)));
            Assert.That(rules.ResolveIntents(new S00TutorialState(5, 8, 4, 5, 5, F, 1 << 2)), Is.EqualTo(new S00TutorialIntentRow(A, A, H)));
            int[] previews = { 6, 1, 6 };
            for (int kind = 0; kind < previews.Length; kind++)
            {
                Assert.That(rules.PreviewDamage(new S00TutorialState(5, 8, 4, 5, 5, F, 1 << 2), (S00TutorialActionKind)kind),
                    Is.EqualTo(previews[kind]), $"T6 heavy preview for {(S00TutorialActionKind)kind}");
            }

            // report.py [9]: hint selection over every reachable turn start, keyed by folded turn.
            var expected = new Dictionary<(int, S00TutorialHint), int>
            {
                [(0, S00TutorialHint.Turn1)] = 1,
                [(1, S00TutorialHint.Turn2)] = 3,
                [(2, S00TutorialHint.Turn3)] = 3,
                [(2, S00TutorialHint.FallbackQuiet)] = 6,
                [(3, S00TutorialHint.Turn4)] = 27,
                [(4, S00TutorialHint.Turn5)] = 3,
                [(4, S00TutorialHint.FallbackOpenAndThrust)] = 24,
                [(4, S00TutorialHint.FallbackThrust)] = 48,
                [(4, S00TutorialHint.FallbackQuiet)] = 7,
                [(5, S00TutorialHint.Turn6)] = 170,
                [(5, S00TutorialHint.FallbackOpen)] = 1,
                [(5, S00TutorialHint.FallbackQuiet)] = 2,
                [(6, S00TutorialHint.Turn7)] = 2,
                [(6, S00TutorialHint.FallbackOpen)] = 126,
                [(6, S00TutorialHint.FallbackQuiet)] = 76,
                [(7, S00TutorialHint.FallbackThrust)] = 403,
                [(8, S00TutorialHint.FallbackOpen)] = 591,
                [(8, S00TutorialHint.FallbackThrust)] = 591,
            };
            var actual = new Dictionary<(int, S00TutorialHint), int>();
            foreach (S00TutorialState reachable in BuildGraph(rules, AllKinds).Keys)
            {
                var key = (reachable.Turn, rules.HintIdFor(reachable));
                actual.TryGetValue(key, out int count);
                actual[key] = count + 1;
            }
            foreach (var pair in expected)
            {
                actual.TryGetValue(pair.Key, out int count);
                Assert.That(count, Is.EqualTo(pair.Value), $"T{pair.Key.Item1 + 1} {pair.Key.Item2}: reachable states using this hint");
            }
            Assert.That(actual.Keys.Except(expected.Keys), Is.Empty, "no hint selection beyond the simulator's");

            var keys = Enum.GetValues(typeof(S00TutorialHint)).Cast<S00TutorialHint>().Select(rules.HintKey).ToList();
            keys.Add(rules.ShenLiTurn4ShoutKey);
            Assert.That(keys.Distinct().Count(), Is.EqualTo(keys.Count), "hint and shout keys must be distinct");
            Assert.That(rules.ShenLiTurn4ShoutKey, Is.EqualTo("s00.tutorial.shout.shen_li_t4"));
        }

        [Test]
        public void TuningAssetLoadsFromResourcesAndValidates()
        {
            var asset = Resources.Load<S00BridgeheadTutorialTuning>(S00BridgeheadTutorialTuning.ResourcePath);
            Assert.That(asset, Is.Not.Null, "Assets/Game/Resources/Story/S00BridgeheadTutorialTuning.asset must load");
            Assert.That(asset.Validate(out string error), Is.True, error);
            Assert.That(S00BridgeheadTutorialTuning.Load(), Is.SameAs(asset));
            var rules = new S00BridgeheadTutorialRules(asset);
            Assert.That(rules.Initial, Is.EqualTo(new S00TutorialState(0, 10, 7, 7, 7, 0, 0)));
        }

        [Test]
        public void DefaultsEqualAsset()
        {
            var asset = Resources.Load<S00BridgeheadTutorialTuning>(S00BridgeheadTutorialTuning.ResourcePath);
            Assert.That(asset, Is.Not.Null);
            var defaults = S00BridgeheadTutorialTuning.CreateDefault();
            try
            {
                Assert.That(asset.HeroHp, Is.EqualTo(defaults.HeroHp), "heroHp");
                for (int i = 0; i < S00TutorialState.EnemyCount; i++)
                    Assert.That(asset.EnemyHp(i), Is.EqualTo(defaults.EnemyHp(i)), $"enemyHp[{i}]");
                Assert.That(asset.HeroAttack, Is.EqualTo(defaults.HeroAttack), "heroAttack");
                Assert.That(asset.OffBalanceBonus, Is.EqualTo(defaults.OffBalanceBonus), "offBalanceBonus");
                Assert.That(asset.ShieldReduction, Is.EqualTo(defaults.ShieldReduction), "shieldReduction");
                Assert.That(asset.AdvanceDamage, Is.EqualTo(defaults.AdvanceDamage), "advanceDamage");
                Assert.That(asset.ThrustDamage, Is.EqualTo(defaults.ThrustDamage), "thrustDamage");
                Assert.That(asset.BraceDamage, Is.EqualTo(defaults.BraceDamage), "braceDamage");
                Assert.That(asset.HeavyDamage, Is.EqualTo(defaults.HeavyDamage), "heavyDamage");
                Assert.That(asset.SwayDamage, Is.EqualTo(defaults.SwayDamage), "swayDamage");
                Assert.That(asset.ScriptLength, Is.EqualTo(defaults.ScriptLength), "script length");
                for (int t = 0; t < defaults.ScriptLength; t++)
                    Assert.That(asset.ScriptRow(t), Is.EqualTo(defaults.ScriptRow(t)), $"script row T{t + 1}");
                Assert.That(asset.LoopLength, Is.EqualTo(defaults.LoopLength), "loopLength");
                Assert.That(asset.AttackUnlockTurn, Is.EqualTo(defaults.AttackUnlockTurn), "attackUnlockTurn");
                Assert.That(asset.ShieldUnlockTurn, Is.EqualTo(defaults.ShieldUnlockTurn), "shieldUnlockTurn");
                Assert.That(asset.SteadyUnlockTurn, Is.EqualTo(defaults.SteadyUnlockTurn), "steadyUnlockTurn");
                Assert.That(asset.TargetWinTurns, Is.EqualTo(defaults.TargetWinTurns), "targetWinTurns");
                Assert.That(asset.TurnHintKeyCount, Is.EqualTo(defaults.TurnHintKeyCount), "turn hint key count");
                for (int t = 0; t < defaults.TurnHintKeyCount; t++)
                    Assert.That(asset.TurnHintKey(t), Is.EqualTo(defaults.TurnHintKey(t)), $"turn hint key T{t + 1}");
                Assert.That(asset.FallbackHeavyHintKey, Is.EqualTo(defaults.FallbackHeavyHintKey));
                Assert.That(asset.FallbackSwayHintKey, Is.EqualTo(defaults.FallbackSwayHintKey));
                Assert.That(asset.FallbackOpenAndThrustHintKey, Is.EqualTo(defaults.FallbackOpenAndThrustHintKey));
                Assert.That(asset.FallbackOpenHintKey, Is.EqualTo(defaults.FallbackOpenHintKey));
                Assert.That(asset.FallbackThrustHintKey, Is.EqualTo(defaults.FallbackThrustHintKey));
                Assert.That(asset.FallbackQuietHintKey, Is.EqualTo(defaults.FallbackQuietHintKey));
                Assert.That(asset.ShenLiTurn4ShoutKey, Is.EqualTo(defaults.ShenLiTurn4ShoutKey));

                // Retuned design literal values, so an edited default cannot pass silently.
                Assert.That(defaults.HeroHp, Is.EqualTo(10));
                Assert.That(defaults.EnemyHp(0) + defaults.EnemyHp(1) + defaults.EnemyHp(2), Is.EqualTo(21));
                Assert.That(new[] { defaults.HeroAttack, defaults.OffBalanceBonus, defaults.ShieldReduction }, Is.EqualTo(new[] { 2, 5, 5 }));
                Assert.That(new[] { defaults.AdvanceDamage, defaults.ThrustDamage, defaults.BraceDamage, defaults.HeavyDamage, defaults.SwayDamage },
                    Is.EqualTo(new[] { 0, 2, 0, 6, 6 }));
                var script = new[]
                {
                    new S00TutorialIntentRow(A, A, A), new S00TutorialIntentRow(T, A, A), new S00TutorialIntentRow(A, A, A),
                    new S00TutorialIntentRow(A, S, A), new S00TutorialIntentRow(T, A, C), new S00TutorialIntentRow(A, A, H),
                    new S00TutorialIntentRow(A, A, A), new S00TutorialIntentRow(T, T, T),
                };
                Assert.That(defaults.ScriptLength, Is.EqualTo(script.Length));
                for (int t = 0; t < script.Length; t++)
                    Assert.That(defaults.ScriptRow(t), Is.EqualTo(script[t]), $"FINAL script row T{t + 1}");
                Assert.That(new[] { defaults.LoopLength, defaults.AttackUnlockTurn, defaults.ShieldUnlockTurn, defaults.SteadyUnlockTurn },
                    Is.EqualTo(new[] { 1, 0, 1, 3 }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(defaults);
            }
        }

        [Test]
        public void ValidateRejectsBrokenTuning()
        {
            string[] broken =
            {
                "{\"heroHp\":0}",
                "{\"enemyHp\":[5,5]}",
                "{\"loopLength\":0}",
                "{\"loopLength\":9}",
                "{\"attackUnlockTurn\":1}",
                "{\"script\":[]}",
                "{\"script\":[{\"enemy0\":0,\"enemy1\":1,\"enemy2\":1}]}",
                "{\"turnHintKeys\":[\"a\"]}",
                "{\"fallbackQuietHintKey\":\"\"}",
            };
            for (int index = 0; index < broken.Length; index++)
            {
                // Messages name the case index: JSON braces must not reach NUnit message formatting.
                string where = $"broken tuning case {index}";
                var tuning = S00BridgeheadTutorialTuning.CreateDefault();
                try
                {
                    Assert.That(tuning.Validate(out _), Is.True, where + ": defaults must validate");
                    JsonUtility.FromJsonOverwrite(broken[index], tuning);
                    Assert.That(tuning.Validate(out string error), Is.False, where + " must be rejected");
                    Assert.That(error, Is.Not.Null.And.Not.Empty, where);
                    Assert.Throws<ArgumentException>(() => new S00BridgeheadTutorialRules(tuning), where);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tuning);
                }
            }
        }

        // ---- Simulator ports (engine.py) ----

        private readonly struct Edge
        {
            public readonly S00TutorialAction Action;
            public readonly S00TutorialOutcome Outcome;
            public readonly S00TutorialState Next;

            public Edge(S00TutorialAction action, S00TutorialOutcome outcome, S00TutorialState next)
            {
                Action = action;
                Outcome = outcome;
                Next = next;
            }
        }

        private static S00BridgeheadTutorialRules CreateDefaultRules()
        {
            var tuning = S00BridgeheadTutorialTuning.CreateDefault();
            try
            {
                return new S00BridgeheadTutorialRules(tuning);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tuning);
            }
        }

        private static bool Allowed(int kinds, S00TutorialAction action) => (kinds & (1 << (int)action.Kind)) != 0;

        // engine.state_graph: folded finite graph of live turn starts.
        private static Dictionary<S00TutorialState, List<Edge>> BuildGraph(S00BridgeheadTutorialRules rules, int kinds)
        {
            var graph = new Dictionary<S00TutorialState, List<Edge>>();
            var stack = new Stack<S00TutorialState>();
            stack.Push(rules.Initial);
            while (stack.Count > 0)
            {
                S00TutorialState state = stack.Pop();
                if (graph.ContainsKey(state))
                    continue;
                var edges = new List<Edge>();
                foreach (S00TutorialAction action in rules.LegalActions(state))
                {
                    if (!Allowed(kinds, action))
                        continue;
                    S00TutorialStepResult result = rules.Step(state, action);
                    S00TutorialState next = rules.Fold(result.Next);
                    if (result.Outcome == S00TutorialOutcome.Continue)
                        stack.Push(next);
                    edges.Add(new Edge(action, result.Outcome, next));
                }
                graph[state] = edges;
            }
            return graph;
        }

        // engine.winnable_set
        private static HashSet<S00TutorialState> WinnableSet(Dictionary<S00TutorialState, List<Edge>> graph)
        {
            var winnable = new HashSet<S00TutorialState>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var pair in graph)
                {
                    if (winnable.Contains(pair.Key))
                        continue;
                    foreach (Edge edge in pair.Value)
                    {
                        if (edge.Outcome == S00TutorialOutcome.Win
                            || (edge.Outcome == S00TutorialOutcome.Continue && winnable.Contains(edge.Next)))
                        {
                            winnable.Add(pair.Key);
                            changed = true;
                            break;
                        }
                    }
                }
            }
            return winnable;
        }

        // engine.ever_winnable
        private static bool EverWinnable(S00BridgeheadTutorialRules rules, int kinds)
        {
            return BuildGraph(rules, kinds).Values.Any(edges => edges.Any(e => e.Outcome == S00TutorialOutcome.Win));
        }

        // engine.count_wins: action sequences that win before the horizon.
        private static long CountWins(S00BridgeheadTutorialRules rules, int horizon, int kinds)
        {
            var memo = new Dictionary<S00TutorialState, long>();
            return CountWinsFrom(rules, rules.Initial, horizon, kinds, memo);
        }

        private static long CountWinsFrom(S00BridgeheadTutorialRules rules, S00TutorialState state, int horizon, int kinds, Dictionary<S00TutorialState, long> memo)
        {
            if (state.Turn >= horizon)
                return 0;
            if (memo.TryGetValue(state, out long cached))
                return cached;
            long total = 0;
            foreach (S00TutorialAction action in rules.LegalActions(state))
            {
                if (!Allowed(kinds, action))
                    continue;
                S00TutorialStepResult result = rules.Step(state, action);
                if (result.Outcome == S00TutorialOutcome.Win)
                    total++;
                else if (result.Outcome == S00TutorialOutcome.Continue)
                    total += CountWinsFrom(rules, result.Next, horizon, kinds, memo);
            }
            memo[state] = total;
            return total;
        }

        // Winning sequences before the horizon whose actions include both shield and steady.
        private static long CountWinsUsingShieldAndSteady(S00BridgeheadTutorialRules rules, int horizon)
        {
            var memo = new Dictionary<(S00TutorialState, int), long>();
            return CountBothFrom(rules, rules.Initial, 0, horizon, memo);
        }

        private static long CountBothFrom(S00BridgeheadTutorialRules rules, S00TutorialState state, int used, int horizon, Dictionary<(S00TutorialState, int), long> memo)
        {
            if (state.Turn >= horizon)
                return 0;
            if (memo.TryGetValue((state, used), out long cached))
                return cached;
            long total = 0;
            foreach (S00TutorialAction action in rules.LegalActions(state))
            {
                int nowUsed = used | (1 << (int)action.Kind);
                S00TutorialStepResult result = rules.Step(state, action);
                if (result.Outcome == S00TutorialOutcome.Win)
                {
                    if ((nowUsed & (ShieldBit | SteadyBit)) == (ShieldBit | SteadyBit))
                        total++;
                }
                else if (result.Outcome == S00TutorialOutcome.Continue)
                {
                    total += CountBothFrom(rules, result.Next, nowUsed, horizon, memo);
                }
            }
            memo[(state, used)] = total;
            return total;
        }

        // engine.enumerate_wins (simulator order).
        private static List<List<S00TutorialAction>> EnumerateWins(S00BridgeheadTutorialRules rules, int horizon)
        {
            var wins = new List<List<S00TutorialAction>>();
            var path = new List<S00TutorialAction>();
            EnumerateFrom(rules, rules.Initial, horizon, path, wins);
            return wins;
        }

        private static void EnumerateFrom(S00BridgeheadTutorialRules rules, S00TutorialState state, int horizon, List<S00TutorialAction> path, List<List<S00TutorialAction>> wins)
        {
            if (state.Turn >= horizon)
                return;
            foreach (S00TutorialAction action in rules.LegalActions(state))
            {
                S00TutorialStepResult result = rules.Step(state, action);
                path.Add(action);
                if (result.Outcome == S00TutorialOutcome.Win)
                    wins.Add(new List<S00TutorialAction>(path));
                else if (result.Outcome == S00TutorialOutcome.Continue)
                    EnumerateFrom(rules, result.Next, horizon, path, wins);
                path.RemoveAt(path.Count - 1);
            }
        }

        // engine.shortest_win: breadth-first, returns the number of turns.
        private static int ShortestWinTurns(S00BridgeheadTutorialRules rules, int kinds, int maxTurns)
        {
            var frontier = new HashSet<S00TutorialState> { rules.Initial };
            for (int turn = 0; turn < maxTurns && frontier.Count > 0; turn++)
            {
                var next = new HashSet<S00TutorialState>();
                foreach (S00TutorialState state in frontier)
                {
                    foreach (S00TutorialAction action in rules.LegalActions(state))
                    {
                        if (!Allowed(kinds, action))
                            continue;
                        S00TutorialStepResult result = rules.Step(state, action);
                        if (result.Outcome == S00TutorialOutcome.Win)
                            return turn + 1;
                        if (result.Outcome == S00TutorialOutcome.Continue)
                            next.Add(result.Next);
                    }
                }
                frontier = next;
            }
            return -1;
        }

        // engine.reachable_states_at: live turn starts at a 0-based turn.
        private static List<S00TutorialState> ReachableStatesAt(S00BridgeheadTutorialRules rules, int turn)
        {
            var frontier = new HashSet<S00TutorialState> { rules.Initial };
            for (int t = 0; t < turn; t++)
            {
                var next = new HashSet<S00TutorialState>();
                foreach (S00TutorialState state in frontier)
                {
                    foreach (S00TutorialAction action in rules.LegalActions(state))
                    {
                        S00TutorialStepResult result = rules.Step(state, action);
                        if (result.Outcome == S00TutorialOutcome.Continue)
                            next.Add(rules.Fold(result.Next));
                    }
                }
                frontier = next;
            }
            return frontier.ToList();
        }

        // engine.beginner_reader: defend when the preview says attacking hurts
        // and a defense hurts less (ties prefer shield); otherwise attack the
        // off-balance enemy, else the lowest HP, then the lowest index.
        private static S00TutorialAction BeginnerReader(S00BridgeheadTutorialRules rules, S00TutorialState state)
        {
            IReadOnlyList<S00TutorialAction> actions = rules.LegalActions(state);
            var kinds = actions.Select(a => a.Kind).Distinct().ToList();
            if (kinds.Contains(S00TutorialActionKind.Attack))
            {
                int attackDamage = rules.PreviewDamage(state, S00TutorialActionKind.Attack);
                if (attackDamage > 0)
                {
                    var defenses = kinds.Where(k => k != S00TutorialActionKind.Attack)
                        .OrderBy(k => rules.PreviewDamage(state, k))
                        .ThenBy(k => k == S00TutorialActionKind.Shield ? 0 : 1)
                        .ToList();
                    if (defenses.Count > 0 && rules.PreviewDamage(state, defenses[0]) < attackDamage)
                        return defenses[0] == S00TutorialActionKind.Shield ? S00TutorialAction.Shield : S00TutorialAction.Steady;
                }
            }

            var alive = Enumerable.Range(0, S00TutorialState.EnemyCount).Where(state.IsEnemyAlive).ToList();
            var open = alive.Where(state.IsOffBalance).ToList();
            List<int> pool = open.Count > 0 ? open : alive;
            int target = pool.OrderBy(state.EnemyHp).ThenBy(i => i).First();
            return S00TutorialAction.Attack(target);
        }
    }
}
