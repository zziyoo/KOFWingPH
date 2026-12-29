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
    seconds = data.get("seconds", 12)
    assert abs(data["end"] - data["start"] - seconds * 60) <= 2 and len(stats) == 24
    elapsed = sum(frames) / 1000
    assert abs(elapsed - seconds) < 0.1, f"{path}: measured {elapsed:.4f}s instead of {seconds}s"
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


def measure(godot, raw, stage, low, seconds):
    command = [str(godot), "--path", ".", "--rendering-method", "forward_plus",
               "--rendering-driver", "vulkan", "--disable-vsync", "--audio-driver", "Dummy",
               "--log-file", str(raw.with_suffix(".log")), "res://tests/Stage3D/StageBenchmark.tscn",
               "--", "--ui-auto-start=pvp", "--ui-auto-stage=" + stage, "--ui-initial-window=1280x720",
               "--ui-rounds=2", "--ui-round-time=99", "--power=1000", "--ui-quit-frame=300000",
               "--no-preload", "--perf-probe", "--measure=" + str(raw), "--measure-seconds=" + str(seconds)]
    if low:
        command.append("--stage3d-low")
    with raw.with_suffix(".txt").open("w") as log:
        subprocess.run(command, check=True, timeout=240, stdout=log, stderr=subprocess.STDOUT)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("godot", type=Path)
    parser.add_argument("output", type=Path)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--summarize-only", action="store_true")
    mode.add_argument("--resume", action="store_true",
                      help="Validate existing measurements and continue missing runs in this same series")
    parser.add_argument("--seconds", type=int, default=12, choices=range(4, 85), metavar="4..84")
    parser.add_argument("--runs", type=int, default=1)
    parser.add_argument("--stage", help="Compare the tower with just this 3D stage in both qualities")
    args = parser.parse_args()
    folder = args.output.resolve()
    folder.mkdir(parents=True, exist_ok=True)
    if args.runs < 1:
        parser.error("--runs must be positive")
    stages = STAGES
    if args.stage is not None:
        if not re.fullmatch(r"[\w-][\w.-]*", args.stage) or args.stage in (STAGES[0], "summary"):
            parser.error("--stage needs a 3D stage ID suitable for a measurement filename")
        stages = [STAGES[0], args.stage]
    profiles = [(s, False) for s in stages] + [(s, True) for s in stages[1:]]
    results, samples = {}, {}
    for run in range(args.runs):
        # Vary the starting profile and alternate which quality runs first.
        order = profiles if run % 2 == 0 else list(reversed(profiles))
        shift = (run // 2 * 2) % len(order)
        for stage, low in order[shift:] + order[:shift]:
            key = stage + ("-low" if low else "")
            name = key if args.runs == 1 else f"{run + 1:02d}-{key}"
            raw = folder / (name + ".json")
            if not args.summarize_only and not (args.resume and raw.exists()):
                if raw.exists():
                    raise FileExistsError(raw)
                measure(args.godot, raw, stage, low, args.seconds)
            row = summarize(raw)
            assert row["stage"] == stage and abs(row["elapsedSeconds"] - args.seconds) < .1
            assert row["background"] == ([800, 450] if low else [1280, 720] if stage != STAGES[0] else [None, None])
            results[name] = row
            samples.setdefault(key, []).append(row)
            print(name, row, flush=True)
    if args.runs > 1:
        medians = {}
        for key, rows in samples.items():
            stats = {field: statistics.median(row[field] for row in rows)
                     for field in ("meanFps", "onePercentLow", "p95Ms", "stageBuildMs", "battleEntryMs",
                                   "drawCalls", "stage3dDrawCalls", "stage3dTriangles")}
            for field in ("peakSampledVideoMiB", "maxMs"):
                stats[field] = max(row[field] for row in rows)
            for field in ("over16_67ms", "frames", "droppedSteps"):
                stats[field] = sum(row[field] for row in rows)
            medians[key] = stats
        results = {"runs": results, "aggregate": medians}
    (folder / "summary.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()
