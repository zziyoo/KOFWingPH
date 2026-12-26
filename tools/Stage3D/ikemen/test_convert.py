"""Offline contract fixtures. No third-party stage input is needed."""
import copy
import json
import math
from pathlib import Path
import shutil
import struct
import tempfile
import unittest

from convert import convert, projection, select_def, sibling
from model import inspect_glb


DEF = """;Test license
[Info]
name = "Private title"
author = "Private author"
[Camera]
fov = 30
boundleft = -700
boundright = 700
[StageInfo]
localcoord = 1280,720
zoffset = 660
[PlayerInfo]
p1startx = -400
[BGDef]
model = "local.glb"
[Model]
offset = 0,-.2,-.9
scale = .05,.05,.05
"""
MESH = dict(asset=dict(version="2.0"), scenes=[dict(nodes=[0])], nodes=[dict(mesh=0)],
            meshes=[dict(primitives=[dict(attributes=dict(POSITION=0))])],
            accessors=[dict(bufferView=0, count=3, type="VEC3", componentType=5126,
                            min=[0, 0, 0], max=[1, 1, 0])],
            bufferViews=[dict(buffer=0, byteLength=36)], buffers=[dict(byteLength=36)])
CLIP = dict(samplers=[dict(input=0, output=0)],
            channels=[dict(sampler=0, target=dict(node=0, path="rotation"))])


def write_model(path, model):
    chunk = json.dumps(model).encode()
    chunk += b" " * (-len(chunk) % 4)
    data = struct.pack("<9f", 0, 0, 0, 1, 0, 0, 0, 1, 0)
    path.write_bytes(struct.pack("<4sIII4s", b"glTF", 2, 28 + len(chunk) + len(data),
                                 len(chunk), b"JSON") + chunk +
                     struct.pack("<I4s", len(data), b"BIN\0") + data)


class ConverterTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name).resolve()
        self.project = self.root / "demo"
        self.stages = self.project / "data/stages"
        self.stages.mkdir(parents=True)
        (self.project / "project.godot").touch()
        self.template = self.stages / "stage3d-forest.json"
        shutil.copyfile(Path(__file__).resolve().parents[3] / "data/stages/stage3d-forest.json",
                        self.template)
        self.definition = self.root / "source.def"
        self.definition.write_text(DEF)
        self.model = self.root / "local.glb"
        write_model(self.model, MESH)

    def test_wide_priority_explicit_and_ambiguity(self):
        other = self.root / "other.def"
        other.write_text(DEF.replace("1280,720", "640,480"))
        self.assertEqual(select_def(self.root), self.definition)
        preferred = self.root / "source_16-9.def"
        preferred.write_text(DEF)
        self.assertEqual(select_def(self.root), preferred)
        (self.root / "other_wide.def").write_text(DEF)
        with self.assertRaisesRegex(ValueError, "Ambiguous"):
            select_def(self.root)
        self.assertEqual(select_def(other), other)

    def test_output_is_local_lossless_and_arena_is_unchanged(self):
        audit = convert(self.root, self.project, "demo")
        self.assertEqual(audit["inputSha256"]["glb"], audit["outputSha256"]["glb"])
        self.assertEqual(audit["model"]["triangles"], 1)
        for private in ("Private", str(self.root), "local.glb", "source.def"):
            self.assertNotIn(private, json.dumps(audit))
        doc = json.loads((self.stages / "stage3d-demo.json").read_bytes())
        self.assertTrue(doc["localPreviewOnly"])
        self.assertEqual(doc["source"], "local")
        template = json.loads(self.template.read_bytes())
        for key in ("worldScale", "player", "playBounds", "camera", "zOffset", "localCoord"):
            self.assertEqual(doc[key], template[key])
        self.assertNotIn("bgm", doc)
        with self.assertRaises(FileExistsError):
            convert(self.root, self.project, "demo")

    def test_review_checks_all_inputs_and_notice(self):
        audit = convert(self.root, self.project, "local")
        hashes = audit["inputSha256"].copy()
        hashes.pop("defRaw")
        record = dict(sha256=hashes, license="MIT", notice="Test license", source="fixture",
                      author="tester", licenseEvidence="fixture")
        path = self.root / "review.json"
        path.write_text(json.dumps(record))
        reviewed = convert(self.root, self.project, "verified", path)
        self.assertFalse(reviewed["localPreviewOnly"])
        for key, value in (("notice", "no match"), ("license", "unknown"),
                           ("sha256", {**hashes, "glb": "bad"})):
            with self.subTest(key=key), self.assertRaises(ValueError):
                path.write_text(json.dumps({**record, key: value}))
                convert(self.root, self.project, "invalid", path)
        self.assertFalse((self.project / "data/stage3d/invalid").exists())

    def test_no_external_paths_or_worktree(self):
        for ref in ("../local.glb", "/outside.glb", "C:local.glb", "https://example.test/file.glb",
                    "a.glb:local.glb", "missing.glb", "source.def"):
            with self.subTest(ref=ref), self.assertRaises(ValueError):
                sibling(self.definition, ref, ".glb")
        with self.assertRaises(ValueError):
            convert(self.root, self.project, "../other")
        (self.root / ".git").touch()
        with self.assertRaisesRegex(ValueError, "non-Git"):
            convert(self.root, self.project, "other")

    def test_projection_at_play_line(self):
        params = dict(stageinfo=dict(localcoord="1280,720", zoffset="660"),
                      camera=dict(fov="30"), model=dict(offset="0,-.2,-.9", scale=".05,.05,.05"))
        visual, report = projection(params)
        self.assertEqual(report["sourceGround"], 658)
        self.assertEqual(report["targetGround720"], 648)
        self.assertAlmostEqual(visual["distance"], 9.28426944)
        self.assertAlmostEqual(visual["modelScale"][0], .515792747)
        self.assertEqual(visual["modelOffset"], [0, 0, 0])
        params["model"]["offset"] = ".1,0,-.9"
        params["camera"]["yshift"] = ".25"
        visual, report = projection(params)
        self.assertEqual(report["sourceGround"], 270)
        self.assertAlmostEqual(visual["modelOffset"][0], report["multiplier"] * .1)
        self.assertAlmostEqual(visual["distance"] * 2 * math.tan(math.radians(15)) * 50,
                               report["worldPerPixel"] * 720)

    def test_invalid_projection(self):
        for offset in ("nan,0,-1", "0,0,0", "0,0,1", "1,1", "inf,1,-1"):
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                projection(dict(model=dict(offset=offset)))

    def test_reject_malformed_and_unsupported_glb(self):
        self.model.write_bytes(self.model.read_bytes()[:-1])
        with self.assertRaises(ValueError):
            inspect_glb(self.model)
        for patch in (dict(buffers=[dict(byteLength=36, uri="test.bin")]),
                      dict(images=[dict(uri="tex.png")]), dict(scenes=[{}, {}]),
                      dict(nodes=[dict(extras=dict(layerNumber=1))]), dict(cameras=[{}]),
                      dict(nodes=[dict(extras=dict(layerNumber=-1))]),
                      dict(nodes=[dict(extras=dict(disableZWrite=True))]),
                      dict(animations=[{**CLIP, "extras": dict(loopCount=1)}]),
                      dict(animations=[{**CLIP, "extras": dict(enabled=False)}]),
                      dict(animations=[CLIP, CLIP])):
            with self.subTest(patch=patch), self.assertRaises(ValueError):
                write_model(self.model, {**MESH, **patch})
                inspect_glb(self.model)
        model = copy.deepcopy({**MESH, "animations": [CLIP]})
        model["animations"][0]["channels"][0]["target"]["path"] = "weights"
        write_model(self.model, model)
        with self.assertRaises(ValueError):
            inspect_glb(self.model)


if __name__ == "__main__":
    unittest.main()
