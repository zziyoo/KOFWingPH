import hashlib
import json
import os
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile

from import_palfx import compile_batch, compile_rule


HERE = Path(__file__).resolve().parent


def bound(lines, event="Hit"):
    return compile_rule(b"[Statedef 19]\n[State 22, misleading]\n" + lines,
                        dict(fighter="Test", move="M", state=19, event=event))


class ImportPalFxTests(unittest.TestCase):
    def test_sample(self):
        config, proof = compile_batch(HERE / "sample.json")
        hit, projectile, entry = config["rules"]
        self.assertEqual(hit["add"], [72, -12, -45])
        self.assertEqual(projectile["sinadd"], [19, 8, 32, -9])
        self.assertEqual(entry["mul"], [256]*3)
        self.assertEqual(proof[2]["controller"], "palfx")
        self.assertNotIn("sample.cns", json.dumps(proof))

    def test_mixed_case_and_hit_defaults(self):
        rule, proof = bound(b"TYPE = HitDEF\r\n PALFX.time = 1 ; tick\n"
                            b"PALfx.invertAll=3\nPalFX.sinadd=-1, 2, +3\n")
        self.assertEqual(rule["mul"], [255]*3)
        self.assertEqual(rule["color"], 256)
        self.assertEqual(rule["sinadd"], [-1, 2, 3, 0])
        self.assertIs(rule["invertall"], True)
        self.assertEqual(proof["invertallLiteral"], 3)
        self.assertEqual(proof["fields"]["time"], 4)

    def test_hit_ignores_nonpositive_while_entry_replaces(self):
        for value in (b"0", b"-1"):
            rule, proof = bound(b"type=HitDef\npalfx.time=" + value)
            self.assertIsNone(rule)
            self.assertEqual(proof["ignored"]["time"], int(value))
            entry, _ = bound(b"type=palfx\ntrigger1=!Time\ncolor=125.5\ntime=" + value, "MoveStarted")
            self.assertEqual(entry["time"], int(value))
            self.assertEqual(entry["color"], 125.5)

    def test_unsupported_or_ambiguous(self):
        for bad in (b"mul=1,2,3\npalfx.mul=1,2,3", b"time=var(0)", b"mul=1,2",
                    b"sinadd=1,2,3,-2147483648", b"color=inf", b"hue=1", b"add=1,2,3,4",
                    b"add=2147483647,0,0\npalfx.sinadd=10,0,0,4",
                    b"time=2\n[State ]\ntype=HitDef", b"time=3\n[Statedef 19]"):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                bound(b"type=HitDef\npalfx." + bad)
        for bad in (b"Time=3", b"Time=0\ntriggerall=1", b"Time=0\nignorehitpause=1",
                    b"Time=0\nredirectid=1", b"Time=0\n[State ]\ntype=palfx"):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                bound(b"type=PalFX\ntrigger1=" + bad, "MoveStarted")
        with self.assertRaises(ValueError):
            bound(b"type=HitDef\npalfx.time=2", "Blocked")

    def test_zip_pin_duplicates_and_privacy(self):
        with tempfile.TemporaryDirectory() as root:
            folder = Path(root)
            manifest = folder / "manifest.json"
            blob = b"[Statedef 9]\n[State ]\ntype=Hitdef\npalfx.time=7\n"
            spec = dict(fighter="Test", move="M", event="ProjectileHit", state=9,
                        file="local.zip", member="secret.cns", sha256=hashlib.sha256(blob).hexdigest())
            with ZipFile(folder / "local.zip", "w") as archive:
                archive.writestr(spec["member"], blob)
            manifest.write_text(json.dumps([spec]))
            result = compile_batch(manifest)
            self.assertNotIn("secret", json.dumps(result))
            self.assertEqual(result[0]["rules"][0]["time"], 7)
            for bad in ([spec, spec], [dict(spec, sha256="wrong")], [dict(spec, state=-2)]):
                manifest.write_text(json.dumps(bad))
                with self.assertRaises(ValueError):
                    compile_batch(manifest)
            manifest.write_text('[{"file":"a","file":"b"}]')
            with self.assertRaisesRegex(ValueError, "duplicate manifest field"):
                compile_batch(manifest)

    @unittest.skipUnless(os.getenv("PALFX_TERRY"), "optional local Terry archive")
    def test_pinned_local_controllers(self):
        path = Path(os.environ["PALFX_TERRY"])
        self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(),
                         "299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698")
        with ZipFile(path) as archive:
            files = {x.split("/")[-1]: x for x in archive.namelist()}
            for state, line in ((189, 747), (5120, 2222), (5201, 2358), (5210, 2409)):
                member = files["Terry.cns" if state == 189 else "common_kof.cns"]
                rule, proof = compile_rule(archive.read(member), dict(
                    fighter="T", move="conditional", state=state, event="MoveStarted"))
                self.assertEqual(proof["typeLine"], line)
                self.assertEqual(rule["time"], 3 if state == 5210 else 1)
            with self.assertRaisesRegex(ValueError, "only entry-time"):
                compile_rule(archive.read(files["common_kof.cns"]), dict(
                    fighter="T", move="conditional", state=5616, event="MoveStarted"))

    @unittest.skipUnless(os.getenv("PALFX_R17"), "optional local R17 archive directory")
    def test_pinned_local_hitdefs(self):
        for name, member, state, line, duration in (
            ("kyo-orochi", "Kyo-OrochiType/Kyo-98-S.cns", 1105, 277, 50),
            ("krizalid", "Krizalid/krizalid_N3.cns", 3510, 1835, 100),
        ):
            record = HERE.parents[1] / "docs/r17/sources" / (name + ".json")
            source = json.loads(record.read_text(encoding="utf-8"))
            path = Path(os.environ["PALFX_R17"]) / source["archive"]
            self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(), source["archiveSha256"])
            with ZipFile(path) as archive:
                rule, proof = compile_rule(archive.read(member), dict(
                    fighter=source["fighterId"], move="conditional", state=state, event="Hit"))
            self.assertEqual(proof["typeLine"], line)
            self.assertEqual(rule["time"], duration)
            self.assertIs(rule["invertall"], True)


if __name__ == "__main__":
    unittest.main()
