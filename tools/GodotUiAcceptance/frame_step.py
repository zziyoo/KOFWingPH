"""Compare real Godot StepExact and Advance commits, including combat state and effective inputs."""
import argparse
import csv
import json
import os
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]
STEP = re.compile(r"\[TrainingStep\] frame=(\d+) single=(True|False) input=(\d+,\d+) sha256=([0-9A-F]{64}) events=(\S*)")
SCENARIOS = {
    "cancel": ([(44, "K", 3), (51, "S", 6), (54, "D", 6), (57, "J", 3)], [], ["Hit", "ProjectileHit"]),
    "guard": ([(40, "S", 25), (44, "I", 3)], ["--ui-training-guard=crouch"], ["Blocked"]),
    "super": ([(44, "S", 3), (47, "A", 3), (50, "D", 3), (50, "J", 3)], ["--power=3000"], ["MoveStarted", "ProjectileHit"]),
    "multi": ([(44, "D", 3), (47, "S", 6), (50, "D", 3), (50, "K", 3)], [], ["Hit"]),
}


def run(engine, out, name, single, vulkan, strips=False):
    strokes, flags, expected = SCENARIOS[name]
    path = out / (name + ("-step" if single else "-run"))
    path.mkdir(parents=True, exist_ok=True)
    renderer = (["--minimized", "--rendering-method", "forward_plus", "--rendering-driver", "vulkan",
                 "--disable-vsync", "--audio-driver", "Dummy"] if vulkan else ["--headless"])
    args = [engine, "--path", ROOT, *renderer, "--fixed-fps", "60", "--log-file", path / "godot.log", "--",
            "--ui-auto-start=training", "--frozen-default-bindings", "--ui-flow-audit", "--training-step-audit",
            "--training-spot=3", *flags, "--ui-quit-frame=900" if single else "--ui-quit-frame=530"]
    if not vulkan:
        # The dummy renderer can race threaded texture warm-up during stage select.
        # The Vulkan pass retains the normal presentation loading path.
        args.append("--no-preload")
    if strips:
        args += ["--ui-key=335:down:F12", "--ui-key=336:up:F12"]
    for frame, key, duration in strokes:
        # UiCapture queues keyboard events for the next render tick. In continuous
        # mode another combat step occurs during dispatch. In stopped mode there
        # is a render-only gap. Align the delivery, then assert *every* effective input.
        frame += int(single)
        args += [f"--ui-logic-key={frame}:down:{key}", f"--ui-logic-key={frame + duration}:up:{key}"]
    if single:
        if vulkan:
            args += [f"--ui-shot-dir={path}", "--ui-initial-window=1280x720",
                     "--ui-shot-frames=390,480,540,570,585,630,720,780"]
        # F3 holds the game still. Leave gaps to detect unintended wall-clock advancement.
        keys = [(341, "F3"), (357, "F2"), (810, "F3")]
        keys += [(391 + 3 * i, "F10") for i in range(130)]
        for frame, key in keys:
            args += [f"--ui-key={frame}:down:{key}", f"--ui-key={frame + 1}:up:{key}"]
    env = dict(os.environ, **{k: str(path / k) for k in ("APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME")})
    proc = subprocess.run(args, cwd=ROOT, env=env, stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT, timeout=150)
    text = (path / "godot.log").read_text(encoding="utf-8-sig")
    errors = [l for l in text.splitlines() if l.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))]
    assert not errors and proc.returncode == 0, (path.name, errors[:5], proc.returncode)
    if vulkan:
        assert "Vulkan " in text and "Forward+" in text
        if single:
            assert len(list(path.glob("ui-*.png"))) >= 8
    flow = {f["render"]: f for f in (json.loads(s[12:]) for s in text.splitlines() if s.startswith("[FlowAudit] "))}
    rows = STEP.findall(text)
    # Intro input priming advances recognition history only. Count actual combat commits.
    start = int(re.search(r"\[OpeningInput\].*nextFrame=(\d+)", text).group(1))
    assert len(rows) >= 185 and [int(row[0]) for row in rows] == list(range(start, start + len(rows))), (name, len(rows))
    events = [e for row in rows[:185] for e in row[4].split(",") if e]
    for e in expected:
        assert e in events, (path.name, e, events)
    if name == "multi":
        assert events.count("Hit") == 6, events
    if name == "cancel":
        assert events.index("Hit") < events.index("MoveStarted", 1) < events.index("ProjectileHit"), events
    if single:
        marks = {mark for t in range(390, 781, 30) for mark in flow[t]["meterMarks"].split(", ")}
        if strips:
            assert all(flow[t]["meter"] and flow[t]["meterStrips"] for t in range(390, 781, 30))
            if name == "super":
                # During the flash the initiating seat can advance before the other seat.
                assert "Invulnerable" in flow[480]["meterMarks"] and "WorldPause" not in flow[480]["meterMarks"]
                assert "WorldPause" in flow[480]["meterP2Marks"]
            if name in ("guard", "cancel"):
                assert flow[480]["meterP2Phase"] == ("Block" if name == "guard" else "Hit")
                assert all("HitPause" in flow[480][k] for k in ("meterMarks", "meterP2Marks"))
        required = {"cancel": {"HitPause", "WorldPause"}, "guard": {"Cancel", "HitPause"},
                    "super": {"Invulnerable"}, "multi": {"HitPause"}}
        assert required[name] <= marks, (name, marks)
        assert flow[360]["framePaused"] and flow[390]["debugBoxes"] and flow[390]["logic"] == flow[360]["logic"]
        assert flow[780]["logic"] == flow[390]["logic"] + 130
        assert flow[810]["logic"] == flow[780]["logic"] and flow[840]["logic"] > flow[810]["logic"]
        assert sum(row[1] == "True" for row in rows) == 130
        for t in range(360, 811, 30):
            assert flow[t]["meterFrame"] + 1 == flow[t]["logic"], (path.name, t)
            assert flow[t]["meterCount"] == min(160, flow[t]["logic"] - start)
    return rows, events


def compare_reference(path, name, rows):
    # Task 5's "historical" column belongs to an earlier state format.
    with path.open(encoding="utf-8-sig", newline="") as stream:
        expected = [(r["frame"], r["p1Bits"] + "," + r["p2Bits"], r["reference"], r["events"])
                    for r in csv.DictReader(stream) if r["case"] == name]
    assert len(expected) == 185, (name, len(expected))
    for i, reference in enumerate(expected):
        actual = (rows[i][0], *rows[i][2:])
        assert reference == actual, (name, i, reference, actual)
    return len(expected)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--vulkan", action="store_true", help="Use Vulkan and capture the stepped timeline")
    parser.add_argument("--strips", action="store_true", help="Select the 60 Hz strips and check both seat tracks")
    parser.add_argument("--reference", type=Path, help="Check inputs, reference hashes and events in Task 5 frames.csv")
    args = parser.parse_args()
    results = {}
    for name in SCENARIOS:
        continuous, events = run(args.godot.resolve(), args.out.resolve(), name, False, args.vulkan, args.strips)
        stepped, _ = run(args.godot.resolve(), args.out.resolve(), name, True, args.vulkan, args.strips)
        for i in range(185):
            assert continuous[i][0] == stepped[i][0] and continuous[i][2:] == stepped[i][2:], (name, i, continuous[i], stepped[i])
        results[name] = dict(snapshotPairs=185, manualSteps=130, events=events, lastHash=continuous[184][3])
        if args.reference:
            results[name]["referencePairs"] = compare_reference(args.reference, name, stepped)
        print(name, results[name], flush=True)
    (args.out / "summary.json").write_text(json.dumps(results, indent=2), encoding="utf8")


if __name__ == "__main__":
    main()
