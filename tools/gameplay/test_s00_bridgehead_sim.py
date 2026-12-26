"""Guards the S00 bridgehead tuning that S00BridgeheadTutorialRulesTests also asserts."""
import unittest

from tools.gameplay import s00_bridgehead_sim as sim


class S00BridgeheadSimTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rules = sim.Rules(sim.load_tuning())

    def test_tuning_reads_the_asset(self):
        t = sim.load_tuning()
        self.assertEqual(t["hero_hp"], 10)
        self.assertEqual(t["enemy_hp"], (7, 7, 7))
        self.assertEqual((t["hero_attack"], t["off_balance_bonus"], t["shield_reduction"]), (2, 5, 5))
        self.assertEqual(t["damage"][sim.SWAY], 6)
        self.assertEqual(len(t["script"]), 8)

    def test_every_turn_start_can_still_win(self):
        g = sim.graph(self.rules)
        self.assertEqual(len(g), 2084)
        self.assertEqual(sum(len(e) for e in g.values()), 7037)
        self.assertEqual(set(g) - sim.winnable(g), set(), "a retry from a turn start must never be a lost cause")

    def test_attacking_alone_never_wins(self):
        self.assertFalse(sim.ever_winnable(self.rules, 0b001))
        self.assertEqual(sim.attack_only_deaths(self.rules), (0, {5: 228, 6: 24}))

    def test_there_is_more_than_one_way_to_win(self):
        self.assertEqual(sim.shortest_win(self.rules), 7)
        self.assertEqual({h: sim.count_wins(self.rules, h) for h in (6, 7, 8, 9, 10, 12)},
                         {6: 0, 7: 3, 8: 6, 9: 141, 10: 407, 12: 7723})
        # Taking the sway to land a blow can still win, at a price in HP.
        self.assertEqual(sim.count_wins(self.rules, 8, 0b011), 1)
        self.assertEqual(sim.count_wins(self.rules, 12, 0b011), 2158)
        self.assertEqual(sim.count_wins_using_shield_and_steady(self.rules, 12), 5564)
        (line, hp), = sim.enumerate_wins(self.rules, 8, 0b011)
        self.assertEqual(hp, 3)

    def test_preview_reader_wins_in_seven(self):
        outcome, state, chosen = sim.play(self.rules, sim.beginner)
        self.assertEqual((outcome, state[0], state[1]), ("win", 7, 9))
        self.assertEqual(chosen, [(0, 0), (1, -1), (0, 0), (2, -1), (0, 1), (1, -1), (0, 2)])


if __name__ == "__main__":
    unittest.main()
