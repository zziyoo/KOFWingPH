"""Integration with the existing importer CLI. The authorized archive stays private."""
from collections import Counter
from copy import deepcopy
from hashlib import sha256
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

from mugen_importer.combat import archive_inputs
from mugen_importer.root_throw_site import compile_site
from mugen_importer.root_throw_real import _action, _entry, _program, compile_real
from mugen_importer.source_ir import build_ir, selected_state


ROOT = Path(__file__).resolve().parents[3]
PRIVATE_ZIP = os.environ.get("R19_ROOT_THROW_ARCHIVE")
REPORT = ROOT / "docs/r19-root-throw-real/compiler.json"


@unittest.skipUnless(PRIVATE_ZIP, "requires an authorized local root-throw archive")
class RealArchiveThrowTests(unittest.TestCase):
    def test_import_actual_source_beyond_one_bind_site(self):
        archive = Path(PRIVATE_ZIP)
        inputs, air, gaps, meta = archive_inputs(archive)
        self.assertFalse(gaps)
        ir = build_ir(inputs, air)
        for state in (1500, 1501, 1502, 1406, 5100, 5101, 5110, 5120, 5150):
            selected_state(ir, state)
        witness = compile_site(archive, ROOT / "docs/r19-root-throw-contracts/native")
        self.assertEqual(58, witness["evidence"]["observations"])
        self.assertFalse(witness["runtimeComplete"])
        with tempfile.TemporaryDirectory() as temp:
            output = Path(temp) / "route.json"
            proc = subprocess.run([sys.executable, "-m", "mugen_importer.root_throw",
                                   str(archive), str(output), "--root-throw-1500", "--hidden"],
                                  capture_output=True, text=True)
            self.assertEqual(0, proc.returncode, proc.stderr)
            data = output.read_bytes()
            self.assertEqual(sha256(data).hexdigest(), json.loads(REPORT.read_bytes())["imageSha256"])
            self.assertNotIn(b"\r", data)
            self.assertTrue(data.startswith(b"{") and data.endswith(b"}\n"))
            other = Path(temp) / "entry.json"
            second = subprocess.run([sys.executable, "-m", "mugen_importer", str(archive), str(other),
                                     "--root-throw-1500", "--hidden"], capture_output=True, text=True)
            self.assertEqual(0, second.returncode, second.stderr)
            self.assertEqual(data, other.read_bytes())
            result = json.loads(data)
        self.assertIs(result["Hidden"], True)
        self.assertEqual(meta["zipSha256"], result["Source"]["ArchiveSha256"])
        self.assertEqual(witness["siteSha256"], result["Source"]["SiteSha256"])
        route = result["Route"]
        self.assertEqual([1500, 1501, 1502, 1406, 5100],
                         [route[k] for k in ("Hit", "Action", "Borrowed", "Transfer", "Own")])
        self.assertEqual([40, 90, 85, 101, 151, 185], [route[k] for k in (
            "Startup", "Width", "Offset", "PaymentTick", "TransferTick", "EndTick")])
        self.assertEqual((3, 35, 105*256), (route["Active"], route["Recovery"], route["Range256"]))
        self.assertEqual((19, 17, 29), (result["Entry"]["Element"], result["Payment"]["Element"],
                                        result["Sequence"]["TargetElement"]))
        self.assertEqual([1503, 1504, 101, 5052], [result["Sequence"][k] for k in (
            "Borrowed", "BorrowedNext", "BorrowedAt", "Flight")])
        self.assertEqual([1, 2, 4], [result["Motion"][k] for k in ("XScale", "PauseModulus", "GravityAfter")])
        self.assertEqual([4, 19, 30, 3, 27], [route["RecoveryBody"][k] for k in (
            "FloorTicks", "BounceTicks", "DownTicks", "DeadTicks", "RiseTicks")])
        self.assertEqual(8, len(result["Events"]))
        self.assertEqual(17, len(result["Animations"]))
        self.assertEqual(11, len(result["Payment"]["Defense"]))

    def test_missing_duplicate_misowned_or_unproved_operands_fail_before_link(self):
        archive = Path(PRIVATE_ZIP)
        inputs, air, _, meta = archive_inputs(archive)
        ir = build_ir(inputs, air)
        proof = compile_site(archive, ROOT / "docs/r19-root-throw-contracts/native")
        for fault in ("missing", "duplicate", "library", "extraBindWindow", "timing", "flight",
                      "defense", "selector", "helper", "geometry", "wrongCondition", "scale"):
            # Mutate only the parsed in-memory test copy. No source snippets are written.
            with self.subTest(fault=fault):
                test = {**ir, "states": list(ir["states"])}
                entry = selected_state(ir, 1500)
                if fault == "missing":
                    test["states"].remove(selected_state(test, 5101))
                elif fault == "duplicate":
                    test["states"].append(entry)
                elif fault == "library":
                    test["states"][ir["states"].index(entry)] = {**entry, "file": ""}
                elif fault == "extraBindWindow":
                    forged = deepcopy(proof)
                    forged["controller"]["time"] = 2
                    with self.assertRaises(ValueError):
                        _program(test, meta, forged)
                    continue
                elif fault in ("timing", "geometry"):
                    act = _action(ir, 1500)
                    changed = deepcopy(act)
                    if fault == "timing":
                        changed["frames"][18]["time"] = 0
                    else:
                        changed["collisions"].clear()
                    test["actions"] = [changed if a is act else a for a in ir["actions"]]
                elif fault == "scale":
                    test["otherSections"] = deepcopy(ir["otherSections"])
                    next(s for s in test["otherSections"] if s["title"] == "size")["entries"].append(("xscale", "2"))
                else:
                    number, ordinal = {"flight": (1406, 9), "defense": (-2, 9), "selector": (1501, 12),
                                       "helper": (1500, 4), "wrongCondition": (1500, 4)}[fault]
                    original = selected_state(ir, number)
                    changed = deepcopy(original)
                    row = changed["controllers"][ordinal]
                    if fault == "selector":
                        row["receiverStateTransfer"]["id"] = 4
                    elif fault == "helper":
                        row["type"] = "helper"
                    else:
                        row["condition"] = None
                    test["states"][ir["states"].index(original)] = changed
                with self.assertRaises(ValueError):
                    _program(test, meta, proof)


class RootThrowCompilerBoundaries(unittest.TestCase):
    def test_opt_in_pair_and_unknown_zip_fail_closed(self):
        with tempfile.TemporaryDirectory() as temp:
            fake = Path(temp) / "unused.bin"
            for flags in ({}, {"hidden": True}, {"root_throw_1500": True},
                          {"root_throw_1500": 1, "hidden": True}):
                with self.subTest(flags=flags), self.assertRaisesRegex(ValueError, "opt-in"):
                    compile_real(fake, **flags)
            fake.write_bytes(b"wrong archive")
            with self.assertRaisesRegex(ValueError, "archive"):
                compile_real(fake, hidden=True, root_throw_1500=True)

    def test_cli_requires_both_switches_and_never_writes_on_failure(self):
        with tempfile.TemporaryDirectory() as temp:
            bad = Path(temp) / "invalid.zip"
            bad.write_bytes(b"unrecognized")
            out = Path(temp) / "not-created"
            for args in (["--root-throw-1500"], ["--hidden"], ["--root-throw-1500", "--hidden"]):
                with self.subTest(args=args):
                    proc = subprocess.run([sys.executable, "-m", "mugen_importer.root_throw", str(bad),
                                           str(out), *args], capture_output=True, text=True)
                    self.assertNotEqual(0, proc.returncode)
                    self.assertIn("requires both" if len(args) == 1 else "unexpected input archive", proc.stderr)
                    self.assertFalse(out.exists())

    def test_inclusive_geometry_uses_mirrored_standing_boxes_and_only_hitdef_element(self):
        # Authored geometry differs from the private ZIP, including its clock and width.
        state = {"number": 76, "entries": [("anim","76")], "controllers": [None]*4}
        trigger = {"kind": "legacy-animelem", "value": "=",
                   "args": [{"kind": "number", "value": str(n), "args": []} for n in (2,0)]}
        from mugen_importer.expressions import parse_expression
        gate = parse_expression("!(p2stateno=[82,93])").document()
        values = dict(priority="2,Miss", attr="S,ST", hitflag="M", p2facing="1", fall="1",
                      numhits="0", id="11", p1stateno="110", p2stateno="220")
        values.update({"fall.recover":"0", "guard.dist":"0"})
        state["controllers"].append(dict(type="hitdef", entries=list(values.items()),
                                         condition={"kind":"group","value":"&&","args":[gate,trigger]}))
        def action(n, kind, durations, i, box):
            return dict(action=n, loop_start=None, frames=[dict(time=t, flip="") for t in durations],
                        collisions=[dict(before_frame=i, source=f"Clsn{kind}: 1"),
                                    dict(before_frame=i, source=f"Clsn{kind}[0] = {box}")])
        ir = dict(actions=[action(0,2,[9],0,"-7,-50,12,4"), action(76,1,[3,4,7],1,"1,-12,32,0")])
        _, route, _ = _entry(ir, state, {"XScale": 1}, 0)
        self.assertEqual([3,4,7,44*256], [route[k] for k in ("Startup","Active","Recovery","Range256")])

    def test_published_inventory_contains_no_program_or_original_text(self):
        report = json.loads(REPORT.read_bytes())
        self.assertFalse(report["runtimeComplete"])
        self.assertTrue(report["hidden"])
        self.assertFalse(report["compilerOrderCertified"])
        self.assertEqual(64, len(report["imageSha256"]))
        self.assertTrue(set(report).isdisjoint({"Route", "Animations", "Payment", "Entry", "Events"}))
        counts = Counter()
        for group in report["inventory"]:
            for i, (ordinal, line, kind, category) in enumerate(group["controllers"]):
                self.assertEqual(i, ordinal)
                self.assertGreater(line, group["line"])
                self.assertRegex(kind, "^[a-z0-9]+$")
                counts[category] += 1
        self.assertEqual(report["totals"], counts)
        self.assertEqual(8, counts["signal"])
        self.assertEqual(241, sum(counts.values()))
