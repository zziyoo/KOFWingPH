"""Verify matched real battles, unoccluded stage targets and fixed 2D pixels.

Run after capture_o2.ps1 on each revision and both capture_mattes.ps1
and run_matrix.ps1 on the new revision.
The matrix provides a same-frame, same-API 2D reference independent of both sets.
"""
import argparse
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image

from compare import require, masks, read_run

APIS = {"forward_plus": "Vulkan ", "gl_compatibility": "OpenGL "}
VK, GL = APIS
STAGES = ("stage3d-alley", "stage3d-forest")
QUALITY = ("high", "low")
POSES = {"center": 32, "apex": 99, "left-wall": 383, "right-wall": 595}
BUILDS = ("before", "after")


def read(path):
    return json.loads(path.read_bytes())


def pixels(path):
    with Image.open(path) as img:
        return np.asarray(img.convert("RGB"))


def stats(vk, gl):
    # Work on the original, equally sized RGB arrays, including the low-res viewport.
    delta = gl.astype(np.int16) - vk
    absolute = np.abs(delta)
    y = np.array([.2126, .7152, .0722], dtype=np.float32)
    ref = vk @ y
    test = gl @ y
    return dict(mae=round(float(absolute.mean()), 3),
                p95=int(np.percentile(absolute, 95, method="higher")),
                rgbBias=[round(float(x), 3) for x in delta.mean(axis=(0, 1))],
                lumaVk=round(float(ref.mean()), 3), lumaGl=round(float(test.mean()), 3),
                lumaGlP05P50P95=np.percentile(test, [5, 50, 95]).round(2).tolist(),
                lumaVkP05P50P95=np.percentile(ref, [5, 50, 95]).round(2).tolist())


def inspect(folder, api, quality, stage, paths):
    data = read(folder / "report.json")
    views = read(folder / "views.json")
    log = (folder / "engine.log").read_text(encoding="utf-8")
    method = "Forward+" if api == VK else "Compatibility"
    require(any(s.startswith(APIS[api]) and method in s for s in log.splitlines()) and "[Stage3D] PASS" in log
            and "ERROR:" not in log and "WARNING:" not in log, str(folder))
    require(data["expect3D"] and data["stage"] == stage and data["mode"] == "pvp"
            and data["window"] == [1280, 720] and data["replaySteps"] == 610
            and not data["inputDiffs"] and not data["failure"] and data["inputSource"] == "round-buffer",
            f"Bad input or stage {folder}")
    samples = {s["name"]: {k: v for k, v in s.items() if k != "render"} for s in data["shots"]}
    require({k: s["logic"] for k, s in samples.items()} == POSES, str(folder))
    size = [1280, 720] if quality == "high" else [800, 450]
    require([v["name"] for v in views] == list(POSES), str(folder))
    for view in views:
        name = view["name"]
        require(view["size"] == size and view["msaa"] == ("Msaa4X" if quality == "high" else "Disabled")
                and view["ambient"] == "(1, 1, 1, 1)" and view["tone"] == "Linear" and view["TonemapExposure"] == 1
                and not view["FogEnabled"] and view["lights"] == 0 and view["AmbientLightEnergy"] == 1,
                f"Projection, environment or target changed: {view}")
        if stage == "stage3d-alley":
            require(abs(view["waterSeconds"] - POSES[name]/60) < 1e-5, "Asphalt timing")
        for suffix in ("", "-background"):
            file = folder / (name + suffix + ".png")
            with Image.open(file) as img:
                require(list(img.size) == (size if suffix else [1280, 720]), str(file))
            paths["/".join(file.parts[-5:])] = hashlib.sha256(file.read_bytes()).hexdigest()
    return data["replaySha256"], samples, views


def check(root, matrix):
    result = dict(files={}, views={}, pairs=[], foreground=[])
    views = result["views"]
    for build in BUILDS:
        for api in APIS:
            for quality in QUALITY:
                for stage in STAGES:
                    folder = root / build / api / quality / stage
                    digest, poses, view = inspect(folder, api, quality, stage, result["files"])
                    require(result.setdefault("replaySha256", digest) == digest, f"Input or state {folder}")
                    require(result.setdefault("poses", poses) == poses, f"Frame or position {folder}")
                    require(views.setdefault(stage + "/" + quality, view) == view, f"Lens or clock {folder}")

    for stage in STAGES:
        high, low = ([{k: v for k, v in view.items() if k not in ("size", "msaa")}
                      for view in views[stage + "/" + q]] for q in QUALITY)
        require(high == low, f"Lens or clock changed across quality levels: {stage}")

    for quality in QUALITY:
        for stage in STAGES:
            for pose in POSES:
                row = dict(stage=stage, quality=quality, pose=pose)
                for suffix, kind in (("", "fight"), ("-background", "background")):
                    metric = row[kind] = {}
                    for build in BUILDS:
                        vk, gl = (pixels(root / build / api / quality / stage / (pose + suffix + ".png"))
                                  for api in APIS)
                        if build == "before":
                            baseline = vk
                        else:
                            require(np.array_equal(vk, baseline), f"Vulkan changed {quality}/{stage}/{pose}{suffix}")
                        metric[build] = stats(vk, gl)
                    require(metric["after"]["mae"] < .5 * metric["before"]["mae"], str(row))
                result["pairs"].append(row)

    for api in APIS:
        tower = matrix / api / "wing-twin-dragon-tower"
        run, _ = read_run(tower, False)
        mattes = [root / "matte" / api / color for color in ("black", "white")]
        for folder in mattes:
            log = (folder / "engine.log").read_text(encoding="utf8")
            require("[Matte] " + folder.name in log and "ERROR:" not in log, str(folder))
            digest, poses, _ = inspect(folder, api, "high", "stage3d-forest", {})
            require(digest == result["replaySha256"] and poses == result["poses"], str(folder))
        for pose in POSES:
            shot, = (s for s in run["shots"] if s["name"] == pose)
            require({k:v for k,v in shot.items() if k != "render"} == result["poses"][pose], pose)
            ref = pixels(tower / (pose + ".png"))
            # Equal RGB over black and white identifies opaque pixels without using
            # the candidate colors, even on low-contrast antialiased edges.
            paths = [folder / (pose + ".png") for folder in mattes]
            black, white = map(pixels, paths)
            opaque = (black == white).all(axis=2)
            require(((white.astype(np.int16) - black).min(axis=2) == 255).sum() > 400000,
                    f"Insufficient background contrast {api} {pose}")
            require(np.array_equal(black[opaque], ref[opaque]), f"Tower mismatch: {api} {pose}")
            hud = opaque.copy()
            hud[136:] = False
            body = opaque & ~hud & (np.ptp(ref, axis=2) > 80)
            require(hud.sum() > 20000 and body.sum() > 10000, f"Insufficient opaque samples {api} {pose}")
            samples = {"opaqueHud": hud, "spriteColorsBelowHud": body, "opaqueAll": opaque}
            if pose == "center":
                samples.update(masks(ref))
            for quality in QUALITY:
                for stage in STAGES:
                    old = pixels(root / "before" / api / quality / stage / (pose + ".png"))
                    require(np.array_equal(old[opaque], ref[opaque]), f"Baseline: {api}/{quality}/{stage}/{pose}")
                    new = pixels(root / "after" / api / quality / stage / (pose + ".png"))
                    changed = np.any(ref != new, axis=2)
                    for key, mask in samples.items():
                        n = int((mask & changed).sum())
                        require(n == 0, f"{api}/{quality}/{stage}/{pose} {key}: {n} different")
            result["foreground"].append(dict(api=api, pose=pose, samples={k:int(m.sum()) for k,m in samples.items()},
                                             changedAcrossFourCases=0,
                                             matteSha256={p.parent.name:hashlib.sha256(p.read_bytes()).hexdigest()
                                                          for p in paths}))
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="Parent of before/ and after/")
    parser.add_argument("matrix", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.write_text(json.dumps(check(args.root, args.matrix), indent=2) + "\n", encoding="utf8", newline="\n")
