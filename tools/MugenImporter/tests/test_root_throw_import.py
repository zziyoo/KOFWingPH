import json
from pathlib import Path
import unittest

from mugen_importer.root_throw import compile_pair, parse_pair

FIXTURE = Path(__file__).resolve().parents[2] / "R19RootThrowImport/fixtures"


class RootThrowCompilerTests(unittest.TestCase):
    def setUp(self):
        self.src = json.loads((FIXTURE / "pair.json").read_bytes())

    def test_two_distinct_banks_link_local_and_receiver_edges(self):
        pair = compile_pair(self.src)
        self.assertEqual(pair, json.loads((FIXTURE / "linked.json").read_bytes()))
        self.assertEqual(pair["Left"]["Entry"]["P2"], pair["Right"]["Own"]["Rise"])
        self.assertEqual(pair["Right"]["Entry"]["P2"], pair["Left"]["Own"]["Rise"])
        self.assertNotEqual(pair["Left"]["Transfer"]["Number"], pair["Right"]["Transfer"]["Number"])

    def test_ids_and_names_are_not_dispatch_keys(self):
        for i, root in enumerate(self.src["roots"]):
            root["bank"] = f"bank{i}"
            for state in root["states"].values():
                state["number"] += 9123
        pair = compile_pair(self.src)
        self.assertEqual(pair["Right"]["Entry"]["P2"], 9456)
        self.assertEqual(pair["Left"]["Own"]["Landing"], 9142)

    def test_unknown_paths_rejected(self):
        for key, value in [("p2", "unknown"), ("p1", "sent"), ("attr", "S,NT"),
                           ("damage", 1), ("type", "Projectile"), ("startup", True)]:
            with self.subTest(key=key):
                self.setUp()
                self.src["roots"][0]["states"]["grab"][key] = value
                with self.assertRaises(ValueError):
                    compile_pair(self.src)

    def test_closed_graph(self):
        for change in (
            lambda s: s.update(extra=dict(type="Helper", number=2000)),
            lambda s: s["held"].update(number=205),
            lambda s: s["held"].update(escape=42),
            lambda s: s["land"].update(slot="other"),
            lambda s: s["act"]["controllers"].reverse(),
            lambda s: s["act"]["controllers"][0].update(time=5),
            lambda s: s["act"]["controllers"][1].update(value=20),
            lambda s: s["act"]["controllers"][1].update(at=4),
            lambda s: s["act"]["controllers"][2].update(value="grab"),
        ):
            self.setUp()
            change(self.src["roots"][0]["states"])
            with self.assertRaises(ValueError):
                compile_pair(self.src)

    def test_hidden_pair_only(self):
        for key, value in [("hidden", False), ("roots", self.src["roots"] * 2), ("round", 0),
                           ("roots", [self.src["roots"][0]] * 2), ("spawn", 400)]:
            with self.assertRaises(ValueError):
                compile_pair(dict(self.src, **{key: value}))
        with self.assertRaises(ValueError):
            parse_pair('{"hidden":false,"hidden":true}')
