"""Synthetic PCK and private staging fixtures. No playable or licensed assets required."""
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest

from check_windows_package import require_tournament_feature, verify as check_pck
from test_check_windows_package import pack, resources
from verify_tournament import DATA, MARKER, REQUIRED, inventory, verify, write_index


def config(features=b"newkof_tournament,dotnet", copies=1):
    def field(value):
        return struct.pack("<I", len(value)) + value

    pair = field(b"_custom_features") + field(struct.pack("<II", 4, len(features)) + features)
    return b"ECFG" + struct.pack("<I", copies) + pair * copies


def event_resources():
    rows = resources()
    rows["project.binary"] = config()
    for slot in ("menu", "select", "battle-dawn"):
        rows[f"data/audio/bgm/{slot}.mp3"] = b"fixture"
    return rows


class TournamentPck(unittest.TestCase):
    def test_tournament_requires_feature_and_official_resource_gate(self):
        rows = event_resources()
        self.assertEqual(check_pck(pack(rows), tournament=True)["superSparks"], "passed")
        rows["project.binary"] = config(b"dotnet")
        check_pck(pack(rows))
        with self.assertRaisesRegex(ValueError, "feature"):
            check_pck(pack(rows), tournament=True)
        for key in ("data/audio/bgm/battle-dawn.mp3", "data/characters/fixture/atlas-000.png.import",
                    ".godot/imported/red.png-fixture.ctex", "project.binary"):
            with self.subTest(key=key), self.assertRaisesRegex(ValueError, "missing"):
                rows = event_resources()
                del rows[key]
                check_pck(pack(rows), tournament=True)

    def test_custom_feature_must_be_unique_and_exact(self):
        for candidate in (config(b"also_newkof_tournament"), config(copies=2), config(copies=0),
                          config()[:-2], config() + b"suffix", b"_custom_features=newkof_tournament"):
            with self.subTest(config=candidate), self.assertRaises(ValueError):
                require_tournament_feature(candidate)

    def test_unexpected_resources_fail(self):
        for name in ("mods/x/pack.json", "data/extra/pack.json", "data/imported-characters/x/atlas.png",
                     "dAtA/RoStEr.jSoN", "tests/debug.json", "data/../mods/music.wav", "scripts/preview.gdc", "scenes/MugenPreview.tscn.remap"):
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, "Unexpected"):
                check_pck(pack({**event_resources(), name: b"fixture"}), tournament=True)


class TournamentIndex(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.package = Path(temp.name) / "package"
        self.index = Path(temp.name) / "tournament.json"
        (self.package / DATA).mkdir(parents=True)
        for name in REQUIRED:
            (self.package / name).write_bytes(MARKER if name.endswith("/NewKOF.dll") else b"fixture")
        self.runtime = self.package / DATA / "runtime.dll"
        self.runtime.write_bytes(b"fixture")
        self.digest = write_index(self.package, self.index, "a" * 40)

    def test_all_runtime_files_and_separate_pin(self):
        data = verify(self.package, self.index, self.digest.upper())
        self.assertEqual(data["commit"], "a" * 40)
        self.assertEqual(set(data["files"]), REQUIRED | {f"{DATA}/runtime.dll"})
        self.assertEqual(data["files"], inventory(self.package))
        self.assertEqual(self.digest, hashlib.sha256(self.index.read_bytes()).hexdigest())
        with self.assertRaisesRegex(ValueError, "organizer"):
            verify(self.package, self.index, "f" * 64)
        self.index.write_bytes(self.index.read_bytes() + b" ")
        with self.assertRaisesRegex(ValueError, "organizer"):
            verify(self.package, self.index, self.digest)

    def test_modified_missing_and_extra_files(self):
        for path in [self.runtime, *(self.package / name for name in REQUIRED)]:
            with self.subTest(file=path.name):
                before = path.read_bytes()
                path.write_bytes(before + b"change")
                with self.assertRaisesRegex(ValueError, "mismatch"):
                    verify(self.package, self.index, self.digest)
                path.unlink()
                with self.assertRaises(ValueError):
                    verify(self.package, self.index, self.digest)
                path.write_bytes(before)
        (self.runtime.parent / "more.dll").write_bytes(b"extra")
        with self.assertRaisesRegex(ValueError, "mismatch"):
            verify(self.package, self.index, self.digest)
        (self.package / "mods").mkdir()
        with self.assertRaisesRegex(ValueError, "Unexpected"):
            verify(self.package, self.index, self.digest)

    def test_non_locked_dll_and_index_location(self):
        with self.assertRaisesRegex(ValueError, "outside"):
            write_index(self.package, self.package / "index.json", "a" * 40)
        with self.assertRaises(FileExistsError):
            write_index(self.package, self.index, "a" * 40)
        (self.package / DATA / "NewKOF.dll").write_bytes(b"ordinary")
        candidate = self.index.with_name("other.json")
        with self.assertRaisesRegex(ValueError, "locked"):
            write_index(self.package, candidate, "b" * 40)
        self.assertFalse(candidate.exists())

    def test_links_rejected_even_with_same_bytes(self):
        target = self.index.with_name("fixture")
        self.runtime.rename(target)
        try:
            self.runtime.symlink_to(target)
        except OSError:
            self.skipTest("No link creation support")
        with self.assertRaisesRegex(ValueError, "Unsupported"):
            verify(self.package, self.index, self.digest)

    def test_malformed_index(self):
        for index in ([], {"schemaVersion": 2}, {"schemaVersion": 1, "policy": "newkof_tournament", "commit": "bad"}):
            raw = json.dumps(index).encode()
            self.index.write_bytes(raw)
            with self.assertRaisesRegex(ValueError, "Invalid"):
                verify(self.package, self.index, hashlib.sha256(raw).hexdigest())


class StagingCommands(unittest.TestCase):
    """Run the actual issuer and independent verifier in an isolated synthetic checkout."""
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.base = Path(temp.name)
        self.source = self.base / "source"
        self.package = self.base / "package"
        self.build = self.source / ".godot/mono/temp/bin/ExportRelease/win-x64"
        self.build.mkdir(parents=True)
        (self.package / DATA).mkdir(parents=True)
        self.tools = Path(__file__).parent
        self.index = self.base / "index.json"
        self.report = self.base / "report.json"
        entries = event_resources()
        (self.package / "NewKOF.pck").write_bytes(pack(entries))
        (self.package / "NewKOF.exe").write_bytes(b"stub")
        for key, value in entries.items():
            if key.endswith(".json"):
                dest = self.source / key
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_bytes(json.dumps(value).encode())
        for name in ["NewKOF.dll", "NewKOF.BattleCore.dll", "runtime.dll"]:
            payload = MARKER if name == "NewKOF.dll" else b"runtime"
            (self.build / name).write_bytes(payload)
            (self.package / DATA / name).write_bytes(payload)
        compiled = self.source / "core/BattleCore/bin/ExportRelease/net8.0/NewKOF.BattleCore.dll"
        compiled.parent.mkdir(parents=True)
        compiled.write_bytes(b"runtime")
        (self.source / ".gitignore").write_text("bin/\n.godot/\n")
        for args in (["init", "--quiet"], ["add", "data", ".gitignore"],
                     ["-c", "user.name=Fixture", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false",
                      "commit", "--quiet", "-m", "synthetic fixture"]):
            subprocess.run(["git", *args], cwd=self.source, check=True, timeout=10)

    def issue(self):
        return subprocess.run([sys.executable, self.tools / "check_windows_package.py", self.package,
                               "--source", self.source, "--report", self.report, "--tournament-lock", self.index],
                              text=True, capture_output=True, timeout=15)

    def test_command_round_trip(self):
        result = self.issue()
        self.assertEqual(result.returncode, 0, result.stderr)
        receipt = json.loads(self.report.read_bytes())["tournament"]
        self.assertEqual(receipt["files"], 5)
        self.assertEqual(receipt["indexSha256"], hashlib.sha256(self.index.read_bytes()).hexdigest())
        result = subprocess.run([sys.executable, self.tools / "verify_tournament.py", self.package, self.index,
                                 "--sha256", receipt["indexSha256"]], text=True, capture_output=True, timeout=15)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(receipt["commit"], result.stdout)

    def test_runtime_mismatch_or_untracked_code_cannot_issue(self):
        (self.package / DATA / "runtime.dll").write_bytes(b"changed")
        result = self.issue()
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("runtime files differ", result.stderr)
        self.assertFalse(self.index.exists())
        (self.package / DATA / "runtime.dll").write_bytes(b"runtime")
        (self.source / "scripts").mkdir()
        (self.source / "scripts/fixture.cs").write_bytes(b"// inert test")
        result = self.issue()
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Untracked source", result.stderr)
        self.assertFalse(self.index.exists())
