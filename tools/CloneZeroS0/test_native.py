"""Mutation tests on copies of private JSONL in memory. Never launches an engine."""

from argparse import ArgumentParser
import json
import os
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
import audit_native as audit
import compare

OUT = Path("build/s0-final")
ARCHIVE = os.getenv("R19_ROOT_THROW_ARCHIVE")


class NativeAuditTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not ARCHIVE or not OUT.exists():
            raise unittest.SkipTest("Pass the S0 observation directory and authorized archive")
        _, cls.variants, cls.files, cls.edges = audit.environment(OUT, ARCHIVE)
        cls.lines = audit.captures(OUT, "restart", 0)

    def epochs(self, mode, seat=0):
        lines = self.lines if mode == "restart" and not seat else audit.captures(OUT, mode, seat)
        _, runtime = audit.streams(lines[0], self.variants, False)
        return audit.parse(runtime, mode, seat, self.files)

    def test_ordinary_and_restore(self):
        result = audit.compare_pair(self.lines, self.variants, "restart", 0, self.files, self.edges)
        self.assertEqual([123, 123], result["firstCtrl"])

    def test_bad_member(self):
        rows = self.lines[0].copy()
        row = json.loads(rows[1])
        row[3] = "0"*64
        rows[1] = json.dumps(row, separators=(",", ":")).encode() + b"\n"
        with self.assertRaisesRegex(ValueError, "member bytes"):
            audit.streams(rows, self.variants, False)

    def test_wrong_winners(self):
        for state in (190, 191):
            with self.subTest(state=state):
                rows = self.lines[0].copy()
                for i, line in enumerate(rows[:150]):
                    r = json.loads(line)
                    if r[0] == "def" and r[2] == state:
                        r[-1] = not r[-1]
                        rows[i] = json.dumps(r, separators=(",", ":")).encode() + b"\n"
                with self.assertRaisesRegex(ValueError, "registration"):
                    audit.streams(rows, self.variants, False)

    def test_public_scripts_reordered(self):
        rows = self.lines[0].copy()
        rows[141], rows[142] = rows[142], rows[141]
        with self.assertRaisesRegex(ValueError, "order"):
            audit.streams(rows, self.variants, False)

    def test_forged_restored_payload(self):
        rows = self.lines[1].copy()
        i = next(i for i, row in enumerate(rows) if row.startswith(b'["restored",1,116,'))
        rows[i] = rows[i].replace(b'false', b'true', 1)
        with self.assertRaisesRegex(ValueError, "restore payload"):
            audit.streams(rows, self.variants, True)

    def test_missing_last_restore(self):
        with self.assertRaisesRegex(ValueError, "restore payload"):
            audit.streams(self.lines[1][:-1], self.variants, True)

    def test_wire_difference_even_if_json_equal(self):
        rows = self.lines[1].copy()
        rows[155] = b" " + rows[155]
        with self.assertRaisesRegex(ValueError, "runtime bytes"):
            audit.compare_pair([self.lines[0], rows], self.variants, "restart", 0, self.files, self.edges)

    def test_phase_forgery(self):
        for frame, field, replacement, reason in [
            (5, 10, 2, "AIR"), (116, 7, -1, "AIR"), (123, 1, 0, "state"),
            (122, 2, True, "ctrl"), (29, 3, -1, "owner"),
        ]:
            with self.subTest(frame=frame):
                frames = self.epochs("restart")[0]
                frames[frame].pre[6][field] = replacement
                with self.assertRaisesRegex(ValueError, reason):
                    audit.opening(frames, "restart", 0, False, self.edges)

    def test_standing_substitution(self):
        frames = self.epochs("restart")[0]
        dict(frames[116].root)["STCOMMON@16:changeAnim"][4] = 0
        with self.assertRaisesRegex(ValueError, "inherited"):
            audit.opening(frames, "restart", 0, False, self.edges)

    def test_skipped_negative_state(self):
        frames = self.epochs("special", 1)[0]
        frames[0].root.pop(0)
        with self.assertRaisesRegex(ValueError, "root sites"):
            audit.opening(frames, "special", 1, False, self.edges)

    def test_replayed_seed(self):
        epochs = self.epochs("restart")
        epochs[1][0].pre[7] = epochs[0][0].pre[7]
        with self.assertRaisesRegex(ValueError, "seed continuity"):
            audit.controls("restart", 0, epochs)

    def test_reset_as_fresh_round(self):
        frames = self.epochs("round")[1]
        frames[0].pre[8].clear()
        with self.assertRaisesRegex(ValueError, "entry bank"):
            audit.opening(frames, "round", 0, True, self.edges)

    def test_foreign_changes_air_library(self):
        epochs = self.epochs("foreign", 1)
        epochs[0][138].end[6][9] = 0
        with self.assertRaisesRegex(ValueError, "borrowed state vs AIR"):
            audit.controls("foreign", 1, epochs)

    def test_missing_input(self):
        epochs = self.epochs("start")
        epochs[0][131].keys[0] = ""
        with self.assertRaisesRegex(ValueError, "physical buttons"):
            audit.controls("start", 0, epochs)

    def test_history_extra_sparse_zero(self):
        frames = self.epochs("start")[0]
        frames[117].end[8]["59"] = 0
        with self.assertRaisesRegex(ValueError, "atEnd"):
            audit.compare_h(frames, "start")

    def test_core_comparison_detects_inherited_air_even_when_end_is_identical(self):
        group, = compare.opening(OUT / "start-0-0.gz", "start", 0).values()
        point, = (event["Root"] for event in group[116]["Sites"] if event["Site"] == "STCOMMON@16")
        self.assertEqual(point[4], 190)
        self.assertEqual(group[116]["End"]["Root"][4], 0)
        changed = point.copy()
        changed[4] = 0
        with self.assertRaisesRegex(ValueError, "air"):
            compare.check(point, changed, "STCOMMON@16.Root")

    def test_core_comparison_refuses_deleted_keys_and_bool_number_coercion(self):
        for original, changed in [({"9": 0}, {}), ([True], [1]), ([1], [1.0]), (["a", "b"], ["b", "a"])]:
            with self.subTest(original=original), self.assertRaises(ValueError):
                compare.check(original, changed, "projection")

    def test_core_comparison_requires_whole_first_control_frame(self):
        groups = compare.opening(OUT / "clock-1-0.gz", "clock", 1)
        rows, = groups.values()
        with self.assertRaisesRegex(ValueError, "missing Core f124"):
            compare.compare(groups, rows[:-1])
        with self.assertRaisesRegex(ValueError, "extra frame"):
            compare.compare(groups, rows + rows[-1:])


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("archive", type=Path)
    args = parser.parse_args()
    if not args.out.is_dir() or not args.archive.is_file():
        parser.error("Provide a capture directory and an authorized ZIP")
    OUT, ARCHIVE = args.out, args.archive
    unittest.main(argv=[__file__], verbosity=2)
