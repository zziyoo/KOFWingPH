import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from root_palette_bootstrap_acceptance import generate


class SourceOwnedProjectionTests(unittest.TestCase):
    def test_pair_preserves_the_config_helpers_real_air_and_lowers_each_owned_flag(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/"case","input-preintro-config-projection-pair")
            report=json.loads((out/"import-report.json").read_text())
            self.assertEqual([],report["gaps"])
            sidecar=json.loads((out/"source-object-plan.json").read_text())
            provider,=(p for p in sidecar["definitions"] if p["sourceId"]==94)
            self.assertTrue(provider["presentation"])
            self.assertEqual(9905,provider["program"]["animation"])
            pair,=(c for c in provider["program"]["controllers"] if c["kind"]=="assertspecial")
            self.assertEqual({"invisible","noshadow"},set(pair["values"]))
            self.assertEqual("1",pair["condition"]["value"])
            self.assertTrue(any(edge["kind"]=="contains" and edge["target"].startswith("own-projection:")
                                for edge in report["objectGraph"]["edges"]))

    def test_global_partial_delayed_or_optional_pair_does_not_open_a_visible_config(self):
        for suffix,why in (("global","own"),("single","pair"),("late","unconditional"),("enabled","enabled")):
            with self.subTest(case=suffix),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-projection-"+suffix)
                report=json.loads((out/"import-report.json").read_text())
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertTrue(any(g.get("stage")=="opening-palette-bootstrap" and why in g["reason"].lower()
                                    for g in report["gaps"]),report["gaps"])

    def test_a_real_located_nested_child_does_not_get_the_direct_own_pair_contract(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            control=generate(root/"control","input-preintro-config-nested-projection-control")
            plan=json.loads((control/"source-object-plan.json").read_text())
            child,=(r for r in plan["spawnRules"] if r["targetDefinitionId"]=="object-96-714")
            self.assertEqual(("ParentTick","object-95-713",{"pauseMoveTime":1,"superMoveTime":2}),
                             (child["phase"],child["parentDefinitionId"],child["pauseClock"]))
            observed=generate(root/"tested","input-preintro-config-nested-projection-pair")
            report=json.loads((observed/"import-report.json").read_text())
            self.assertFalse((observed/"source-object-plan.json").exists())
            self.assertTrue(any(g.get("stage")=="object-body" and
                                "direct independently clocked" in g["reason"] for g in report["gaps"]))

    def test_the_same_own_state_must_not_reenter_via_an_authored_controller(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            control=generate(root/"control","input-preintro-config-direct-projection-pair")
            report=json.loads((control/"import-report.json").read_text())
            self.assertEqual([],report["gaps"])
            plan=json.loads((control/"source-object-plan.json").read_text())
            child,=(r for r in plan["spawnRules"] if r["targetDefinitionId"]=="object-96-714")
            self.assertEqual("GlobalTick",child["phase"])
            for kind in ("changestate","selfstate"):
                with self.subTest(kind=kind):
                    out=generate(root/kind,"input-preintro-config-direct-projection-"+kind)
                    observed=json.loads((out/"import-report.json").read_text())
                    self.assertFalse((out/"source-object-plan.json").exists())
                    self.assertTrue(any(g.get("stage")=="object-body" and
                                        "runtime state transition" in g["reason"] for g in observed["gaps"]),
                                    observed["gaps"])
