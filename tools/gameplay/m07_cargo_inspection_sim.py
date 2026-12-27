"""Brute-force check of the M07 cargo-cover crate inspection.

A port of RpgSkirmishRules (Assets/Game/Runtime/Combat/RpgSkirmishRules.cs)
with the numbers of M07CargoInspection.CreateRules. Run it to see how the fight
plays out before a change reaches Unity:

    python3 tools/gameplay/m07_cargo_inspection_sim.py

It counts ways to win and lose. It cannot tell whether the fight is fun.
"""
from __future__ import annotations

import itertools
import random
from functools import lru_cache

NONE, COVER, COUNT_OFF, CALL_OUT = range(4)
YOU, BOATMAN = 0, 1
GUARD_A, GUARD_B, INSPECTOR = 0, 1, 2

# (max HP, strike, special)
ALLIES = [(12, 4, COVER), (8, 3, CALL_OUT)]
# (max HP, beats); a beat is ("rally",) or ("hit", ally, damage)
# The two guards stand in front; the lead inspector is at the back (last).
ENEMIES = [
    (6, [("hit", YOU, 4), ("hit", BOATMAN, 4)]),
    (5, [("hit", BOATMAN, 3), ("hit", YOU, 3)]),
    (11, [("rally",), ("hit", BOATMAN, 8), ("hit", YOU, 4)]),
]
LEADER = INSPECTOR


def initial():
    return (0, tuple(a[0] for a in ALLIES), tuple(e[0] for e in ENEMIES), tuple(-2 for _ in ALLIES))


def screened(enemy_hp):
    return enemy_hp[LEADER] > 0 and any(hp > 0 for i, hp in enumerate(enemy_hp) if i != LEADER)


def outcome(state):
    if not any(hp > 0 for hp in state[1]):
        return "lost"
    if state[2][LEADER] <= 0 or not any(hp > 0 for hp in state[2]):
        return "won"
    return "ongoing"


def commands(state, ally):
    if state[1][ally] <= 0:
        return [None]
    out = [("strike", e) for e in range(len(ENEMIES)) if state[2][e] > 0]
    special = ALLIES[ally][2]
    if special == COVER:
        out += [("special", t) for t in range(len(ALLIES)) if t != ally and state[1][t] > 0]
    elif special == CALL_OUT and state[3][ally] != state[0] - 1:
        out += [("special", e) for e in range(len(ENEMIES)) if state[2][e] > 0]
    elif special == COUNT_OFF:
        out.append(("special", -1))
    return out


def joint(state):
    return list(itertools.product(*(commands(state, a) for a in range(len(ALLIES)))))


def step(state, chosen):
    round_, ally_hp, enemy_hp, used = state[0], list(state[1]), list(state[2]), list(state[3])
    coverer = covered = -1
    count_off = False
    called = [False] * len(ENEMIES)
    for i, c in enumerate(chosen):
        if ally_hp[i] <= 0 or c is None or c[0] != "special":
            continue
        used[i] = round_
        special = ALLIES[i][2]
        if special == COVER:
            coverer, covered = i, c[1]
        elif special == COUNT_OFF:
            count_off = True
        elif special == CALL_OUT:
            called[c[1]] = True
    for i, c in enumerate(chosen):
        if ally_hp[i] <= 0 or c is None or c[0] != "strike" or enemy_hp[c[1]] <= 0:
            continue
        damage = ALLIES[i][1] // 2 if c[1] == LEADER and screened(enemy_hp) else ALLIES[i][1]
        enemy_hp[c[1]] -= min(damage, enemy_hp[c[1]])
    if enemy_hp[LEADER] <= 0:
        enemy_hp = [0] * len(enemy_hp)
    else:
        for e, (_, beats) in enumerate(ENEMIES):
            if state[2][e] <= 0 or enemy_hp[e] <= 0:
                continue
            beat = beats[round_ % len(beats)]
            if beat[0] == "rally" or called[e] or ally_hp[beat[1]] <= 0:
                continue
            victim, damage = beat[1], beat[2]
            if covered == victim and coverer >= 0 and ally_hp[coverer] > 0:
                victim, damage = coverer, damage // 2
            if count_off:
                damage = max(0, damage - 1)
            ally_hp[victim] -= min(damage, ally_hp[victim])
    nxt = (round_ + 1, tuple(ally_hp), tuple(enemy_hp), tuple(used))
    return outcome(nxt), nxt


def fewest_rounds(keep_both=False, allow=lambda state, chosen: True, max_rounds=8):
    @lru_cache(None)
    def walk(state):
        if state[0] >= max_rounds:
            return 99
        best = 99
        for chosen in joint(state):
            if not allow(state, chosen):
                continue
            result, nxt = step(state, chosen)
            if keep_both and not all(hp > 0 for hp in nxt[1]):
                continue
            if result == "won":
                return 1
            if result == "ongoing":
                best = min(best, 1 + walk(nxt))
        return best

    return walk(initial())


def strikes_only(state, chosen):
    return all(c is None or c[0] == "strike" for c in chosen)


def first_in_sight():
    state, result = initial(), "ongoing"
    while result == "ongoing" and state[0] < 30:
        target = next(e for e in range(len(ENEMIES)) if state[2][e] > 0)
        result, state = step(state, tuple(None if hp <= 0 else ("strike", target) for hp in state[1]))
    return result, state[0]


def rush_the_lead():
    """Both go straight for the lead inspector while his guards still screen him."""
    state, result = initial(), "ongoing"
    while result == "ongoing" and state[0] < 30:
        target = LEADER if state[2][LEADER] > 0 else next(e for e in range(len(ENEMIES)) if state[2][e] > 0)
        result, state = step(state, tuple(None if hp <= 0 else ("strike", target) for hp in state[1]))
    return result, state[0]


def random_win_rate(games=5000, seed=1):
    rng = random.Random(seed)
    won = 0
    for _ in range(games):
        state, result = initial(), "ongoing"
        while result == "ongoing" and state[0] < 30:
            result, state = step(state, rng.choice(joint(state)))
        won += result == "won"
    return won / games


def report():
    print("fewest rounds to win:", fewest_rounds())
    print("fewest rounds with the boatman still up:", fewest_rounds(keep_both=True))
    print("strikes only:", fewest_rounds(allow=strikes_only),
          "with the boatman still up:", fewest_rounds(keep_both=True, allow=strikes_only))
    print("everyone strikes the first man in sight:", first_in_sight())
    print("everyone rushes the lead inspector:", rush_the_lead())
    print("random play win rate:", random_win_rate())


if __name__ == "__main__":
    report()
