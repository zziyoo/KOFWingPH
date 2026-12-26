"""Verify both sides of each side-by-side screenshot against the original readbacks."""
import argparse
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image

from compare import compare, read_run, require


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def verify(tower, original, candidate, output):
    hashes = json.loads(Path("docs/stage3d/evidence/hashes.json").read_text())["tower"]
    reference, base = read_run(tower, False)
    require(reference["stage"] == "wing-twin-dragon-tower", "Wrong reference stage")
    require(reference["replaySha256"].lower() == hashes["replaySha256"], "Historical replay changed")
    require(digest(tower / "center.png") == hashes["centerPngSha256"], "Historical 2D frame changed")
    trace = (tower / "trace.ndjson.gz").read_bytes()
    require(hashlib.sha256(trace).hexdigest() == hashes["traceGzipSha256"], "Historical trace changed")
    proof = {"reference": reference["stage"], **hashes, "pairs": {}}
    for stage in ["alley", "forest"]:
        for quality in ["hd", "low"]:
            key = stage + "-" + quality
            pair = {"shots": {}}
            captures = []
            for title, root in [("before", original), ("after", candidate)]:
                folder = root / key
                # Capture reports may be checked out with either CRLF or LF.
                text = (folder / "report.json").read_text(encoding="utf8")
                report = json.loads(text)
                require(report["stage"] == "stage3d-" + stage, str(folder))
                require((folder / "trace.ndjson.gz").read_bytes() == trace, "Trace changed " + key)
                with Image.open(folder / "center-background.png") as image:
                    scene = (1280, 720) if quality == "hd" else (800, 450)
                    require(image.size == scene, "Wrong background dimensions " + key)
                pair[title] = {**compare(reference, base, folder), "viewport": scene,
                               "reportSha256Lf": hashlib.sha256(text.encode("utf8")).hexdigest()}
                captures.append({s["name"]: s for s in report["shots"]})
            for name in ["center", "left-wall", "right-wall", "spread", "apex"]:
                filename = ("" if quality == "hd" else "low-") + name + ".webp"
                path = output / stage / filename
                a, b = (shots[name] for shots in captures)
                require(a == b, f"Different shot timing or pose in {key}/{name}")
                with Image.open(path) as image:
                    require(image.size == (2560, 720), str(path))
                    joined = np.asarray(image.convert("RGB"))
                info = {"logic": a["logic"], "file": filename, "sha256": digest(path)}
                for label, start, root in [("before", 0, original), ("after", 1280, candidate)]:
                    raw = root / key / (name + ".png")
                    with Image.open(raw) as image:
                        require(np.array_equal(joined[:, start:start + 1280], np.asarray(image.convert("RGB"))),
                                f"Pixel mismatch in {label}/{key}/{name}")
                    info[label + "PngSha256"] = digest(raw)
                pair["shots"][name] = info
            proof["pairs"][key] = pair
            print("PASS", key)
    (output / "pairs.json").write_text(json.dumps(proof, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("tower", "original", "candidate", "output"):
        parser.add_argument(arg, type=Path)
    verify(**vars(parser.parse_args()))
