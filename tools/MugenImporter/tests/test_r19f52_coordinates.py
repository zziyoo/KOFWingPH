import json
import os
import zipfile
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/R19F"))
import actor_corpus_acceptance as actor
import root_neutral_acceptance as neutral
import target_bind_acceptance as bind


def read(folder, member):
    return json.loads((folder / member).read_text())


class AuthoredCoordinateTests(unittest.TestCase):
    def test_scalar_def_equivalent_to_pair_without_rewriting_provenance(self):
        with tempfile.TemporaryDirectory() as d:
            pair = neutral.generate(Path(d) / "pair")
            single = neutral.generate(Path(d) / "scalar", def_info="localcoord = 320 ; original spelling")
            rp = read(pair, "import-report.json")
            rs = read(single, "import-report.json")
            self.assertEqual([17], rs["rootNeutralCoverage"]["finalLinked"], rs["gaps"])
            for member in ("fighter.json", "binding.json", "source-object-plan.json"):
                self.assertEqual(read(pair, member), read(single, member))
            self.assertNotEqual(rp["definitionSha256"], rs["definitionSha256"])
            self.assertEqual(rs["sourceCoordinates"]["raw"], "320")
            self.assertEqual(rs["sourceCoordinates"]["dimensions"], [320, 240])
            self.assertEqual(rs["sourceCoordinates"]["heightOrigin"], "source-default")
            self.assertEqual(rp["sourceCoordinates"]["heightOrigin"], "authored")
            mp, ms = (read(path, "visual/manifest.json") for path in (pair, single))
            self.assertEqual(320, ms["localcoord"])
            self.assertEqual(mp["actions"], ms["actions"])
            self.assertEqual(mp["sprites"], ms["sprites"])

    def test_target_bind_scalar_def_exports_same_typed_pair(self):
        with tempfile.TemporaryDirectory() as d:
            control = bind.generate(Path(d) / "pair", True)
            altered = bind.generate(Path(d) / "scalar", True, def_coord="320")
            typed = read(altered, "source-object-plan.json")
            self.assertEqual(pair := read(control, "source-object-plan.json"), typed)
            self.assertEqual([320, 240], pair["targetStateDomain"]["localCoord"])

    def test_visual_width_comes_from_the_same_verified_info_as_gameplay(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d)
            neutral.generate(root/"baseline")
            out=self.rewrite_and_import(root,"foreign-key",lambda defn:
                "[NonInfo]\nlocalcoord=640\n"+defn)
            self.assertEqual([17],read(out,"import-report.json")["rootNeutralCoverage"]["finalLinked"])
            self.assertEqual(320,read(out,"visual/manifest.json")["localcoord"])

    def test_implicit_locale_shadow_or_dialect_override_stays_out(self):
        variants={
            "localized-info":lambda text: "[en.info]\nname=Alternate\n"+text,
            "localized-files":lambda text: text.replace("[Files]","[en.files]\npreload=0\n[Files]"),
            "duplicate-files":lambda text: text.replace("[Files]","[Files]\npreload=0\n[Files]"),
            "duplicate-member":lambda text: text.replace("cmd=lantern.cns","cmd=lantern.cns\ncmd=lantern.cns"),
            "dialect-override":lambda text: text.replace("mugenversion=1.0",
                "mugenversion=1.0\nikemenversion=0.99"),
        }
        with tempfile.TemporaryDirectory() as d:
            root=Path(d)
            neutral.generate(root/"baseline")
            for name, edit in variants.items():
                with self.subTest(name=name):
                    out=self.rewrite_and_import(root,name,edit)
                    self.assertEqual([],read(out,"import-report.json")["rootNeutralCoverage"]["finalLinked"])
                    self.assertFalse((out/"visual/manifest.json").exists())

    @staticmethod
    def rewrite_and_import(root,name,edit):
        base=root/"baseline"
        archive=root/(name+".zip")
        with zipfile.ZipFile(base/"original.zip") as original, zipfile.ZipFile(archive,"w") as fixture:
            for f in original.namelist():
                data=original.read(f)
                fixture.writestr(f,edit(data.decode()).encode() if f.endswith(".def") else data)
        out=root/name
        subprocess.run([sys.executable,"-m","mugen_importer.combat","--archive",str(archive),
            "--def-file","lantern.def","--source-domain",str(base/"domain.json"),"--policy",
            str(ROOT/"tests/fixtures/r19-f23/policy.json"),"--fighter-id","ReturnPilot",
            "--visual-id","owned-f52-return-pilot","--load-resources","--output",str(out)],cwd=ROOT,
            env={**os.environ,"PYTHONPATH":str(ROOT/"tools/MugenImporter")},check=True)
        return out

    def test_width_only_nonbase_does_not_admit_new_paired_scale(self):
        with tempfile.TemporaryDirectory() as d:
            old = bind.generate(Path(d) / "legacy-explicit", True, def_coord="640,480")
            self.assertEqual([640,480], read(old,"source-object-plan.json")["targetStateDomain"]["localCoord"])
            rejected=Path(d) / "unproved-scalar"
            with self.assertRaises(subprocess.CalledProcessError):
                bind.generate(rejected, True, def_coord="640")
            out=rejected / "generated"
            self.assertIn("scalar",str(read(out,"import-report.json")["gaps"]))
            self.assertFalse((out/"source-object-plan.json").exists())

    def test_authored_actor_scalar_def_keeps_its_ah_corpus(self):
        with tempfile.TemporaryDirectory() as d:
            pair = actor.generate(Path(d) / "pair", True)
            single = actor.generate(Path(d) / "scalar", True, def_coord="320")
            report=read(single, "import-report.json")
            self.assertEqual([], report["gaps"])
            self.assertEqual(read(pair, "source-object-plan.json"), read(single, "source-object-plan.json"))

    def test_scope_keeps_invalid_or_ambiguous_def_admission_closed(self):
        parts = ("", "localcoord=", "localcoord=0", "localcoord=-320",
                 "localcoord=320,", "localcoord=320,240,1", "localcoord=320bad",
                 "localcoord=3 2 0,240", "localcoord=640", "localcoord=320,241",
                 "localcoord=320\nlocalcoord=320,240",
                 "localcoord=320,240\n[info]\nname=second",
                 "localcoord=320,240\n[en.info]\nlocalcoord=640",
                 "localcoord=320,240\nmugenversion=1.1")
        for part in parts:
            with self.subTest(part=part), tempfile.TemporaryDirectory() as d:
                where = neutral.generate(Path(d) / "bad", def_info=part)
                report = read(where, "import-report.json")
                self.assertEqual([], report["rootNeutralCoverage"]["finalLinked"])
                self.assertEqual([], read(where, "fighter.json")["moves"])
                self.assertFalse((where / "source-object-plan.json").exists())
                self.assertFalse(report["releaseAccepted"])
