"""Verify the two-profile migration against recorded R17 move IDs, without local character assets."""
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import apply_e5_player_controls as controls


class MoveBufferMigration(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        base = Path(scratch.name)
        redirect = patch.object(controls, "CHARACTERS", base)
        redirect.start()
        self.addCleanup(redirect.stop)
        modes = json.loads((controls.ROOT / "docs/r17/terry-route-gaps.json").read_text(encoding="utf-8"))["modes"]
        self.paths = []
        for folder, name in controls.PROFILES:
            path = base / folder / name
            path.parent.mkdir()
            ids = modes[name.split(".")[0]]["moveIds"]
            data = {"schemaVersion": 2, "moves": [{"moveId": move_id} for move_id in ids]}
            path.write_text(json.dumps(data), encoding="utf-8")
            self.paths.append(path)

    def test_recorded_normals_and_specials_get_distinct_defaults(self):
        before = [p.read_bytes() for p in self.paths]
        self.assertEqual(len(controls.migrate_move_buffers(False)), 40)
        self.assertEqual(before, [p.read_bytes() for p in self.paths])
        self.assertEqual(len(controls.migrate_move_buffers(True)), 40)
        for path in self.paths:
            moves = json.loads(path.read_text(encoding="utf-8-sig"))["moves"]
            configured = [m for m in moves if "actionBufferFrames" in m]
            self.assertEqual(len(configured), 21 if path.name.startswith("default.") else 19)
            for move in moves:
                normal = move["moveId"].startswith(("TerryStand", "TerryCrouch", "TerryAirLight", "TerryAirHeavy"))
                command_normal = move["moveId"] in ("TerryRisingUpper310", "TerryBackKnuckle300")
                self.assertEqual(move.get("actionBufferFrames"), 11 if normal or command_normal else 5 if move["moveId"] in {"TerryPowerWave1000", "TerryPowerWave1050", "TerryRisingTackle1200", "TerryRisingTackle1210"} else None, move)
        self.assertEqual(controls.migrate_move_buffers(True), [])

    def test_editor_overrides_and_nonstandard_moves_survive(self):
        moves = [{"moveId": "TerryBackKnuckle300", "actionBufferFrames": 0},
                 {"moveId": "TerryRisingUpper310", "actionBufferFrames": 4, "excludeFromActionBuffer": True},
                 {"moveId": "UnknownNormal"}]
        before = json.dumps(moves)
        self.assertEqual(controls.seed_move_buffers({"schemaVersion": 2, "moves": moves}), [])
        self.assertEqual(json.dumps(moves), before)

    def test_explicit_r18b_migration_updates_only_specials(self):
        for path in self.paths:
            wanted = controls.PLAYER_SPECIAL_IDS[path.name.split(".")[0]]
            moves = [{"moveId": move_id, "actionBufferFrames": 11} for move_id in wanted]
            moves.extend([{"moveId": "TerryRisingUpper310", "actionBufferFrames": 11},
                          {"moveId": "TerryPowerGeyserWeak3000"}])
            path.write_text(json.dumps({"schemaVersion": 2, "moves": moves}), encoding="utf-8")
        before = [p.read_bytes() for p in self.paths]
        self.assertEqual(len(controls.migrate_special_buffers(False)), 14)
        self.assertEqual(before, [p.read_bytes() for p in self.paths])
        self.assertEqual(len(controls.migrate_special_buffers(True)), 14)
        self.assertEqual(controls.migrate_special_buffers(True), [])
        for path in self.paths:
            moves = json.loads(path.read_text(encoding="utf-8-sig"))["moves"]
            self.assertTrue(all(move["actionBufferFrames"] == 5 for move in moves[:-2]))
            self.assertEqual(moves[-2]["actionBufferFrames"], 11)
            self.assertNotIn("actionBufferFrames", moves[-1])

    def test_incomplete_second_profile_does_not_write_first(self):
        first, second = self.paths
        before = first.read_bytes()
        second.write_text('{"schemaVersion":2,"moves":[]}', encoding="utf-8")
        with self.assertRaisesRegex(SystemExit, "incomplete player profile"):
            controls.migrate_move_buffers(True)
        self.assertEqual(first.read_bytes(), before)


if __name__ == "__main__":
    unittest.main()
