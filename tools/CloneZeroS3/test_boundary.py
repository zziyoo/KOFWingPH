"""The run manifest must not silently add an auxiliary engine or executable."""
from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from pipe import check_dependencies, stage
from tempfile import TemporaryDirectory


class BoundaryTests(unittest.TestCase):
    def test_only_the_run_host_and_core_are_admitted(self):
        deps = dict(targets={"net8": {"Run/1": dict(runtime={"Run.dll": {}}),
                                       "NewKOF.BattleCore/1": dict(runtime={"NewKOF.BattleCore.dll": {}})}})
        check_dependencies(deps)
        for library in (dict(native={"companion.dll": {}}), dict(runtime={"replay.dll": {}}),
                        dict(runtimeTargets={"lib.dll": {}})):
            bad = deepcopy(deps)
            bad["targets"]["net8"]["Run/1"].update(library)
            with self.assertRaises(ValueError):
                check_dependencies(bad)
        for module in ("Movie/1", "Another.Host/0.1"):
            bad = deepcopy(deps)
            bad["targets"]["net8"][module] = {}
            with self.assertRaises(ValueError):
                check_dependencies(bad)

    def test_stage_uses_only_one_private_program(self):
        import os
        image = Path(os.environ["NEWKOF_S3_PROGRAM"]).resolve()
        with TemporaryDirectory(dir=image.parent, prefix="single-") as root:
            root = Path(root)
            out, folder = root / "data", root / "runtime"
            out.mkdir()
            folder.mkdir()
            os.link(image, out / "entry.json")
            paths = stage(out, folder)
            self.assertEqual(["s3.json"], [file.name for file in paths])
            self.assertTrue(paths[0].samefile(image))
            self.assertEqual({"s3.json", "Run.dll", "Run.deps.json", "Run.runtimeconfig.json",
                              "NewKOF.BattleCore.dll"}, {p.name for p in folder.iterdir()})
