"""Compare Stage3DProbe PVP reports and native 1280x720 center PNGs. Requires Pillow + numpy."""

import argparse
import gzip
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image


def require(condition, explanation):
    if not condition:
        raise ValueError(explanation)


def read_run(directory, expect_3d):
    report = json.loads((directory / "report.json").read_text(encoding="utf-8"))
    require(not report["failure"] and report["expect3D"] == expect_3d, f"Failed or wrong route: {directory}")
    require(report["mode"] == "pvp" and not report["smoke"] and report["knockouts"] == 2,
            f"Run the full two-round probe: {directory}")
    require(report["window"] == [1280, 720], f"Use --ui-initial-window=1280x720: {directory}")
    require(report["maxProjectionErrorLogicalPixels"] < 1, f"Floor projection: {directory}")
    with Image.open(directory / "center.png") as image:
        require(image.size == (1280, 720), f"Unexpected capture size: {directory}")
        rgb = np.asarray(image.convert("RGB"))
    require(report.get("inputDiffs") == [], f"Unexpected live input: {directory}")
    trace = directory / "trace.ndjson.gz"
    if trace.exists():
        digest = hashlib.sha256()
        with gzip.open(trace, "rb") as stream:
            lines = 0
            for line in stream:
                digest.update(line.rstrip(b"\n"))
                lines += 1
        require(lines == 2 * (report["replaySteps"] + 2), f"Incomplete trace: {directory}")
        require(digest.hexdigest().upper() == report["replaySha256"], f"Trace hash: {directory}")
    return report, rgb


def masks(reference):
    # The tower's dark, desaturated arches allow a mask independent of candidate colors.
    # Use high-chroma pixels on both sprites and opaque central strips on the four bars.
    ys, xs = np.indices(reference.shape[:2])
    body = (ys >= 337) & (ys < 655) & (np.ptp(reference, axis=2) > 80)
    hp = (ys >= 77) & (ys < 93)
    meter = (ys >= 103) & (ys < 111)
    return {
        "p1Colors": body & (xs >= 320) & (xs < 569),
        "p2Colors": body & (xs >= 709) & (xs < 958),
        "health": hp & (((xs >= 130) & (xs < 580)) | ((xs >= 700) & (xs < 1150))),
        "power": meter & (((xs >= 130) & (xs < 260)) | ((xs >= 1020) & (xs < 1150))),
    }


def compare(reference, image, directory):
    run, candidate = read_run(directory, True)
    for field in ("replaySteps", "replaySha256", "superPauseFrames", "superJumpMaxY", "maxSeparation"):
        require(reference[field] == run[field], f"Mismatch in {field}: {directory}")

    by_name = {shot["name"]: shot for shot in run["shots"]}
    for shot in reference["shots"]:
        if shot["logic"] is None:
            continue
        other = by_name[shot["name"]]
        for key in ("logic", "round", "cameraX", "zoom", "freeze", "fighters"):
            require(shot[key] == other[key], f"{directory} {shot['name']} differs in {key}")

    exact = (image == candidate).all(axis=2)
    samples = {}
    for part, mask in masks(image).items():
        count = int(mask.sum())
        different = int((mask & ~exact).sum())
        require(count > (10000 if part.endswith("Colors") else 1000),
                f"Too few samples for {part}, check the reference")
        samples[part] = {"pixels": count, "different": different}
        require(different == 0, f"{directory}: {different}/{count} {part} pixels changed")
    require(int((~exact).sum()) > 100000, f"Unexpectedly similar backgrounds: {directory}")
    return {"stage": run["stage"], "centerRgb": samples,
            "maxProjectionErrorLogicalPixels": run["maxProjectionErrorLogicalPixels"]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path)
    parser.add_argument("candidates", type=Path, nargs="+")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    reference, image = read_run(args.reference, False)
    require(reference["stage"] == "wing-twin-dragon-tower", "The RGB masks use the tower stage")
    report = {"reference": reference["stage"], "replaySteps": reference["replaySteps"],
              "replaySha256": reference["replaySha256"],
              "comparisons": [compare(reference, image, path) for path in args.candidates]}
    result = json.dumps(report, indent=2)
    if args.output:
        args.output.write_text(result + "\n", encoding="utf-8")
    print(result)


if __name__ == "__main__":
    main()
