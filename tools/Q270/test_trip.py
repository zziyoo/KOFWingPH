from unittest import TestCase
import trip


def site(**overrides):
    # Original synthetic controller; the structure, not actual character values,
    # is the contract. Give two different owners the same state/line in tests.
    data = {
        "attr": "C, NA", "ground.type": "Trip", "guardflag": "L", "hitflag": "MAF",
        "damage": "ceil(7 * fvar(2))", "pausetime": "3, 6",
        "ground.velocity": "-2.25, -5.5", "ground.hittime": "9",
        "ground.slidetime": "8", "fall": "1",
        "fall.recover": "1", "fall.recovertime": "13", "yaccel": ".37",
        "guard.velocity": "-4 - (var(2) || var(3))",
    }
    data.update(overrides)
    return {"type": "hitdef", "file": "owned.cns", "line": 42,
            "entries": [("type", "HitDef"), ("trigger1", "Time = 0"), *data.items()]}


class SweepContract(TestCase):
    def test_dynamic_values_and_recoverability_are_preserved(self):
        result = trip.compile_hitdef(site())
        self.assertEqual(result["fields"]["damage"]["kind"], "call")
        self.assertEqual(result["fields"]["damage"]["value"], "ceil")
        self.assertEqual(result["fields"]["guard.velocity"]["kind"], "binary")
        self.assertEqual(result["fields"]["fall.recovertime"]["value"], "13")
        self.assertEqual(len(result["fields"]["ground.velocity"]), 2)
        self.assertNotIn("air.velocity", result["fields"])

    def test_explicit_guard_and_energy_are_not_defaulted(self):
        result = trip.compile_hitdef(site(**{"fall.recover": "0",
            "getpower": "43, 21", "guard.pausetime": "4, 5"}))
        self.assertEqual(result["fields"]["fall.recover"]["value"], "0")
        self.assertEqual([n["value"] for n in result["fields"]["getpower"]], ["43","21"])
        self.assertEqual([n["value"] for n in result["fields"]["guard.pausetime"]], ["4","5"])
        self.assertNotIn("givepower",result["fields"])

    def test_missing_or_wrong_trip_fields_refused(self):
        for key in ("fall.recover", "ground.velocity", "yaccel"):
            row=site()
            row["entries"]=[pair for pair in row["entries"] if pair[0]!=key]
            with self.subTest(key=key), self.assertRaises(ValueError):
                trip.compile_hitdef(row)
        for values in ({"ground.type":"High"},{"ground.velocity":"-2"},
                       {"p2stateno":"777"},{"fall":"0"},{"guardflag":"MA"}):
            with self.subTest(values=values), self.assertRaises(ValueError):
                trip.compile_hitdef(site(**values))

    def test_duplicate_parameter_is_rejected(self):
        row=site()
        row["entries"].append(("damage","99"))
        with self.assertRaises(ValueError):
            trip.compile_hitdef(row)

    def test_sweep_selection_is_local_and_skips_non_trip(self):
        rows = [
            {"number": 451, "controllers": [site()]},
            {"number": 452, "controllers": [site(**{"ground.type": "High"})]},
            {"number": 453, "controllers": [site()]},
        ]
        self.assertEqual(trip.select_sweeps({"states": rows}, [452,451]), [451])
        self.assertEqual(trip.select_sweeps({"states": rows}, [453]), [453])

    def test_ambiguous_and_nonexistent_state_is_refused(self):
        row={"number": 451, "controllers": [site()]}
        for bank, entries in (([row,row],[451]),([row],[452]),([row],[451,451])):
            with self.subTest(entries=entries), self.assertRaises(ValueError):
                trip.select_sweeps({"states":bank}, entries)

    def test_point_hurtbox_preserved_in_native_inclusive_scope_only(self):
        from mugen_importer.state200 import collision_boxes
        action={"frames":[{}],"collisions":[
            {"before_frame":0,"source":"Clsn2: 2"},
            {"before_frame":0,"source":"Clsn2[0] = -10,1,-10,1"},
            {"before_frame":0,"source":"Clsn2[1] = 2,4,2,9"},
        ]}
        with self.assertRaises(ValueError):
            collision_boxes(action,2,normalize_edges=True)
        self.assertEqual(collision_boxes(action,2,normalize_edges=True,allow_degenerate=True),
                         [[[-10,1,-10,1],[2,4,2,9]]])
