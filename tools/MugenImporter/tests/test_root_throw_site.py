"""The authored parser sample is deliberately different from the private character."""
from copy import deepcopy
import json
from pathlib import Path
import tempfile
from types import SimpleNamespace
import unittest

from mugen_importer import root_throw_site as site
from mugen_importer.combat import SourceInputs
from mugen_importer.source_ir import build_ir
from mugen_importer.source_target_bind import prove_root_site


DOCS = Path(__file__).resolve().parents[3] / "docs"
NATIVE = DOCS / "r19-root-throw-contracts/native"
PUBLISHED = DOCS / "r19-root-throw-import/site.json"


def authored(*, pos="-37, -11", guard="time=0", extra="", prefix=3):
    header = "[StateDef 1501]\nphysics = s\nmovetype = a\ntype = s\n"
    placeholder = "[State slot, empty]\ntype=null\ntrigger1=0\n"
    body = f"[State slot, test]\ntype=targetbind\ntrigger1={guard}\npos={pos}\n{extra}"
    src = SourceInputs({"own.cns": header + placeholder*prefix + body},
                       info={"stateCompilerMembers": ["own.cns"]})
    return build_ir(src, "")


class SourceRootThrowSiteTests(unittest.TestCase):
    def test_lowering_reads_authored_axes_without_changing_helper_acceptance(self):
        ir = authored()
        untouched = deepcopy(ir)
        _, row, controller = site._lower(ir)
        self.assertEqual(ir, untouched)
        self.assertEqual(controller, dict(state=1501, ordinal=3, triggerTime=0,
                                          id=-1, index=-1, time=1, x=-37, y=-11,
                                          persistent=1, ignoreHitPause=False))
        self.assertEqual("unresolved", row["receiverBinding"]["status"])
        with self.assertRaisesRegex(ValueError, "explicit"):
            prove_root_site(SimpleNamespace(target_bind_runtime=True), row, 1501)
        self.assertEqual(42, site._lower(authored(pos="42, 1"))[2]["x"])

    def test_conditional_or_dynamic_site_is_not_admitted(self):
        for guard in ("time=1", "time<=0", "time=0&&ctrl", "1", "var(1)=0"):
            with self.subTest(guard=guard), self.assertRaises(ValueError):
                site._lower(authored(guard=guard))
        for extra in ("trigger1=0", "triggerall=1", "trigger2=1", "time=1", "time=-1",
                      "ID=-1", "index=0", "redirectid=1", "ignorehitpause=1", "persistent=0",
                      "pos=1,2", "type=targetbind", "unsupported=1"):
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                site._lower(authored(extra=extra))
        for pos in ("0", "1,2,3", "1+2,0", "1.5,0", "var(1),2", "2147483648,0"):
            with self.subTest(pos=pos), self.assertRaises(ValueError):
                site._lower(authored(pos=pos))

    def test_ambiguous_origin_or_changed_order_is_not_admitted(self):
        with self.assertRaises(ValueError):
            site._lower(authored(prefix=2))
        for fault in ("scope", "duplicate", "multiple", "axes", "ast"):
            ir = authored()
            state = ir["states"][0]
            if fault == "scope":
                ir["sourceInfo"]["stateCompilerMembers"] = ["other.cns"]
            elif fault == "duplicate":
                ir["states"].append(deepcopy(state))
            elif fault == "multiple":
                state["controllers"].append(deepcopy(state["controllers"][-1]))
            elif fault == "axes":
                state["headerAxes"]["movetype"]["value"] = "H"
            elif fault == "ast":
                state["controllers"][-1]["condition"]["value"] = ">"
            with self.subTest(fault=fault), self.assertRaises(ValueError):
                site._lower(ir)

    def test_unknown_archive_or_witness_cannot_issue_a_fragment(self):
        with tempfile.TemporaryDirectory() as directory:
            bad = Path(directory) / "archive.zip"
            bad.write_bytes(b"test input")
            with self.assertRaisesRegex(ValueError, "archive"):
                site.compile_site(bad, NATIVE)
            with self.assertRaisesRegex(ValueError, "evidence"):
                site._read(bad, site.RECEIPT)

    def test_published_fingerprint_and_all_native_cases(self):
        fragment = json.loads(PUBLISHED.read_bytes())
        digest = fragment.pop("siteSha256")
        self.assertEqual("4f78a8dd77a92114e85a34e9a30551dd21f5d15ad71fb79d9f73a04eb1de6345", digest)
        self.assertEqual(digest, site.site_digest(fragment))
        self.assertIs(False, fragment["runtimeComplete"])
        receipt = json.loads((DOCS/"r19-e20-five-case/standard-receipt.json").read_bytes())
        original, = [c for c in receipt["cases"] if c["archiveSha256"] == site.ARCHIVE]
        self.assertEqual(original["definitionSha256"], site.DEFINITION)
        self.assertEqual([site.ARCHIVE, site.DEFINITION, site.SOURCE],
                         [fragment[k] for k in ("archiveSha256", "definitionSha256", "sourceSha256")])
        proof = site._observe(NATIVE, fragment["controller"])
        self.assertEqual((38, 58), (proof["cases"], proof["observations"]))
        self.assertEqual({**proof, "sourceMember": 2, "stateLine": 5418, "line": 5442,
                          "implicitSelector": True, "implicitDuration": True}, fragment["evidence"])

    def test_wrong_root_owner_pending_selector_and_release_are_rejected(self):
        ctrl = json.loads(PUBLISHED.read_bytes())["controller"]
        intact = [json.loads(line) for line in (NATIVE/"edge0.jsonl").read_bytes().splitlines()]
        self.assertEqual(1, site._match(intact, ctrl))
        for tag, tick, seat, field, replacement in (
                ("acquire", 94, 0, 28, [57, 513, 1, 1500]), ("bind", 95, 0, 2, 1),
                ("bind", 95, 0, 16, [57, 58]), ("bind", 95, 0, 20, True),
                ("bound", 95, 1, 5, 1), ("bound", 95, 1, 17, 51), ("bound", 95, 1, 15, 2),
                ("end", 94, 1, 18, False), ("end", 95, 1, 14, -1), ("end", 96, 1, 14, 56)):
            rows = deepcopy(intact)
            row, = [r for r in rows if r[:3] == [tick, tag, seat]]
            row[field] = replacement
            with self.subTest(tag=tag, tick=tick, field=field), self.assertRaises(ValueError):
                site._match(rows, ctrl)
        for field, value in (("id", 1500), ("index", 0), ("time", 2), ("ignoreHitPause", True),
                             ("persistent", 0), ("triggerTime", 1), ("x", 40), ("y", 1)):
            with self.subTest(field=field), self.assertRaises(ValueError):
                site._match(intact, {**ctrl, field: value})
        with self.assertRaises(ValueError):
            site._match(intact, site._lower(authored())[2])
        with self.assertRaises(ValueError):
            site._match([r for r in intact if r[1] != "bound"], ctrl)


if __name__ == "__main__":
    unittest.main()
