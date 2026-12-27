"""D13 evidence checks. The optional authorized inputs stay outside the tree."""
from copy import deepcopy
import json
import os
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
import command_branch_random as streams
import command_branch_source as source
from mugen_importer.expressions import parse_expression


def receipt():
    return json.loads((streams.DOC / "source.json").read_bytes())


class FirstHitChecks(unittest.TestCase):
    def test_ledger_does_not_promote_a_local_hit(self):
        op = receipt()
        self.assertFalse(op["dependencyClosed"] or op["finalLinked"])
        self.assertEqual(op["impactSha256"], source.digest(
            source.encode(json.loads((source.prior.DOC / "impact.json").read_bytes()))))

    def test_six_paired_windows_not_full_rounds(self):
        rows = json.loads((streams.DOC / "random.json").read_bytes())
        self.assertEqual(len(rows), 12)
        for name, end in streams.END.items():
            a, b = sorted((r for r in rows if r["case"] == name), key=lambda r: r["seat"])
            self.assertEqual([a["seat"], b["seat"]], [1, 2])
            for r in a, b:
                self.assertEqual(r["frames"], 386+end)
                self.assertEqual(r["draws"], sum(r["consumers"].values()))
                self.assertEqual(r["consumers"]["jab"], 4 if name.startswith("near") else 21)
                self.assertEqual(r["consumers"]["ratio"], r["frames"] - (7 if name in ("pause", "super") else 0))
                self.assertEqual(len(bytes.fromhex(r["coreSha256"])), 32)


@unittest.skipUnless(os.getenv("NEWKOF_D11_ARCHIVES") and os.getenv("NEWKOF_D13_NATIVE"),
                     "requires authorized archives and the D12 engine")
class PrivateFirstHitChecks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.paths = sorted(Path(os.environ["NEWKOF_D11_ARCHIVES"]).glob("*.zip"))
        cls.capture = Path(os.environ["NEWKOF_D13_NATIVE"])
        cls.actor, _, _, _, cls.peer = source.load(cls.paths)

    def test_staged_inputs_and_operand_receipt(self):
        self.assertEqual(source.review(self.paths, self.capture), receipt())

    def test_205_rejects_changed_hit_or_pause_policy(self):
        for field, value in (("pausetime", "0,0"), ("ground.type", "Low"), ("damage", "78")):
            trial = deepcopy(source.unique(self.actor, 205))
            cell, = [c for c in trial["controllers"][2]["expressions"] if c["field"] == field]
            cell["ast"] = parse_expression(value).document()
            old = source.unique(self.actor, 205)
            states = [trial if s == old else s for s in self.actor["states"]]
            with self.subTest(field=field), self.assertRaises(ValueError):
                source.close_strike(dict(self.actor, states=states), self.peer, {"jabBase": 78})

    def test_prejump_guard_and_reaction_must_have_actual_air(self):
        for n in (40, 41, 120, 130, 150, 5000, 5005):
            acts = [a for a in self.peer["actions"] if a["action"] != n]
            with self.subTest(n=n), self.assertRaises(ValueError):
                source.peer_air(dict(self.peer, actions=acts))
