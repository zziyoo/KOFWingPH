"""Offline conversion of an authorized local IKEMEN GO 3D stage to an isolated NewKOF project."""
import argparse
import hashlib
import json
import math
from pathlib import Path, PureWindowsPath
import re
import shutil
import sys
import tempfile

from layers import convert_layers
from model import inspect_glb

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
try:
    from MvpAImport.import_stage import parse_sections, section_dict, clean, sha256
finally:
    sys.path.pop(0)

# The H2 player's normal visible width for the unchanged +/-235 arena.
# See StageDefinition and PlayerCameraMotion.ResolveFrame. No source camera
# bounds or player spawn values are installed in the battle simulation.
VIEW_WIDTH = max(430, (470 + 2 * 38) * .81)
UNITS = 50


def vector(text, size):
    values = [float(n) for n in text.split(",")]
    if len(values) != size or not all(math.isfinite(n) for n in values):
        raise ValueError(f"Expected {size} finite numbers")
    return values


def read_def(path):
    data = path.read_bytes()
    if len(data) > 4 << 20:
        raise ValueError("DEF too large")
    try:
        text = data.decode("utf-8-sig")
    except UnicodeDecodeError:
        text = data.decode("cp932")
    sections = parse_sections(text)
    fields = {}
    for name, rows in sections:
        key = name.lower()
        if key in ("bgdef", "stageinfo", "camera", "model", "info"):
            if key in fields:
                raise ValueError(f"Duplicate [{name}]")
            fields[key] = section_dict(rows)
    return sections, fields


def select_def(source):
    if source.is_file() and source.suffix.lower() == ".def":
        return source
    if not source.is_dir():
        raise ValueError("Expected a DEF file or a local stage directory")
    choices = []
    for item in source.rglob("*"):
        if item.suffix.lower() != ".def" or not item.is_file() or not item.resolve().is_relative_to(source):
            continue
        _, fields = read_def(item)
        if "model" not in fields.get("bgdef", {}):
            continue
        w, h = vector(fields.get("stageinfo", {}).get("localcoord", "320,240"), 2)
        marked = bool(re.search(r"16[-_ x.]?9|wide", str(item.relative_to(source)), re.I))
        choices.append(((marked, abs(w * 9 - h * 16) < 1), item))
    if not choices:
        raise ValueError("No 3D DEF found")
    best = max(k for k, _ in choices)
    winners = [p for k, p in choices if k == best]
    if len(winners) != 1:
        raise ValueError("Ambiguous 3D definitions. Select one explicit DEF")
    return winners[0]


def sibling(definition, value, suffix):
    parts = PureWindowsPath(clean(value))
    if (not parts.name or parts.suffix.lower() != suffix or parts.drive or parts.root or
            ".." in parts.parts or ":" in str(parts)):
        raise ValueError(f"Expected relative {suffix} reference beside DEF")
    root = definition.parent
    path = root.joinpath(*parts.parts).resolve()
    if not path.is_relative_to(root) or not path.is_file():
        raise ValueError(f"Missing or nonlocal {suffix} file")
    return path


def projection(fields):
    stage, lens, model = (fields.get(name, {}) for name in ("stageinfo", "camera", "model"))
    w, h = vector(stage.get("localcoord", "320,240"), 2)
    fov, = vector(lens.get("fov", "40"), 1)
    shift, = vector(lens.get("yshift", "0"), 1)
    offset = vector(model.get("offset", "0,0,0"), 3)
    scale = vector(model.get("scale", "1,1,1"), 3)
    if not (1 <= min(w, h) and max(w, h) <= 32768 and 1 < fov < 175 and offset[2] < 0 and min(scale) > 0):
        raise ValueError("Invalid localcoord, vertical FOV, model scale or camera-facing offset")
    d = -offset[2]
    pixel = 2 * d * math.tan(math.radians(fov) / 2) / h
    ground = h * (1 - shift) / 2 - offset[1] / pixel
    world_per_pixel = VIEW_WIDTH / w
    k = world_per_pixel / (pixel * UNITS)
    distance = k * d
    declared, = vector(stage.get("zoffset", str(ground)), 1)
    if not (.5 <= distance <= 100 and world_per_pixel <= 100 and all(1e-6 <= k * s <= 10000 for s in scale)
            and abs(k * offset[0]) <= 2000 and abs(ground) <= 32768):
        raise ValueError("Projection exceeds H2 visual limits")
    # Offset Y has already placed the source fighting line. H2 places that
    # same line at row 648. Applying offset Y again would move the floor.
    visual = dict(projection="perspective", unitsPerMeter=UNITS, distance=distance,
                  modelScale=[k * s for s in scale], modelOffset=[k * offset[0], 0, 0],
                  pitchDegrees=0, far=max(150, distance + 100), sky="#89ade0",
                  ambient="#ffffff", ambientEnergy=1, sunEnergy=0)
    mapping = dict(localCoord=[w, h], fov=fov, yShift=shift, modelScale=scale, modelOffset=offset,
                   sourceDepth=d, sourceUnitsPerPixel=pixel, declaredGround=declared,
                   sourceGround=math.trunc(ground), targetGround720=648, worldPerPixel=world_per_pixel,
                   multiplier=k, targetDistance=distance, targetScale=visual["modelScale"])
    return visual, mapping


def verified_record(path, manifest, definition):
    record = json.loads(path.read_bytes())
    if record["license"] != "MIT" or record["sha256"] != manifest:
        raise ValueError("Input hashes or license do not match the reviewed record")
    if not record["notice"].strip() or record["notice"] not in definition.read_text(encoding="utf-8-sig").splitlines()[0]:
        raise ValueError("Missing per-stage license notice")
    if not all(record[field].strip() for field in ("author", "source", "licenseEvidence")):
        raise ValueError("Incomplete attribution")
    return record


def write_json(path, value):
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False, allow_nan=False) + "\n",
                    encoding="utf8", newline="\n")


def convert(source, project, key, reviewed=None, thumbnail=None):
    if not re.fullmatch(r"[a-z0-9]+(?:-[a-z0-9]+)*", key):
        raise ValueError("Expected a lowercase stage slug")
    project = project.resolve()
    if not (project / "project.godot").is_file() or any((p / ".git").exists() for p in [project, *project.parents]):
        raise ValueError("Use a separate non-Git Godot project copy for local imports")
    definition = select_def(source.resolve())
    sections, fields = read_def(definition)
    bg, info = fields["bgdef"], fields["info"]
    glb = sibling(definition, bg["model"], ".glb")
    sff = sibling(definition, bg["spr"], ".sff") if bg.get("spr") else None
    model = inspect_glb(glb)
    visual, mapping = projection(fields)
    hashes = dict(defLf=hashlib.sha256(definition.read_bytes().replace(b"\r\n", b"\n")).hexdigest(),
                  glb=sha256(glb), sff=sha256(sff) if sff else None)
    record = verified_record(reviewed, hashes, definition) if reviewed else None
    stage_id = "stage3d-" + key
    stages = project / "data/stages"
    output = stages / (stage_id + ".json")
    folder = project / "data/stage3d" / key
    if not stages.resolve().is_relative_to(project) or not folder.resolve().is_relative_to(project):
        raise ValueError("Output must stay inside the test project")
    if output.exists() or folder.exists():
        raise FileExistsError("Stage output exists. Use a fresh copy or another slug")
    folder.parent.mkdir(parents=True, exist_ok=True)
    resource_dir = f"res://data/stage3d/{key}"
    # Copy only the logical scaffold used for the two H2 arenas.
    template = json.loads((stages / "stage3d-forest.json").read_bytes())
    doc = {k: template[k] for k in ("schemaVersion", "localCoord", "worldScale", "zOffset",
                                     "camera", "player", "playBounds", "category", "training")}
    with tempfile.TemporaryDirectory(dir=project.parent) as temporary:
        tmp = Path(temporary)
        art = tmp / "art"
        art.mkdir()
        layers, sff_report, warnings = convert_layers(
            sections, sff, art, resource_dir, mapping["localCoord"], mapping["sourceGround"])
        for index, layer in enumerate(layers):
            layer["name"] = f"sff-{index}"
            layer["sourceScale"] = layer.pop("scale")
        if layers:
            visual.update(layerCanvas=[*mapping["localCoord"], mapping["sourceGround"]],
                          layerWorldScale=mapping["worldPerPixel"])
        if "zoffsetlink" in fields.get("stageinfo", {}):
            warnings.append("Dynamic zoffsetlink is not applied")
        if mapping["yShift"] != 0:
            warnings.append("yshift affects source ground only. H2 uses a centered lens")
        if any(vector(fields.get("stageinfo", {}).get(axis, "1"), 1)[0] != 1
               for axis in ("xscale", "yscale")):
            warnings.append("StageInfo xscale/yscale are not applied")
        lens = fields.get("camera", {})
        if any(key in lens for key in ("near", "far", "znear", "zfar")):
            warnings.append("H2 uses its own clipping planes")
        if vector(lens.get("startzoom", "1"), 1)[0] != 1:
            warnings.append("H2 keeps its own start zoom")
        if any(name.lower().startswith(("bgctrl3d", "modelctrl")) for name, _ in sections):
            warnings.append("No 3D controllers are run. Only default looping transforms are sampled")
        if fields.get("model", {}).get("environment"):
            warnings.append("Environment maps require manual lighting review")
        shutil.copyfile(glb, art / "scene.glb")
        # Seed only the importer parameters. Godot fills its own UID, paths
        # and dependencies on --import. Keep textures embedded in the scene.
        (art / "scene.glb.import").write_text(
            '[remap]\nimporter="scene"\ntype="PackedScene"\n\n[params]\n'
            'nodes/use_name_suffixes=false\nnodes/use_node_type_suffixes=false\n'
            'meshes/create_shadow_meshes=false\nanimation/import=true\n'
            'animation/fps=60\nanimation/import_rest_as_RESET=false\n'
            'gltf/embedded_image_handling=2\n', encoding="utf8", newline="\n")
        if sha256(art / "scene.glb") != hashes["glb"]:
            raise ValueError("GLB copy changed")
        visual.update(scene=resource_dir + "/scene.glb", vertexColors=model["vertexColors"],
                      loopClips=len(model["clips"]))
        doc.update(stageId=stage_id, displayName=clean(info.get("displayname") or info.get("name") or key),
                   author=clean(info.get("author")), source=record["source"] if record else "local",
                   localPreviewOnly=record is None, layers=layers, unsupported=warnings, stage3d=visual,
                   thumbnail="res://icon.svg")
        if thumbnail:
            from PIL import Image
            with Image.open(thumbnail) as image:
                if image.format != "PNG" or image.size != (560, 315):
                    raise ValueError("Expected 560x315 PNG captured from the stage viewport")
                image.verify()
            shutil.copyfile(thumbnail, art / "thumbnail.png")
            doc["thumbnail"] = resource_dir + "/thumbnail.png"
        write_json(tmp / "stage.json", doc)
        art.rename(folder)
        (tmp / "stage.json").rename(output)
    return dict(schema=1, localPreviewOnly=record is None,
                inputSha256=dict(**hashes, defRaw=sha256(definition)),
                outputSha256=dict(glb=sha256(folder / "scene.glb"), descriptor=sha256(output),
                                  sprites=[sha256(p) for p in sorted(folder.glob("*.png"))]),
                projection=mapping, model=model, sff=sff_report, diagnostics=warnings)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="Local DEF or extracted stage folder")
    parser.add_argument("--project", required=True, type=Path)
    parser.add_argument("--slug", required=True)
    parser.add_argument("--report", required=True, type=Path)
    parser.add_argument("--thumbnail", type=Path, help="Godot background readback resized by thumbnail.gd")
    parser.add_argument("--reviewed", type=Path, help="Reviewed MIT attribution and pinned source digests")
    options = parser.parse_args()
    try:
        report = options.report.resolve()
        if report.is_relative_to(options.project.resolve()) or report.suffix.lower() != ".json":
            raise ValueError("Choose a JSON report outside the game project")
        if options.report.exists():
            raise FileExistsError("Use a fresh audit report")
        options.report.parent.mkdir(exist_ok=True, parents=True)
        result = convert(options.source, options.project, options.slug, options.reviewed, options.thumbnail)
        write_json(options.report, result)
    except (ValueError, OSError, KeyError, TypeError, AttributeError, IndexError, ArithmeticError) as error:
        parser.error(str(error))
    print(f"Imported {result['model']['meshes']} meshes, {len(result['model']['clips'])} clips, "
          f"{len(result['sff']['layers'])} sprite layers, {len(result['diagnostics'])} warnings")
    for warning in result["diagnostics"]:
        print("Warning:", warning)
