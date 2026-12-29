"""Run in the repo root with a two-renderer Stage3DProbe output and a historical tower trace.

python tests/Stage3D/verify_matrix.py <output-root> <trace.ndjson.gz> --output stages.json
Each <root>/<renderer>/<stage-id> needs engine.log, report.json, trace.ndjson.gz and PNGs.
The optional raw history is pinned by docs/stage3d/evidence/hashes.json. Probe traces
record input + state, not BattleEvent. Compare those separately with RosterReplay.
"""
import argparse
import gzip
import hashlib
import json
from pathlib import Path
import sys

import numpy as np

sys.path.insert(0, str(Path("tests/Stage3D").resolve()))
from compare import masks, read_run, require

HISTORY = Path("docs/stage3d/evidence")
TOWER = "wing-twin-dragon-tower"
STAGES = (TOWER, "stage3d-alley", "stage3d-forest", "stage3d-third-heights")
BACKENDS = {"forward_plus": "Vulkan ", "gl_compatibility": "OpenGL "}


def shots(report):
    # Menu load time can vary. Require the same logical frame, camera and fighters.
    return [{k: v for k, v in shot.items() if k != "render"} for shot in report["shots"]]


def verify_run(path, historical, history, poses):
    backend, stage = path.parent.name, path.name
    log = (path / "engine.log").read_text(encoding="utf-8")
    require(any(line.startswith(BACKENDS[backend]) for line in log.splitlines()), f"Wrong API: {path}")
    require("[Stage3D] PASS" in log and "ERROR:" not in log, f"Engine log: {path}")
    trace = path / "trace.ndjson.gz"
    report, rgb = read_run(path, stage != TOWER)
    require(report["stage"] == stage and report["replaySteps"] + 2 == history["samples"], str(path))
    require(report["replaySha256"].lower() == history["replaySha256"], f"Replay: {path}")
    if historical:
        with gzip.open(trace, "rb") as current:
            for index, row in enumerate(historical):
                field = ("input", "state")[index % 2]
                require(row == current.readline(), f"{path}: changed {field} at sample {index // 2}")
            require(current.read(1) == b"", f"Extra frames: {path}")
    expected = poses[stage != TOWER]
    require(shots(report) == expected, f"Changed historical poses or milestones: {path}")
    for shot in expected:
        require((path / (shot["name"] + ".png")).stat().st_size > 0, f"Missing shot: {path}")
    return dict(inputSource=report["inputSource"], poses=len(expected),
                maxProjectionErrorPx=report["maxProjectionErrorLogicalPixels"],
                centerPngSha256=hashlib.sha256((path / "center.png").read_bytes()).hexdigest(),
                gzipMatchesHistory=hashlib.sha256(trace.read_bytes()).hexdigest() == history["traceGzipSha256"]), rgb


def verify(root, archive):
    history = json.loads((HISTORY / "hashes.json").read_bytes())["tower"]
    historical = None
    if archive:
        require(hashlib.sha256(archive.read_bytes()).hexdigest() == history["traceGzipSha256"], "Wrong archive")
        historical = gzip.decompress(archive.read_bytes()).splitlines(keepends=True)
        require(len(historical) == 2 * history["samples"], "Invalid archive length")
    poses = [shots(json.loads((HISTORY / "h2" / name).read_bytes())) for name in ("tower.json", "alley/hd.json")]
    result = dict(samplesPerRun=history["samples"], replaySha256=history["replaySha256"],
                  traceGzipSha256=history["traceGzipSha256"], rawRowsComparedPerRun=len(historical or []),
                  milestones=[dict(name=s["name"], round=s["round"], frame=s["logic"],
                                   health=[f["hp"] for f in s["fighters"]]) for s in poses[0]
                              if s["name"] in ("projectile-damage", "ko-1", "next-round", "ko-2")],
                  stages={})
    for stage in STAGES:
        row = result["stages"][stage] = {}
        images = []
        for backend in BACKENDS:
            row[backend], rgb = verify_run(root / backend / stage, historical, history, poses)
            images.append(rgb)
        if stage == TOWER:
            samples = masks(images[0])
        # Descriptive only. Different rasterizers may round or filter pixels differently.
        diff = np.abs(images[0].astype(np.int16) - images[1])
        row["centerCrossApi"] = dict(meanAbsoluteChannelDelta=round(float(diff.mean()), 3),
                                     changedPixels=int(diff.any(axis=2).sum()),
                                     maskedMeanAbsoluteChannelDelta={part: round(float(diff[mask].mean()), 3)
                                                                     for part, mask in samples.items()})
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("archive", nargs="?", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    args.output.write_text(json.dumps(verify(args.root, args.archive), indent=2) + "\n", encoding="utf-8", newline="\n")
