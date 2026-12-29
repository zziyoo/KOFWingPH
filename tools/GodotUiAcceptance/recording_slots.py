"""Exercise the recording page through the Godot training menu and real input polling."""

import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]


def inputs():
    keys, points = [], {}
    frame = 410

    def sample(name, *actions, play=0):
        nonlocal frame
        for key in actions:
            keys.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + 1}:up:{key}"])
            frame += 5
        points[name] = (frame + play + 29) // 30 * 30
        frame = points[name] + 5

    def tools(index):
        return ["Escape", "Down", "Enter", "Tab"] + ["Down"] * index

    resume = ["Tab", "Escape", "Escape"]
    sample("tools", *tools(0))
    sample("wrap", "Left")
    sample("slot2", "Right", "Right")
    sample("delay", "Down", "Right", "Right")
    sample("world", "Down", "Right")
    sample("record", "Down", "Down", "Enter")
    sample("settings", "Escape")
    sample("capturing", "Escape", "Escape", play=75)
    sample("recorded", *tools(4), "Enter")
    sample("preview", "Up", "Right", "Right")
    sample("once", "Down", "Down", "Enter")
    sample("holdDelay", "Down", "Down", "Enter")
    sample("delayFrozen", *resume, play=45)
    sample("releaseDelay", *tools(7), "Enter")
    sample("progress", *resume)
    sample("finished", play=140)
    sample("loop", *tools(8), "Enter", "Up", "Up", "Enter")
    sample("looping", *resume, play=240)
    sample("holdLoop", *tools(7), "Enter")
    sample("loopFrozen", *resume, play=45)
    sample("releaseLoop", *tools(7), "Enter")
    sample("continued", *resume, play=45)
    sample("stop", *tools(8), "Enter")
    sample("emptySlot", *(["Up"] * 8), "Left")
    sample("newClip", *(["Down"] * 4), "Enter", *resume, play=45)
    sample("newStop", *tools(4), "Enter")
    sample("overwrite", "Enter")
    sample("shorter", *resume)
    sample("replaced", *tools(4), "Enter")
    sample("clear", *(["Down"] * 5), "Enter")
    sample("emptyPlay", "Up", "Up", "Up", "Enter")
    sample("preserved", *(["Up"] * 6), "Right")
    sample("restart", *(["Down"] * 5), "Enter")
    sample("switch", *(["Up"] * 5), "Left")
    sample("reselect", "Right")
    sample("resumed", *resume)
    return keys + [f"--ui-quit-frame={frame + 20}"], points


def check(log, points):
    states = [json.loads(line.removeprefix("[FlowAudit] ")) for line in log.splitlines()
              if line.startswith("[FlowAudit] ")]
    by_frame = {state["render"]: state for state in states}
    snap = {name: by_frame[frame] for name, frame in points.items()}

    def expect(name, **fields):
        state = snap[name]
        for field, value in fields.items():
            assert state[field] == value, (name, field, state[field], value)
        if "toolIndex" in fields:
            assert state["trainingTools"] and state["paused"], (name, state)
        return state

    expect("tools", toolIndex=0, slot=0, recordFrames=0)
    expect("wrap", toolIndex=0, slot=7)
    expect("slot2", toolIndex=0, slot=1)
    expect("delay", toolIndex=1, delay=2)
    expect("world", toolIndex=2, recordDirection="World")
    expect("record", toolIndex=4, recording=True, recordFrames=0)
    expect("settings", trainingTools=False, trainingMenu=True, paused=True)
    expect("capturing", paused=False, recording=True)
    recorded = expect("recorded", toolIndex=4, recording=False)
    length = recorded["recordFrames"]
    assert length == recorded["logic"] - snap["record"]["logic"] > 60, (length, recorded)
    expect("preview", toolIndex=3, preview=2, playing=False)
    expect("once", toolIndex=5, preview=2, playing=True, remainingDelay=2)
    expect("holdDelay", toolIndex=7, playbackPaused=True)
    expect("delayFrozen", paused=False, playbackPaused=True, preview=2, remainingDelay=2)
    released = expect("releaseDelay", toolIndex=7, playbackPaused=False, preview=2, remainingDelay=2)
    progress = expect("progress", paused=False, remainingDelay=0, playing=True)
    assert progress["preview"] == progress["logic"] - released["logic"] > 2, progress
    expect("finished", playing=False, loops=0)
    expect("loop", toolIndex=6, playing=True, remainingDelay=2, preview=0)
    looping = expect("looping", playing=True, paused=False)
    assert looping["loops"] >= 2, looping
    held = expect("holdLoop", toolIndex=7, playbackPaused=True)
    frozen = expect("loopFrozen", paused=False, playbackPaused=True, preview=held["preview"], loops=held["loops"])
    assert frozen["logic"] > held["logic"], (held, frozen)
    released = expect("releaseLoop", toolIndex=7, playbackPaused=False)
    moved = expect("continued", playing=True, paused=False)
    advanced = (moved["loops"] - held["loops"]) * length + moved["preview"] - held["preview"]
    assert advanced == moved["logic"] - released["logic"] > 0, (advanced, moved)
    expect("stop", toolIndex=8, playing=False, playbackPaused=False)
    expect("emptySlot", toolIndex=0, slot=0, delay=0, recordDirection="Relative", recordFrames=0)
    expect("newClip", paused=False, recording=True)
    first = expect("newStop", toolIndex=4, recording=False)["recordFrames"]
    expect("overwrite", toolIndex=4, recording=True, recordFrames=0)
    expect("shorter", paused=False, recording=True)
    shorter = expect("replaced", toolIndex=4, recording=False)["recordFrames"]
    assert 0 < shorter < first, (shorter, first)
    expect("clear", toolIndex=9, recordFrames=0)
    expect("emptyPlay", toolIndex=6, playing=False, recordFrames=0)
    expect("preserved", toolIndex=0, slot=1, recordFrames=length, recordDirection="World", delay=2)
    expect("restart", toolIndex=5, playing=True, remainingDelay=2)
    expect("switch", toolIndex=0, slot=0, playing=False, remainingDelay=0)
    expect("reselect", toolIndex=0, slot=1, playing=False, recordFrames=length)
    expect("resumed", paused=False, trainingTools=False, trainingMenu=False)
    return {"checkpoints": points, "slot1Frames": [first, shorter, 0], "slot2Frames": length,
            "completedLoops": moved["loops"], "resumedFrames": advanced}


def side_swap(run):
    # Record P2 walking left, jump P1 over P2, then play the same clip in both directions.
    edges = [(380, "F7", 1), (380, "Left", 75), (455, "F7", 1), (485, "W", 15),
             (485, "D", 50), (620, "F8", 1), (725, "Escape", 1), (735, "Down", 1),
             (745, "Enter", 1), (755, "Up", 1), (765, "Up", 1), (775, "Up", 1),
             (785, "Right", 1), (795, "Escape", 1), (805, "Escape", 1), (830, "F8", 1)]
    keys = ["--training-stance=Manual", "--training-audit", "--ui-quit-frame=950"]
    for frame, key, duration in edges:
        keys.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + duration}:up:{key}"])
    log = run("side-swap", keys)
    assert "record-stop frames=75 full=false" in log
    samples = {"capture": [], "Relative": [], "World": []}
    phase = None
    for line in log.splitlines():
        if line.startswith("[MvpTraining] record-start"):
            phase = "capture"
        elif line.startswith("[MvpTraining] playback-start"):
            phase = line.split("mode=")[1].split()[0]
        elif line.startswith(("[MvpTraining] record-stop", "[MvpTraining] playback-finished")):
            phase = None
        elif phase and line.startswith("[TrainingAudit]"):
            fields = dict(re.findall(r"(\w+)=(\S+)", line))
            samples[phase].append({k: fields[k] for k in ("f", "p1pos", "p2pos", "p2facing", "p2bits")})
    for phase, facing, bits in [("capture", "Left", "Left"), ("Relative", "Right", "Right"),
                                ("World", "Right", "Left")]:
        assert len(samples[phase]) >= 2, samples
        for row in samples[phase]:
            assert (int(row["p1pos"]) < int(row["p2pos"])) == (phase == "capture"), row
            assert row["p2facing"] == facing and row["p2bits"] == bits, row
    return samples


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", required=True, help="Godot 4.7.2 Mono console executable")
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    diagnostics = []

    def run(name, keys):
        command = [args.godot, "--headless", "--path", str(ROOT), "--fixed-fps", "60",
                   "--log-file", str(out / f"{name}.godot.log"), "--", "--ui-auto-start=training",
                   "--frozen-default-bindings", "--no-preload", *keys]
        with tempfile.TemporaryDirectory(dir=out) as tmp:
            env = os.environ.copy()
            for key in ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "APPDATA", "LOCALAPPDATA"):
                env[key] = str(Path(tmp) / key)
            proc = subprocess.run(command, env=env, cwd=ROOT, capture_output=True, encoding="utf-8",
                                  creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0), timeout=180)
        log = proc.stdout + "\n" + proc.stderr
        (out / f"{name}.log").write_text(log, encoding="utf-8")
        errors = [line for line in log.splitlines() if "ERROR:" in line or "Exception:" in line]
        shutdown = [line for line in errors if re.match(r"^ERROR: \d+ resources still in use at exit ", line)]
        assert proc.returncode == 0 and errors == shutdown, (proc.returncode, errors[:6])
        diagnostics.extend(shutdown)
        return log

    keys, points = inputs()
    summary = check(run("slots", ["--training-stance=WalkToward", "--ui-flow-audit", *keys]), points)
    summary["sideSwap"] = side_swap(run)
    summary["shutdownDiagnostics"] = diagnostics
    (out / "slots.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(summary))


if __name__ == "__main__":
    main()
