"""Audit complete duels, then compare four fixed poses and independent black/white mattes."""
import argparse
import gzip
import hashlib
import json
from pathlib import Path
import sys

import numpy as np

from fixed import APIS, STAGES, TOWER
sys.path.insert(0, str(Path("tests/Stage3D").resolve()))
from compare import masks, read_run, require
from verify_o2 import inspect, pixels, POSES, read

ROOT_NULL = ("ImportedThrow NormalThrow RootThrow SourceGameTimeBase SourceObjects SourceOpening "
             "SourceRandom SourceTargetRoundSerial SourceTargetSelection SourceTargetedBy SourceTargets "
             "TargetAcquisitions").split()
FIGHTER_ADDED = dict(LastHitContactEpoch=0, SourceAction=None, SourceVelocitySet=False,
                     SourceVelocityX={"RawValue": 0}, SourceVelocityY={"RawValue": 0})


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def verify_history(trace, archive):
    """Only the explicit v30 defaults may be removed. No generic field intersection."""
    pin = read(Path("docs/stage3d/evidence/hashes.json"))["tower"]
    require(sha(archive) == pin["traceGzipSha256"], "Wrong H2/O2 archive")
    with gzip.open(archive) as before, gzip.open(trace) as after:
        for i in range(pin["samples"]):
            a, b = before.readline(), after.readline()
            require(a and a == b, f"Input change at {i}")
            old, new = json.loads(before.readline()), json.loads(after.readline())
            require(old["StateVersion"] == 29 and new["StateVersion"] == 30, f"Version at {i}")
            new["StateVersion"] = 29
            for name in ROOT_NULL:
                require(new.pop(name) is None, f"{name} active at {i}")
            require(len(new["Fighters"]) == 2, f"Seats at {i}")
            for fighter in new["Fighters"]:
                for name, expected in FIGHTER_ADDED.items():
                    require(fighter.pop(name) == expected, f"{name} at {i}")
            require(new == old, f"v29 state changed at {i}")
        require(not before.read(1) and not after.read(1), "Trailing frames")
    return dict(v29=pin, inputRowsByteEqual=pin["samples"], statesProjectedEqual=pin["samples"],
                checkedNull=ROOT_NULL, checkedEachFighter=FIGHTER_ADDED)


def poses(report):
    return {s["name"]: {k: v for k, v in s.items() if k != "render"}
            for s in report["shots"] if s["logic"] is not None}


def duels(root, archive):
    tower = root / "matrix/forward_plus" / TOWER
    trace = tower / "trace.ndjson.gz"
    result = dict(history=verify_history(trace, archive), runs={})
    base, _ = read_run(tower, False)
    result.update(v30=base["replaySha256"], steps=base["replaySteps"], milestones=poses(base))
    raw = trace.read_bytes()
    for api in APIS:
        ref, ref_rgb = read_run(root / "matrix" / api / TOWER, False)
        samples = masks(ref_rgb)
        for level, stages in [("matrix", STAGES), ("low", STAGES[1:])]:
            for stage in stages:
                folder = root / level / api / stage
                log = (folder / "engine.log").read_text(encoding="utf-8")
                tag = "Forward+" if api == "forward_plus" else "Compatibility"
                require(tag in log and "[Stage3D] PASS" in log and "ERROR:" not in log, str(folder))
                report, rgb = read_run(folder, stage != TOWER)
                require(report["stage"] == stage and report["inputSource"] == "round-buffer" and
                        report["replaySteps"] == 2455 and report["superPauseFrames"] == 28, str(folder))
                require((folder / trace.name).read_bytes() == raw, f"Different v30 trace {folder}")
                current = poses(report)
                for name, shot in poses(ref).items():
                    require(current[name] == shot, f"{name} {folder}")
                require(poses(base) == poses(ref), "Backend desync")
                changed = np.any(rgb != ref_rgb, axis=2)
                differences = {k: int((m & changed).sum()) for k, m in samples.items()}
                require(not any(differences.values()), str(differences))
                result["runs"][folder.relative_to(root).as_posix()] = dict(
                    traceGzip=sha(folder / trace.name), center=sha(folder / "center.png"),
                    samples={k: int(m.sum()) for k, m in samples.items()}, differences=differences,
                    projection=report["maxProjectionErrorLogicalPixels"], ko=report["knockouts"],
                    shots=len(current))
    return result


def image_pairs(root, result):
    history = read(Path("docs/feature-o-stage-lighting/results/lighting.json"))
    old = {(p["stage"], p["quality"], p["pose"]): p for p in history["pairs"]}
    aligned, files, mask_counts, pairs = {}, {}, {}, []
    for api in APIS:
        for kind in ["black", "white"]:
            d = root / "matte" / api / kind
            require("[Matte] " + kind in (d / "engine.log").read_text(encoding="utf8"), str(d))
            digest, samples, _ = inspect(d, api, "high", "stage3d-forest", {})
            require(samples == {k: result["milestones"][k] for k in POSES}, str(d))
            require(result.setdefault("lightingTrace", digest) == digest, str(d))
        for q in ("high", "low"):
            for stage in STAGES[1:3]:
                d = root / "lighting" / api / q / stage
                digest, samples, views = inspect(d, api, q, stage, files)
                require(digest == result["lightingTrace"] and
                        samples == {k: result["milestones"][k] for k in POSES}, str(d))
                require(aligned.setdefault((q, stage), views) == views, f"Lens {d}")
    for pose in POSES:
        name = pose + ".png"
        masks_by_api = {}
        for api in APIS:
            ref = pixels(root / "matrix" / api / TOWER / name)
            black, white = [pixels(root / "matte" / api / c / name) for c in ("black", "white")]
            opaque = (black == white).all(axis=2)
            require(((white.astype(np.int16) - black).min(axis=2) == 255).sum() > 400000 and
                    np.array_equal(black[opaque], ref[opaque]), f"Invalid matte {api} {pose}")
            masks_by_api[api] = (ref, opaque)
            mask_counts[api + "/" + pose] = dict(opaque=int(opaque.sum()), hud=int(opaque[:136].sum()),
                spriteChroma=int((opaque[136:] & (np.ptp(ref[136:], axis=2) > 80)).sum()))
        for q, stages in [("high", STAGES), ("low", STAGES[1:])]:
            for stage in stages:
                dirs, mismatch = [], []
                for api, (ref, opaque) in masks_by_api.items():
                    full = root / ("matrix" if q == "high" else "low") / api / stage
                    d = root / "lighting" / api / q / stage if stage in STAGES[1:3] else full
                    dirs.append(d)
                    mismatch.append(int(np.any(pixels(d / name)[opaque] != ref[opaque], axis=1).sum()))
                    require(np.array_equal(pixels(full / name)[opaque], ref[opaque]), str(full))
                require(not any(mismatch), f"Foreground change {dirs}")
                def mae(file):
                    vk, gl = (pixels(d / file) for d in dirs)
                    return round(float(np.abs(vk.astype(np.int16) - gl).mean()), 3)
                item = dict(stage=stage, quality=q, pose=pose, frame=POSES[pose],
                            opaqueDiff=mismatch, rgbMAE=mae(name), sha256=[sha(d / name) for d in dirs])
                if (prior := old.get((stage, q, pose))):
                    item.update(backgroundMAE=mae(pose + "-background.png"),
                                o2MAE=prior["fight"]["after"]["mae"])
                pairs.append(item)
    result.update(samples=mask_counts, pairs=pairs, lightingFiles=files)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("tower_trace", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    report = duels(args.root, args.tower_trace)
    image_pairs(args.root, report)
    args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf8", newline="\n")
