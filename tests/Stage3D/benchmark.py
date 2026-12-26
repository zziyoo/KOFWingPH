"""Paired Godot real-time measurements. Run after building Stage3D test targets."""
import argparse
import hashlib
import json
import math
import re
import statistics
import subprocess
from pathlib import Path

STAGES = ["wing-twin-dragon-tower", "stage3d-alley", "stage3d-forest"]


def summarize(path):
    data = json.loads(path.read_text(encoding="utf8"))
    text = path.with_suffix(".log").read_text(encoding="utf8")
    frames = sorted(1000 * n / data["hz"] for n in data["ticks"])
    stats = data["samples"]

    def duration(name):
        return float(re.search(r"phase=" + name + r" ms=([0-9.]+)", text).group(1))

    def median(name):
        return statistics.median(s[name] for s in stats)

    assert "Vulkan" in text and "Forward+" in text
    assert "ERROR:" not in text and "[StageBenchmark]" in text
    assert data["window"] == [1280, 720] and data["dropped"] == 0 and data["maxFps"] == 0
    assert abs(data["end"] - data["start"] - 720) <= 2 and len(stats) == 24
    assert bool(data["sceneWidth"]) == (data["stage"] != STAGES[0])
    assert not data["sceneWidth"] or median("setTriangles") > 0
    return {
        "stage": data["stage"], "gpu": data["gpu"], "window": data["window"],
        "background": [data["sceneWidth"], data["sceneHeight"]],
        "rawSha256": hashlib.sha256(path.read_bytes()).hexdigest(),
        "logicRange": [data["start"], data["end"]], "frames": len(frames), "droppedSteps": data["dropped"],
        "elapsedSeconds": round(sum(frames) / 1000, 4),
        "meanFps": round(1000 / statistics.mean(frames), 2),
        "onePercentLow": round(1000 / statistics.mean(frames[-math.ceil(len(frames) * .01):]), 2),
        "p95Ms": round(frames[math.ceil(len(frames) * .95) - 1], 3),
        "maxMs": round(max(frames), 3),
        "over16_67ms": sum(x > 1000 / 60 for x in frames),
        "stageBuildMs": duration("stage-visual-build"), "battleEntryMs": duration("battle-entry-total"),
        "peakSampledVideoMiB": round(max(s["videoBytes"] for s in stats) / 2**20, 2),
        "drawCalls": median("drawCalls"), "primitives": median("primitives"),
        "stage3dDrawCalls": median("setDrawCalls"), "stage3dTriangles": median("setTriangles"),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("godot", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--summarize-only", action="store_true")
    args = parser.parse_args()
    folder = args.output.resolve()
    folder.mkdir(parents=True, exist_ok=True)
    results = {}
    for stage in STAGES + STAGES[1:]:
        low = stage in results
        key = stage + ("-low" if low else "")
        raw = folder / (key + ".json")
        if not args.summarize_only:
            command = [str(args.godot), "--path", ".", "--rendering-method", "forward_plus",
                       "--rendering-driver", "vulkan", "--disable-vsync", "--audio-driver", "Dummy",
                       "--log-file", str(raw.with_suffix(".log")), "res://tests/Stage3D/StageBenchmark.tscn",
                       "--", "--ui-auto-start=pvp", "--ui-auto-stage=" + stage, "--ui-initial-window=1280x720",
                       "--ui-rounds=2", "--ui-round-time=99", "--power=1000", "--ui-quit-frame=40000",
                       "--no-preload", "--perf-probe", "--measure=" + str(raw)]
            if low:
                command.append("--stage3d-low")
            with raw.with_suffix(".txt").open("w") as log:
                subprocess.run(command, check=True, timeout=240, stdout=log, stderr=subprocess.STDOUT)
        row = summarize(raw)
        assert row["stage"] == stage
        if row["background"][0]:
            assert row["background"] == ([800, 450] if low else [1280, 720])
        results[key] = row
        print(key, row, flush=True)
        (folder / "summary.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()
