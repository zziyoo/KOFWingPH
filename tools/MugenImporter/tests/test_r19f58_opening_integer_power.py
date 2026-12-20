import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from root_palette_bootstrap_acceptance import generate


class OpeningConfigurationIntegerPowerTests(unittest.TestCase):
    def test_actual_config_expression_stays_executable_through_unified_import(self):
        for suffix,base,exponent,comparison,upper in (("true","3","5","243","1"),("false","3","5","244","0"),
                ("signed","-2","5","-32","1"),("zero","0","0","1","1")):
            with self.subTest(case=suffix), tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-power-"+suffix)
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual([],report["gaps"])
                plan=json.loads((out/"source-object-plan.json").read_text())
                provider,=(p for p in plan["definitions"] if p["sourceId"]==94)
                value=provider["program"]["controllers"][0]["values"]["var(4)"]
                self.assertEqual(("binary","="),(value["kind"],value["value"]))
                computation,other=value["args"]
                self.assertEqual(("binary","**"),(computation["kind"],computation["value"]))
                self.assertEqual([base,exponent],[arg["value"] for arg in computation["args"]])
                self.assertEqual(("number",comparison),(other["kind"],other["value"]))
                reader,=(p for p in plan["definitions"] if p["sourceId"]==77)
                capture,=(c["values"]["var(6)"] for c in reader["program"]["controllers"] if "var(6)" in c["values"])
                self.assertEqual(["94","4","0",upper],[node["value"] for node in capture["args"]])
                proof,=(n for n in report["objectGraph"]["nodes"] if n["kind"]=="configuration-integer-power-equality")
                self.assertEqual(("var(4)","MUGEN 1.0"),(proof["slot"],proof["sourceDialect"]))

    def test_outside_source_dialect_atom_range_or_real_cadence_never_links(self):
        for suffix,reason in (("old","mugen 1.0"),("unknown","ikemenversion"),
                ("overflow","exponent"),("overflow-in-range-exponent","int32"),
                ("negative-exponent","exponent"),("float","integer literal"),
                ("computed","integer literal"),("min-token","signed literal"),("late","unconditional")):
            with self.subTest(case=suffix), tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-power-"+suffix)
                report=json.loads((out/"import-report.json").read_text())
                self.assertFalse((out/"source-object-plan.json").exists())
                stage,field=("native-root-integers","IntPersistIndex") if suffix in ("old","unknown") else (
                    "opening-palette-bootstrap","trigger" if suffix=="late" else "value")
                self.assertTrue(any(g.get("stage")==stage and g.get("field")==field and
                                    reason in g["reason"].lower() for g in report["gaps"]),report["gaps"])
