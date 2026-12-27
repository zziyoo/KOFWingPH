"""Run with R19_ROOT_THROW_ARCHIVE pointing to the local authorized ZIP."""
import json
import os
from pathlib import Path
import unittest
from unittest.mock import patch
from zipfile import ZipFile

if __package__:
    from . import source
else:
    import source


class OrderTests(unittest.TestCase):
    def test_equal_rank_collision_has_no_stable_winner(self):
        files = {k: "" for k in ("CMD", "ST", "ST0", "ST1", "ST2", "STCOMMON")}
        files["ST"] = files["ST0"] = "[Statedef 73]\ntype = S\n"
        raw = source.build_ir(source.SourceInputs(files, info={
            "definitionMember": "DEF", "stateCompilerMembers": list(files)}), "")
        with self.assertRaisesRegex(ValueError, "depends on unresolved ST/ST0"):
            source._select(raw)


@unittest.skipUnless(os.environ.get("R19_ROOT_THROW_ARCHIVE"), "private archive required")
class ArchiveTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.archive = Path(os.environ["R19_ROOT_THROW_ARCHIVE"])
        cls.pack = source.load_source(cls.archive)

    def test_rebuild_public_receipt_and_keep_raw_candidates(self):
        receipt = Path(__file__).resolve().parents[2] / "docs/clone-zero-s0/source.json"
        self.assertEqual(json.loads(receipt.read_text(encoding="utf8")), self.pack.receipt)
        self.assertNotIn("stateCompilerOrder", self.pack.ir["sourceInfo"])
        self.assertEqual((133, 131), (len(self.pack.raw["states"]), len(self.pack.ir["states"])))
        for number, winner, suppressed in ((190, 143, 1223), (191, 200, 1240)):
            self.assertEqual({("ST", winner), ("STCOMMON", suppressed)},
                             {(s["file"], s["line"]) for s in self.pack.raw["states"]
                              if s["number"] == number})
            self.assertEqual(("ST", winner), self.site(number))
        self.assertEqual([("ST2", 2), ("ST1", 2), ("CMD", 475)],
                         [self.site(i) for i in (-3, -2, -1)])

    def site(self, number):
        state = self.pack.state(number)
        return state["file"], state["line"]

    def test_opening_edges_and_inherited_animation(self):
        self.assertEqual(("STCOMMON", 2456), self.site(5900))
        self.assertEqual(("STCOMMON", 5), self.site(0))
        self.assertNotIn("anim", dict(self.pack.state(0)["entries"]))
        self.assertEqual("changeanim", self.pack.state(0)["controllers"][1]["type"])
        self.assertEqual(16, self.pack.state(0)["controllers"][1]["line"])
        for number, line, dest in ((5900, 2484, 190), (190, 193, 0), (191, 217, 0)):
            c = self.pack.state(number)["controllers"][-1]
            self.assertEqual(("changestate", line, [dest]), (c["type"], c["line"], c["stateDependencies"]))
        suppressed = next(s for s in self.pack.raw["states"] if s["number"] == 190 and s["file"] == "STCOMMON")
        self.assertEqual([191], suppressed["controllers"][-1]["stateDependencies"])
        self.assertEqual(1233, suppressed["controllers"][-1]["line"])
        self.assertEqual([116, 214, 103], [sum(f["time"] for f in self.pack.action(n)["frames"])
                                          for n in (190, 191, 0)])

    def test_refuse_changed_zip_even_if_sources_are_intact(self):
        payload = self.archive.read_bytes() + b"!"
        with patch.object(Path, "read_bytes", return_value=payload):
            with self.assertRaisesRegex(ValueError, "unexpected S0 archive"):
                source.load_source(self.archive)

    def test_independent_def_and_member_checks_on_modified_inputs(self):
        # Exercise the inner binding checks even though the ZIP pin would
        # already reject every variant. No modified member is written to disk.
        _, _, _, meta = source.archive_inputs(self.archive)
        deps = meta["dependencies"]
        with ZipFile(self.archive) as original:
            members = {name: original.read(name) for name in {*deps.values(), meta["definition"]}}
        for change, error in (("swap-rows", "order"), ("swap-targets", "ST1 member"),
                              ("stcommon", "STCOMMON member"), ("anim", "ANIM member")):
            with self.subTest(change=change):
                files = members.copy()
                rows = files[meta["definition"]].splitlines(keepends=True)
                if change == "swap-rows":
                    rows[10], rows[11] = rows[11], rows[10]
                elif change == "swap-targets":
                    a, b = (row.split(b"=", 1) for row in rows[12:14])
                    rows[12], rows[13] = a[0] + b"=" + b[1], b[0] + b"=" + a[1]
                else:
                    files[deps[change]] += b"\n;"
                files[meta["definition"]] = b"".join(rows)
                stream = source._Snapshot()
                with ZipFile(stream, "w") as z:
                    for name, content in files.items():
                        z.writestr(name, content)
                _, _, _, modified = source.archive_inputs(stream)
                with self.assertRaisesRegex(ValueError, error):
                    source._check_slots(modified, source.decode(files[meta["definition"]]))


if __name__ == "__main__":
    unittest.main()
