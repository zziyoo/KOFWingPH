"""Dispatch stays separate from both the D2 ledger and ordinary package compilation."""
import csv
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
from lower import NORMAL, compile_probe, emit
from native import DOC, PIN, check, fixture


class LiteralDispatchTests(unittest.TestCase):
    def setUp(self):
        self.host = dict(engine=PIN, version="1.0", team="single", opt_in=True)

    def test_original_native_pairs_and_holds(self):
        with (DOC / "frames.csv").open(encoding="ascii") as f:
            rows = [{k: int(v) if v and k not in ("case", "path") else v
                     for k, v in r.items()} for r in csv.DictReader(f)]
        check(rows)
        rows[1]["v23"] = 0
        with self.assertRaises(ValueError):
            check(rows)

    def test_default_and_unproved_host(self):
        for field, value in [("engine", "other"), ("version", "1.1"), ("team", "turns"),
                             ("team", "simul"), ("opt_in", False)]:
            with self.subTest(field=field), self.assertRaises(ValueError):
                compile_probe(*fixture("first"), **{**self.host, field: value})
        old = emit("first", False)
        self.assertEqual([17, 18], old["Registered"])
        self.assertFalse(old["Linked"])
        self.assertEqual([], old["Blocks"][-2])

    def test_source_order_and_body_reads(self):
        for case in NORMAL:
            blocks = emit(case, True)["Blocks"]
            jumps = [r["Target"] for r in blocks[-2] if "Target" in r]
            self.assertEqual([18, 17] if case == "reverse" else [17, 18], jumps)
            self.assertEqual("v20", blocks[-1][0]["Source"])
            for k in (17, 18, 19):
                self.assertEqual("v21", blocks[k][0]["Source"])
                self.assertEqual([{"Key": "time", "Low": 0, "High": 0}], blocks[k][0]["When"])

    def test_no_dynamic_duplicate_dead_or_partial_program(self):
        st, cmd = fixture("first")
        for old, new in [
            ("value = 17", "value = Var(20)"),
            ("value = 17", "value = 17+0"),
            ("value = 17", "value = 17\nvalue = 18"),
            ("value = 18", "value = 888"),
            ("&& Alive", "&& !Alive"),
            ("&& Alive", "&& TeamMode = Single"),
            ("ignorehitpause = 0", "ignorehitpause = 1"),
            ("[Statedef 18]", "[Statedef 18]\n[Statedef 18]"),
            ("[Statedef 19]", "[Statedef 999]"),
            ("var(24) = Var(21)", "var(24) = Var(21)\n[State 18, more]\ntype = Null\ntrigger1 = 1"),
        ]:
            with self.subTest(change=new), self.assertRaises(ValueError):
                compile_probe(st.replace(old, new), cmd, **self.host)
        with self.assertRaises(ValueError):
            compile_probe(st, cmd.replace("value = 19", "value = Var(21)"), **self.host)
