"""Check the actual private compile product against independently inspected source facts."""
import json
import os
from pathlib import Path
import unittest


class ImageTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data = json.loads(Path(os.environ["NEWKOF_S3_PROGRAM"]).read_bytes())

    def test_real_duel_states_and_shared_animations(self):
        states = self.data["states"]
        expected = {190, 5900, 120, 130, 131, 140, 150, 151, 152, 153, 200, 205, 215, 230, 231,
                    232, 260, 265, 430, 5000, 5010, 5020, 5030, 5070, 5071, 5100, 5101, 5110,
                    5120, 5150, 180, 181, 182, 8000, 12000, 20000}
        self.assertEqual(set(), expected - set(map(int, states)))
        self.assertEqual(200, states["205"]["anim"])
        for state in range(600, 640, 5):
            self.assertEqual(600, states[str(state)]["anim"])
        self.assertTrue({700, 800, 1000, 9000, 9001}.isdisjoint(map(int, states)))
        self.assertIs(self.data["hidden"], True)

    def test_attack_boxes_are_element_local(self):
        air = self.data["air"]
        self.assertIn("215", air)
        self.assertEqual([1, 2, 2, 1, 2, 3, 4, 4, 4, 4], air["215"]["ticks"])
        self.assertEqual([[]] * 4 + [[[15, -91, 57, -37]]] * 2 + [[]] * 4, air["215"]["attack"])
        self.assertEqual([[-3, -120, 19, -98], [-13, -104, 26, 0]], air["0"]["hurt"][0])
        self.assertEqual([[-8, -40, 77, -9]], air["430"]["attack"][4])
        self.assertEqual([[4, -52, 43, -12]], air["430"]["attack"][5])

    def test_command_and_attack_bodies_remain_dynamic(self):
        states = self.data["states"]
        self.assertIn("205", states)
        hit, = [r for r in states["205"]["rows"] if r["op"] == "hitdef"]
        self.assertEqual(("ST@431", "ceil"), (hit["site"], hit["args"]["damage"]["value"]))
        self.assertEqual("0,1", hit["fields"]["pausetime"])
        self.assertEqual({"x+a", "z"}, {c["pattern"] for c in self.data["commands"] if c["name"] == "a+b"})
        self.assertEqual(47, len(self.data["commands"]))

    def test_single_image_retains_all_dispatch_winners_even_when_denied(self):
        rows = self.data["dispatch"]
        self.assertEqual(42, len(rows))
        lines = [int(row["site"].split("@")[1]) for row in rows]
        self.assertEqual(sorted(set(lines)), lines)
        self.assertTrue(all(r["op"] == "changestate" and r["guard"] and r["value"]["kind"] == "number"
                            for r in rows))
        targets = {line: int(r["value"]["value"]) for line, r in zip(lines, rows, strict=True)}
        self.assertEqual([2100, 1000, 800, 700, 195], [targets[k] for k in (477, 653, 708, 755, 1086)])

    def test_effect_lifetimes_come_from_air(self):
        timing = self.data["effectTicks"]
        self.assertEqual([13, 13, 14, 13, 19, 24, 38],
                         [sum(timing[str(i)]) for i in (7000, 7001, 7100, 7101, 7300, 7301, 7650)])
        self.assertEqual([-1], timing["4000"])
        self.assertEqual([1], timing["4102"])


if __name__ == "__main__":
    unittest.main()
