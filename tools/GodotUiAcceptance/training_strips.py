"""Check frame-meter layout, visibility and pause controls against real Godot commits.

Use a built and imported NewKOF project. The output directory must not exist.
No battle state is injected. Each layout starts from the same pause-menu reset.
"""
import argparse
import csv
import json
import os
from pathlib import Path
import subprocess

from frame_step import ROOT, STEP

LAYOUTS = {"classic": 450, "strips": 1350, "hidden": 2250}
RESET = "[MvpPause] confirm index=2 mode=Training"


def inputs():
    taps = [(12, "Enter"), (24, "S"), (33, "S"), (42, "S"), (51, "Enter"),
            (88, "J"), (111, "J"), (125, "Enter"), (250, "F12")]
    for name, start in LAYOUTS.items():
        # Input offsets are render frames, independent of the number of combat commits.
        for reset in (start, start + 210):
            taps.extend([(reset - 30, "Escape"), (reset - 20, "Down"),
                         (reset - 10, "Down"), (reset, "Enter")])
        sequence = [
            # Task 5 control input, recorded through the ordinary dummy seat.
            (30, "F7"), (34, "Down", 6), (37, "Left", 6), (40, "Comma", 3),
            (105, "J", 3), (130, "F7"),
            # Replay after reset. Change style and visibility without moving the cursor.
            (240, "F8"), (260, "F3"), (280, "F12"), (310, "F12"), (335, "F5"), (370, "F5"),
            # Free-training shortcuts must not reach either pause-menu level.
            (380, "Escape"), (395, "F12"), (400, "F7"), (405, "F10"), (410, "F5"),
            (425, "Down"), (430, "Enter"), (435, "F12"), (440, "F10"),
            (455, "Escape"), (470, "Escape"),
            # Advance three times. Resume and align P1's punch to logic frame 105.
            (490, "F10"), (497, "F10"), (504, "F10"), (520, "F3"), (572, "J", 3),
            # Jump to the other side and replay P2's motion with reversed facing.
            (683, "W", 15), (683, "D", 50), (765, "F8")
        ]
        if name == "classic":
            sequence.append((850, "F12"))
        elif name == "strips":
            sequence.append((850, "F5"))
        taps.extend((start + offset, *keys) for offset, *keys in sequence)
        # 1280x720 logical canvas. Pitch 12, x=1142 is newest. Exercise both
        # seats at age 9, then an empty cell, then the newest after stepping.
        for offset, x, y in ((265, 1034, 673), (290, 1034, 643), (320, 1034, 673),
                             (345, 1034, 673), (475, 200, 643), (506, 1142, 673),
                             (531, 1142, 643), (660, 100, 100)):
            yield f"--ui-mouse={start + offset}:Left:{x}:{y}"
    for frame, key, *hold in sorted(taps):
        yield f"--ui-key={frame}:down:{key}"
        yield f"--ui-key={frame + (hold or [1])[0]}:up:{key}"


def capture(engine, out):
    out.mkdir(parents=True)
    env = dict(os.environ, **{key: str(out / key) for key in
               ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "APPDATA", "LOCALAPPDATA")})
    cmd = [str(engine), "--headless", "--path", str(ROOT), "--fixed-fps", "60",
           "--log-file", str(out / "engine.log"), "--", "--no-preload", "--frozen-default-bindings",
           "--ui-flow-audit", "--training-step-audit", "--training-spot=3", "--training-stance=Manual",
           "--ui-quit-frame=3130", *inputs()]
    (out / "args.json").write_text(json.dumps(cmd, indent=2), encoding="utf8")
    with (out / "console.log").open("wb") as stream:
        subprocess.run(cmd, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=480)
    return (out / "engine.log").read_text(encoding="utf-8-sig")


def check_layout(name, s):
    visible, strips = name != "hidden", name != "classic"
    for t in range(30, 841, 30):
        state = s[t]
        style = not strips if t == 300 else strips
        shown = not visible if t == 360 else visible and t not in (210, 390, 420, 450)
        assert state["meterStrips"] == style and state["meter"] == shown, (name, t, state)
        assert state["meterFrame"] + 1 == state["logic"], (name, t, state)
        assert state["meterCount"] == min(160, state["logic"]), (name, t, state)
        # Newest frame 49 minus nine cells. x=200 points outside the populated
        # portion of the timeline. At t=510 the newest frame has advanced to 52.
        inspected = None
        if style and shown:
            if t in (270, 300, 330, 360):
                inspected = 40
            elif t == 510:
                inspected = 52
        assert state["meterInspect"] == inspected, (name, t, state["meterInspect"], inspected)

    # Reset clears history and advantage, preserving recorded inputs and layout.
    assert s[30]["logic"] == s[240]["logic"] == 29
    assert s[30]["meterAdv"] is None and s[240]["meterAdv"] is None
    assert s[60]["recording"] and s[60]["recordFrames"] == 29
    assert s[60]["meterPhase"] == "Hit" and "HitPause" in s[60]["meterMarks"]
    assert s[120]["meterPhase"] == "Recovery" and "Cancel" in s[120]["meterMarks"]
    assert s[150]["meterAdv"] == s[600]["meterAdv"] == 9
    assert s[150]["recordFrames"] == s[240]["recordFrames"] == 100
    assert not s[150]["recording"] and not s[240]["playing"]

    frozen = s[270]
    assert frozen["logic"] == 50 and frozen["preview"] == 20
    assert frozen["meterPhase"] == "Ready" and frozen["meterP2Phase"] == "Startup"
    keys = ("logic", "preview", "recordFrames", "meterFrame", "meterCount", "meterPhase",
            "meterMarks", "meterP2Phase", "meterP2Marks", "meterAdv")
    for t in range(270, 481, 30):
        assert s[t]["framePaused"] and s[t]["playing"] and not s[t]["recording"]
        assert s[t]["paused"] == (390 <= t <= 450) and s[t]["trainingMenu"] == (t == 450)
        for key in keys:
            assert s[t][key] == frozen[key], (name, t, key, s[t][key], frozen[key])
    assert s[510]["framePaused"] and s[510]["logic"] == 53 and s[510]["preview"] == 23
    assert not s[540]["framePaused"] and not s[600]["playing"]
    assert s[660]["x"][0] < s[660]["x"][1] and s[750]["x"][0] > s[750]["x"][1]
    assert s[780]["playing"] and s[810]["meterPhase"] == "Hit" and not s[870]["playing"]
    return {t: {k: s[t][k] for k in (*keys, "meter", "meterStrips", "meterInspect")}
            for t in (60, 240, 270, 300, 360, 450, 510, 810)}


def check(log, reference):
    errors = [line for line in log.splitlines() if "ERROR:" in line or "Exception:" in line]
    assert not errors, errors[:5]
    flow = {s["render"]: s for s in (json.loads(line[12:]) for line in log.splitlines()
                                      if line.startswith("[FlowAudit] "))}
    assert flow[270]["intro"] and flow[390]["meter"]
    switched = flow[LAYOUTS["classic"] + 300]
    assert switched.get("meterStrips") is True, "F12 did not select the strip layout during frame pause"
    assert not flow[270]["meterStrips"], "F12 must be ignored during the intro"
    assert log.count("record-stop frames=100 full=false") == 3
    assert log.count("playback-start loop=false frames=100 mode=Relative") == 6
    assert log.count("playback-finished loops=0 mode=Relative") == 6

    # Same 236A, distance and Mode 2 dummy as Task 5. Pin the logic frame,
    # both input words, ordered events and full StateAfter for each commit.
    with (ROOT / "docs/task5-training/results/replay.csv").open(encoding="utf-8-sig") as stream:
        history = [(r["frame"], r["p1Bits"] + "," + r["p2Bits"], r["liveSHA256"], r["events"])
                   for r in csv.DictReader(stream) if r["dummyMode"] == "Mode 2"]
    assert len(history) == 175
    paths = [STEP.findall(segment) for segment in log.split(RESET)[1:]]
    assert len(paths) == 6
    report = {}
    for i, (name, start) in enumerate(LAYOUTS.items()):
        report[name] = check_layout(name, {t: flow[start + t] for t in range(30, 871, 30)})
        record, replay = paths[2 * i:2 * i + 2]
        assert len(record) == 180 and len(replay) >= 403, (name, len(record), len(replay))
        assert [r[0] for r in replay if r[1] == "True"] == ["50", "51", "52"]
        assert all(r[1] == "False" for r in record)
        assert [replay[t][2] for t in (37, 40, 305, 308)] == ["0,6", "0,20", "0,10", "0,24"]
        assert replay[54][4] == replay[322][4] == "ProjectileHit"
        for t, row in enumerate(record):
            gameplay = (row[0], *row[2:])
            assert gameplay == (replay[t][0], *replay[t][2:]), (name, t, row, replay[t])
            if t < len(history):
                assert gameplay == history[t], (name, t, row, history[t])
        # 403 commits before the next reset. The last run also has an exit tail.
        for path, classic in ((record, paths[0]), (replay, paths[1])):
            for t, row in enumerate(classic):
                assert path[t] == row, (name, t, row, path[t])

    commits = STEP.findall(log)
    if reference:
        baseline = STEP.findall(reference.read_text(encoding="utf-8-sig"))
        for t, (a, b) in enumerate(zip(baseline, commits, strict=True)):
            assert a == b, ("baseline", t, a, b)
    return dict(commits=len(commits), baselinePairs=len(commits) if reference else None,
                historicalPairs=len(history) * 3, recordReplayPairs=180 * 3,
                layoutPairs=(180 + 403) * 2, manualSteps=9, checkpoints=report)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--reference", type=Path, help="engine.log captured by this schedule on the base build")
    args = parser.parse_args()
    out = args.out.resolve()
    report = check(capture(args.godot.resolve(), out), args.reference)
    (out / "summary.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf8")
    print({k: v for k, v in report.items() if k != "checkpoints"})


if __name__ == "__main__":
    main()
