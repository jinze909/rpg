"""Guards the M02 warehouse fight numbers that M02WarehouseFightTests also asserts."""
import re
import unittest
from pathlib import Path

from tools.gameplay import m02_warehouse_fight_sim as sim

SOURCE = Path(__file__).resolve().parents[2] / "Assets/Game/Runtime/Story/Main/M02/M02WarehouseFight.cs"


class M02WarehouseFightSimTests(unittest.TestCase):
    def test_numbers_match_the_csharp_rules(self):
        text = SOURCE.read_text(encoding="utf-8")
        allies = [(int(hp), int(strike)) for hp, strike in
                  re.findall(r'RpgSkirmishAlly\("[^"]+", (\d+), (\d+),', text)]
        self.assertEqual(allies, [(hp, strike) for hp, strike, _ in sim.ALLIES])
        enemies = [int(hp) for hp in re.findall(r'RpgSkirmishEnemy\("[^"]+", (\d+),', text)]
        self.assertEqual(enemies, [hp for hp, _ in sim.ENEMIES])

    def test_a_careless_fight_is_lost_and_a_careful_one_keeps_everyone_up(self):
        self.assertEqual(sim.first_in_sight(), ("lost", 3))
        self.assertEqual(sim.fewest_rounds(keep_both=True), 5)
        self.assertEqual(sim.fewest_rounds(keep_both=True, allow=sim.strikes_only), 99)
        self.assertEqual(sim.fewest_rounds(allow=sim.strikes_only), 5)


if __name__ == "__main__":
    unittest.main()
