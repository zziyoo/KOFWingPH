"""Check a 3D duel in two qualities against a fresh 2D run and the historical tower.

Run all three Stage3DProbe captures with --trace-frames, full PVP and 1280x720.
From the repository root run verify_stage.py STAGE TOWER_DIR HD_DIR LOW_DIR
[--cycles HD_JSON LOW_JSON] [--output proof.json].
"""

import argparse
import hashlib
import json
from pathlib import Path

from PIL import Image

from compare import compare, read_run, require

TOWER = "wing-twin-dragon-tower"


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def check_cycle(path, stage, low):
    run = json.loads(path.read_text(encoding="utf8"))
    visits = run["visits"]
    require(run["low"] is low, f"Wrong cycle quality: {path}")
    require([v["stage"] for v in visits] == [TOWER, stage] * 4, f"Wrong cycle route: {path}")
    # Eight BattleScene instances and one extra SubViewport per 3D visit.
    require(run["retiredNodes"] == 12 and all(v["liveRetiredNodes"] == 0 for v in visits),
            f"Unexpected retired node count: {path}")
    final = run["afterFinalizers"]
    require(final["meshesAlive"] == 0 and not final["cached"], f"3D resources retained: {path}")
    return {"visits": len(visits), "retiredNodes": run["retiredNodes"], "afterFinalizers": final}


def verify(stage, tower, hd, low, cycles=None):
    history = json.loads(Path("docs/stage3d/evidence/hashes.json").read_text(encoding="utf8"))["tower"]
    reference, image = read_run(tower, False)
    require(reference["stage"] == TOWER and stage != TOWER, "Expected the tower and one 3D candidate")
    require(reference["replaySha256"].lower() == history["replaySha256"], "Historical replay changed")
    require(reference["replaySteps"] + 2 == history["samples"], "Historical replay length changed")
    require(digest(tower / "center.png") == history["centerPngSha256"], "Historical tower frame changed")
    require(digest(tower / "trace.ndjson.gz") == history["traceGzipSha256"], "Historical trace changed")
    result = {"reference": TOWER, "history": history, "stage": stage, "comparisons": {}}
    for index, (quality, folder, size) in enumerate([("hd", hd, (1280, 720)), ("low", low, (800, 450))]):
        # compare() checks replay, actual inputs, shot poses, projection and opaque fighter/HUD pixels.
        row = compare(reference, image, folder)
        require(row["stage"] == stage, f"Wrong stage: {folder}")
        require(digest(folder / "trace.ndjson.gz") == history["traceGzipSha256"], f"Trace changed: {folder}")
        with Image.open(folder / "center-background.png") as background:
            require(background.size == size, f"Wrong 3D viewport: {folder}")
        text = (folder / "report.json").read_text(encoding="utf8")
        report = json.loads(text)
        shots = {shot["name"] for shot in report["shots"]}
        require({"zoom-in", "zoom-out", "selection", "results"} <= shots, f"Incomplete capture: {folder}")
        row.update({k: report[k] for k in ("knockouts", "replaySteps", "replaySha256", "superPauseFrames")})
        row.update(viewport=size, reportSha256Lf=hashlib.sha256(text.encode("utf8")).hexdigest(),
                   centerPngSha256=digest(folder / "center.png"))
        if cycles:
            row["cycle"] = check_cycle(cycles[index], stage, quality == "low")
        result["comparisons"][quality] = row
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stage")
    for arg in ("tower", "hd", "low"):
        parser.add_argument(arg, type=Path)
    parser.add_argument("--cycles", type=Path, nargs=2, metavar=("HD_JSON", "LOW_JSON"))
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    proof = json.dumps(verify(args.stage, args.tower, args.hd, args.low, args.cycles), indent=2)
    if args.output:
        args.output.write_text(proof + "\n", encoding="utf8", newline="\n")
    print(proof)
