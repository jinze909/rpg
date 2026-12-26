"""Exact Python port of the S00 bridgehead tutorial rules.

Mirrors Assets/Game/Runtime/Story/S00/S00BridgeheadTutorialRules.cs and reads
its numbers from Assets/Game/Resources/Story/S00BridgeheadTutorialTuning.asset,
so the counts that S00BridgeheadTutorialRulesTests asserts can be recomputed
here before a tuning change reaches Unity:

    python3 tools/gameplay/s00_bridgehead_sim.py

A count is not a verdict on fun. It only says how many ways there are to win
or lose, how fast, and whether a retry from any turn start can still win.
"""
from __future__ import annotations

import random
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ASSET = ROOT / "Assets/Game/Resources/Story/S00BridgeheadTutorialTuning.asset"

NONE, ADVANCE, THRUST, BRACE, HEAVY, SWAY = range(6)
ATTACK, SHIELD, STEADY = range(3)
ALL_KINDS = 0b111


def load_tuning(path: Path = ASSET) -> dict:
    text = path.read_text(encoding="utf-8")

    def scalar(name: str) -> int:
        match = re.search(r"^  %s: (-?\d+)\s*$" % name, text, re.M)
        if not match:
            raise ValueError("tuning asset has no " + name)
        return int(match.group(1))

    raw = re.search(r"^  enemyHp: ([0-9a-f]+)\s*$", text, re.M).group(1)
    enemy_hp = tuple(int.from_bytes(bytes.fromhex(raw[i:i + 8]), "little") for i in range(0, len(raw), 8))
    rows = re.findall(r"- enemy0: (\d+)\n\s+enemy1: (\d+)\n\s+enemy2: (\d+)", text)
    return {
        "hero_hp": scalar("heroHp"),
        "enemy_hp": enemy_hp,
        "hero_attack": scalar("heroAttack"),
        "off_balance_bonus": scalar("offBalanceBonus"),
        "shield_reduction": scalar("shieldReduction"),
        "damage": {
            NONE: 0,
            ADVANCE: scalar("advanceDamage"),
            THRUST: scalar("thrustDamage"),
            BRACE: scalar("braceDamage"),
            HEAVY: scalar("heavyDamage"),
            SWAY: scalar("swayDamage"),
        },
        "script": [tuple(int(v) for v in row) for row in rows],
        "loop_length": scalar("loopLength"),
        "unlock": (scalar("attackUnlockTurn"), scalar("shieldUnlockTurn"), scalar("steadyUnlockTurn")),
    }


class Rules:
    """State = (turn, heroHp, hp0, hp1, hp2, offBalanceMask, chargedMask)."""

    def __init__(self, tuning: dict):
        self.t = tuning
        self.script = tuning["script"]

    def initial(self):
        return (0, self.t["hero_hp"]) + tuple(self.t["enemy_hp"]) + (0, 0)

    @staticmethod
    def make(turn, hero, hp0, hp1, hp2, off, charged):
        return (turn, max(0, hero), max(0, hp0), max(0, hp1), max(0, hp2), off & 7, charged & 7)

    def row_index(self, turn):
        n = len(self.script)
        return turn if turn < n else n - self.t["loop_length"] + (turn - n) % self.t["loop_length"]

    def fold(self, state):
        n = len(self.script)
        if state[0] < n:
            return state
        return (n + (state[0] - n) % self.t["loop_length"],) + state[1:]

    @staticmethod
    def alive(state, i):
        return state[2 + i] > 0

    def intents(self, state):
        row = self.script[self.row_index(state[0])]
        out = []
        for i in range(3):
            if not self.alive(state, i):
                out.append(NONE)
            elif state[5] >> i & 1:
                out.append(ADVANCE)
            elif row[i] == HEAVY and not state[6] >> i & 1:
                out.append(THRUST)
            else:
                out.append(row[i])
        return out

    def terminal(self, state):
        return state[1] <= 0 or all(state[2 + i] <= 0 for i in range(3))

    def legal(self, state):
        if self.terminal(state):
            return []
        turn = state[0]
        attack, shield, steady = self.t["unlock"]
        actions = [(ATTACK, i) for i in range(3) if turn >= attack and self.alive(state, i)]
        if turn >= shield:
            actions.append((SHIELD, -1))
        if turn >= steady and SWAY in self.intents(state):
            actions.append((STEADY, -1))
        return actions

    def incoming(self, intent, kind):
        if intent == NONE:
            return 0, False
        damage = self.t["damage"][intent]
        if intent in (THRUST, HEAVY) and kind == SHIELD:
            return max(0, damage - self.t["shield_reduction"]), True
        if intent == SWAY and kind == STEADY:
            return 0, True
        return damage, False

    def resolve(self, state, kind, target, stop_at_defeat=True):
        intents = self.intents(state)
        hp = [state[2], state[3], state[4]]
        nxt = state[0] + 1
        if kind == ATTACK and target >= 0:
            bonus = self.t["off_balance_bonus"] if state[5] >> target & 1 else 0
            hp[target] -= self.t["hero_attack"] + bonus
            if all(x <= 0 for x in hp):
                return "win", self.make(nxt, state[1], *hp, 0, 0), 0
        hero, taken, off, charged = state[1], 0, 0, 0
        for i in range(3):
            if hp[i] <= 0:
                continue
            damage, reels = self.incoming(intents[i], kind)
            if reels:
                off |= 1 << i
            if intents[i] == BRACE:
                charged |= 1 << i
            hero -= damage
            taken += damage
            if hero <= 0 and stop_at_defeat:
                return "lose", self.make(nxt, hero, *hp, off, charged), taken
        return ("lose" if hero <= 0 else "cont"), self.make(nxt, hero, *hp, off, charged), taken

    def step(self, state, action):
        outcome, nxt, _ = self.resolve(state, action[0], action[1])
        return outcome, nxt

    def preview_kind(self, state, kind):
        return 0 if self.terminal(state) else self.resolve(state, kind, -1, False)[2]


def allowed(kinds, action):
    return kinds >> action[0] & 1


def graph(rules, kinds=ALL_KINDS):
    result, stack = {}, [rules.initial()]
    while stack:
        state = stack.pop()
        if state in result:
            continue
        edges = []
        for action in rules.legal(state):
            if not allowed(kinds, action):
                continue
            outcome, nxt = rules.step(state, action)
            nxt = rules.fold(nxt)
            if outcome == "cont":
                stack.append(nxt)
            edges.append((action, outcome, nxt))
        result[state] = edges
    return result


def winnable(g):
    won, changed = set(), True
    while changed:
        changed = False
        for state, edges in g.items():
            if state not in won and any(o == "win" or (o == "cont" and n in won) for _, o, n in edges):
                won.add(state)
                changed = True
    return won


def ever_winnable(rules, kinds):
    return any(o == "win" for edges in graph(rules, kinds).values() for _, o, _ in edges)


def count_wins(rules, horizon, kinds=ALL_KINDS):
    memo = {}

    def walk(state):
        if state[0] >= horizon:
            return 0
        if state not in memo:
            total = 0
            for action in rules.legal(state):
                if allowed(kinds, action):
                    outcome, nxt = rules.step(state, action)
                    total += 1 if outcome == "win" else walk(nxt) if outcome == "cont" else 0
            memo[state] = total
        return memo[state]

    return walk(rules.initial())


def count_wins_using_shield_and_steady(rules, horizon):
    memo = {}

    def walk(state, used):
        if state[0] >= horizon:
            return 0
        key = (state, used)
        if key not in memo:
            total = 0
            for action in rules.legal(state):
                now = used | 1 << action[0]
                outcome, nxt = rules.step(state, action)
                if outcome == "win":
                    total += 1 if now & 0b110 == 0b110 else 0
                elif outcome == "cont":
                    total += walk(nxt, now)
            memo[key] = total
        return memo[key]

    return walk(rules.initial(), 0)


def enumerate_wins(rules, horizon, kinds=ALL_KINDS):
    found, path = [], []

    def walk(state):
        if state[0] >= horizon:
            return
        for action in rules.legal(state):
            if not allowed(kinds, action):
                continue
            outcome, nxt = rules.step(state, action)
            path.append(action)
            if outcome == "win":
                found.append((list(path), nxt[1]))
            elif outcome == "cont":
                walk(nxt)
            path.pop()

    walk(rules.initial())
    return found


def shortest_win(rules, kinds=ALL_KINDS, max_turns=40):
    frontier = {rules.initial()}
    for turn in range(max_turns):
        nxt_frontier = set()
        for state in frontier:
            for action in rules.legal(state):
                if not allowed(kinds, action):
                    continue
                outcome, nxt = rules.step(state, action)
                if outcome == "win":
                    return turn + 1
                if outcome == "cont":
                    nxt_frontier.add(nxt)
        frontier = nxt_frontier
        if not frontier:
            break
    return -1


def reachable_at(rules, turn):
    frontier = {rules.initial()}
    for _ in range(turn):
        frontier = {rules.fold(n) for s in frontier for a in rules.legal(s)
                    for o, n in [rules.step(s, a)] if o == "cont"}
    return frontier


def attack_only_deaths(rules):
    wins, deaths, stack = 0, defaultdict(int), [rules.initial()]
    while stack:
        state = stack.pop()
        for action in rules.legal(state):
            if action[0] != ATTACK:
                continue
            outcome, nxt = rules.step(state, action)
            if outcome == "win":
                wins += 1
            elif outcome == "lose":
                deaths[nxt[0]] += 1
            else:
                stack.append(nxt)
    return wins, dict(deaths)


def beginner(rules, state):
    """engine.beginner_reader: defend when attacking hurts and a defence hurts less."""
    kinds = sorted({a[0] for a in rules.legal(state)})
    if ATTACK in kinds:
        attack = rules.preview_kind(state, ATTACK)
        if attack > 0:
            defences = sorted((k for k in kinds if k != ATTACK),
                              key=lambda k: (rules.preview_kind(state, k), 0 if k == SHIELD else 1))
            if defences and rules.preview_kind(state, defences[0]) < attack:
                return (defences[0], -1)
    alive = [i for i in range(3) if rules.alive(state, i)]
    pool = [i for i in alive if state[5] >> i & 1] or alive
    return (ATTACK, min(pool, key=lambda i: (state[2 + i], i)))


def play(rules, policy, max_turns=40):
    state, outcome, chosen = rules.initial(), "cont", []
    while outcome == "cont" and state[0] < max_turns:
        action = policy(rules, state)
        chosen.append(action)
        outcome, state = rules.step(state, action)
    return outcome, state, chosen


def random_win_rate(rules, games=20000, seed=3):
    rng = random.Random(seed)
    won = 0
    for _ in range(games):
        outcome, _, _ = play(rules, lambda r, s: rng.choice(r.legal(s)))
        won += outcome == "win"
    return won / games


def hint(rules, state):
    """S00BridgeheadTutorialRules.HintIdFor."""
    intents = rules.intents(state)
    kinds = 0
    for intent in intents:
        if intent != NONE:
            kinds |= 1 << intent
    alive = sum(rules.alive(state, i) for i in range(3))
    opened = sum(1 for i in range(3) if rules.alive(state, i) and state[5] >> i & 1)
    adv, thr, brc, hv, sw = (1 << k for k in (ADVANCE, THRUST, BRACE, HEAVY, SWAY))
    turn = state[0]
    if turn < 7:
        scripted = {
            0: True,
            1: kinds == (thr | adv),
            2: opened > 0 and kinds & ~adv == 0,
            3: kinds & sw != 0 and kinds & ~(sw | adv) == 0,
            4: alive == 2 and opened == 1 and kinds == (adv | brc),
            5: kinds & hv != 0,
            6: alive == 1 and opened == 1,
        }[turn]
        if scripted:
            return "Turn%d" % (turn + 1)
    if kinds & hv:
        return "FallbackHeavy"
    if kinds & sw:
        return "FallbackSway"
    if opened and kinds & thr:
        return "FallbackOpenAndThrust"
    if opened:
        return "FallbackOpen"
    if kinds & thr:
        return "FallbackThrust"
    return "FallbackQuiet"


def report(rules, out=sys.stdout):
    g = graph(rules)
    won = winnable(g)
    w = lambda *a: print(*a, file=out)
    w("reachable turn starts:", len(g), "legal pairs:", sum(len(e) for e in g.values()))
    w("turn starts that can no longer win:", sum(s not in won for s in g))
    w("shortest win:", shortest_win(rules))
    w("wins within N turns:", {h: count_wins(rules, h) for h in (6, 7, 8, 9, 10, 12)})
    w("attack-only (wins, deaths by turn):", attack_only_deaths(rules))
    for name, kinds in (("no shield", 0b101), ("no steady", 0b011), ("attack only", 0b001)):
        w(name, "wins within 8/12/20:", count_wins(rules, 8, kinds), count_wins(rules, 12, kinds),
          count_wins(rules, 20, kinds))
    w("wins within 12 using shield and steady:", count_wins_using_shield_and_steady(rules, 12))
    w("hero HP left, wins within 12:", sorted(Counter(hp for _, hp in enumerate_wins(rules, 12)).items()))
    outcome, state, chosen = play(rules, beginner)
    w("preview-reading beginner:", outcome, "turn", state[0], "hp", state[1])
    w("random play win rate:", random_win_rate(rules))
    w("hint use:", sorted(Counter((s[0], hint(rules, s)) for s in g).items()))


if __name__ == "__main__":
    report(Rules(load_tuning()))
