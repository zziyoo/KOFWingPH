"""D12 archive, arithmetic, neutral and native fallback guards."""
from copy import deepcopy
import json
import os
from pathlib import Path
import sys
import unittest

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE / "literal_dispatch"))
import command_impact_source as source
from mugen_importer.expressions import parse_expression


def published():
    return json.loads((source.DOC / "impact.json").read_bytes())


class ImpactChecks(unittest.TestCase):
    def test_early_float_promotion_must_not_round_up_a_hit(self):
        def parse(expr):
            return source.integer_damage(dict(expressions=[dict(field="damage", ast=parse_expression(expr).document())]))

        self.assertEqual(parse("45*var(9)/100"), ("/", ("*", 45, ("var", 9)), 100))
        for expr in ("45.0*var(9)/100", "45*var(9)/100.0", "45*var(9)/100,45*var(9)/1000.0"):
            with self.subTest(expr=expr), self.assertRaises(ValueError):
                parse(expr)

    def test_no_claim_on_archive_import_or_aggregate_coverage(self):
        op = published()
        self.assertFalse(op["dependencyClosed"] or op["finalLinked"])
        for ratio, hit, guard in ((95, 106, 10), (96, 107, 10), (105, 117, 11)):
            self.assertEqual(op["damageBase"] * ratio // op["hitDivisor"], hit)
            self.assertEqual(op["damageBase"] * ratio // op["guardDivisor"], guard)

    def test_pre_move_damping_is_independent_of_post_move_friction(self):
        op = published()
        for start, sign, end in ((20, 1, 50.95014), (-60, -1, -90.95015)):
            positions = list(source.push(op, start, sign))
            self.assertEqual(len(positions), 10)
            self.assertEqual(positions[-1], source.f32(end))
            delayed = list(source.push(dict(op, jabSlideTime=10), start, sign))
            self.assertEqual(delayed[:-1], positions[:-1])
            self.assertGreater((delayed[-1] - positions[-1]) * sign, 0)


@unittest.skipUnless(os.getenv("NEWKOF_D11_ARCHIVES") and os.getenv("NEWKOF_D12_CAPTURE"),
                     "private D11 archives and native capture not configured")
class PrivateImpactChecks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.capture = Path(os.environ["NEWKOF_D12_CAPTURE"])
        cls.inputs = source.shot.load(sorted(Path(os.environ["NEWKOF_D11_ARCHIVES"]).glob("*.zip")))
        cls.ir, _, _, _, cls.peer = cls.inputs

    def test_fallback_jab_prefix_and_operand_reproduction(self):
        op = source.generate(self.inputs, self.capture)
        self.assertEqual(op, published())
        for side in (1, 2):
            source.verify_prefix(self.capture / f"parent{side}/trace.gz", self.ir, op, side)

    def test_jab_scale_power_and_shot_timing_or_removal_drift_rejected(self):
        for n, name, value in ((200, "givepower", "1,1"), (200, "damage", "100"),
                               (200, "ground.velocity", "-5"), (1100, "projremove", "0"),
                               (1100, "guard.pausetime", "0,12"), (1100, "pausetime", "12,0"),
                               (1100, "guard.sparkno", "S8003"), (1100, "getpower", "100,100")):
            row = deepcopy(source.unique(self.ir, n))
            field, = [f for f in row["controllers"][2]["expressions"] if f["field"] == name]
            field["ast"] = parse_expression(value).document()
            trial = dict(self.ir, states=[row])
            with self.subTest(n=n, field=name), self.assertRaises(ValueError):
                (source.jab if n == 200 else source.impact)(trial)

    def test_stale_gate_and_missing_reaction_rejected(self):
        for index in (12, 148, 149, 150, 160, 185):
            seq = deepcopy(source.unique(self.ir, -2))
            policy = seq["controllers"][index-1]["semantics"]
            policy["ignorehitpause"] = str(1-int(policy["ignorehitpause"]))
            with self.subTest(index=index), self.assertRaises(ValueError):
                source.check_meter(dict(states=[seq]))
        for n in (5010, 5012, 150):
            actions = [a for a in self.peer["actions"] if a["action"] != n]
            with self.subTest(n=n), self.assertRaises(ValueError):
                source.peer_response(self.ir, dict(self.peer, actions=actions))
        for n in (5000, 5001, 150):
            with self.subTest(n=n), self.assertRaises(ValueError):
                source.peer_response(self.ir, dict(self.peer, states=self.peer["states"] + [dict(number=n)]))
