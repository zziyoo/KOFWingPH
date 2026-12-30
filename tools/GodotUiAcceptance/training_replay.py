"""Compare direct play with recording, replay and stepped replay in the real Godot shell.

Run after importing assets and building NewKOF.csproj. --out must be a new directory.
Each scenario owns its user data, log and input script. No game state is injected.
"""
import argparse
import csv
from hashlib import sha256
import json
import os
from pathlib import Path
import subprocess

from frame_step import ROOT, STEP

# Character-select starts on Default / Mode 2. Each form takes each seat once.
PAIRS = [
    ("Default", "Mode 2", None, None),
    ("Mode 2", "RB2", "D", "D"),
    ("RB2", "Default", "A", "A"),
]
CLIP = 100
RESETS = [450, 660, 870, 1080]


def schedule(p1, p2):
    taps = [(12, "Enter"), (24, "S"), (33, "S"), (42, "S"), (51, "Enter"),
            (88, "J"), (111, "J"), (125, "Enter"), (250, "F7")]
    if p1:
        taps.extend([(66, p1), (94, p2)])
    # Align four fresh starts via Pause > Reset, without replaying the intro.
    for i, reset in enumerate(RESETS):
        taps.extend([(reset - 30, "Escape"), (reset - 20, "Down"),
                     (reset - 10, "Down"), (reset, "Enter")])
        begin = reset + 30
        if i < 2:
            # P2 236A. The two replay passes must generate this input without keys.
            taps.extend([(begin + 4, "Down", 6), (begin + 7, "Left", 6), (begin + 10, "Comma", 3)])
        if i == 1:
            taps.extend([(begin, "F7"), (begin + CLIP, "F7")])
        if i >= 2:
            taps.append((begin, "F8"))
        if i < 3:
            taps.append((begin + 75, "J", 3))
        else:
            # F10 while running switches to frame pause and advances exactly once.
            # Interrupt after 20 commits. F10 in the pause menu must do nothing.
            def tick(index):
                return begin + 3 * index + (120 if index >= 20 else 0)

            taps.extend((tick(j), "F10") for j in range(CLIP))
            taps.extend([(tick(75), "J", 9), (1175, "Escape"), (1185, "F8"),
                         (1210, "F10"), (1220, "F9"), (1240, "Escape"), (1550, "F3")])
    # A free-training shortcut inside the pause menu must not erase the clip.
    taps.extend([(1595, "Escape"), (1630, "F7")])
    flags = []
    for frame, key, *hold in sorted(taps):
        flags.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + (hold or [1])[0]}:up:{key}"])
    return flags


def run(godot, out, pair, vulkan):
    out.mkdir()
    env = dict(os.environ)
    for var in ("APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME"):
        folder = out / var
        folder.mkdir()
        env[var] = str(folder)
    renderer = (["--minimized", "--rendering-method", "forward_plus", "--rendering-driver", "vulkan",
                 "--disable-vsync", "--audio-driver", "Dummy"] if vulkan else ["--headless"])
    args = [str(godot), "--path", str(ROOT), *renderer, "--fixed-fps", "60", "--log-file", str(out / "engine.log"),
            "--", "--frozen-default-bindings", "--ui-flow-audit", "--training-step-audit", "--training-spot=3",
            "--training-stance=Manual", "--ui-quit-frame=1680", *schedule(*pair[2:])]
    if vulkan:
        args += [f"--ui-shot-dir={out}", "--ui-shot-frames=1170,1200,1260,1530", "--ui-initial-window=1280x720"]
    else:
        args.append("--no-preload")
    (out / "args.json").write_text(json.dumps(args, indent=2), encoding="utf8")
    with (out / "console.log").open("wb") as stream:
        subprocess.run(args, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=240)
    log = (out / "engine.log").read_text(encoding="utf-8-sig")
    errors = [line for line in log.splitlines() if line.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))]
    assert not errors, errors[:5]
    if vulkan:
        assert "Vulkan " in log and "Forward+" in log
        assert len(list(out.glob("ui-*.png"))) == 4
    return log


def check(log, fighters, dummy_mode, rows_out):
    flow = {s["render"]: s for s in (json.loads(line[12:]) for line in log.splitlines()
                                      if line.startswith("[FlowAudit] "))}
    for t in RESETS:
        s = flow[t + 30]
        assert s["screen"] == "Battle" and s["mode"] == "Training" and not s["intro"] and not s["paused"], s
        assert [s["p1"], s["p2"]] == fighters, s
    assert flow[240]["intro"] and flow[270]["intro"] and not flow[270]["recording"]
    assert log.count("[MvpTraining] record-start") == 1
    assert f"record-stop frames={CLIP} full=false" in log
    assert log.count(f"playback-start loop=false frames={CLIP} mode=Relative") == 2
    assert flow[720]["recording"] and flow[930]["playing"] and flow[1140]["playing"]
    assert not flow[1020]["playing"] and not flow[1530]["playing"]
    frozen = flow[1170]
    assert frozen["preview"] == 20 and frozen["framePaused"] and not frozen["paused"]
    for t in (1200, 1230, 1260, 1290):
        s = flow[t]
        assert s["paused"] == (t <= 1230) and s["framePaused"] and s["playing"], s
        for name in ("preview", "logic", "meterFrame", "meterCount", "recordFrames"):
            assert s[name] == frozen[name], (t, name, s[name], frozen[name])
    assert flow[1530]["logic"] == frozen["logic"] + CLIP - 20
    assert not flow[1590]["framePaused"] and flow[1590]["logic"] > flow[1530]["logic"]
    segments = log.split("[MvpPause] confirm index=2 mode=Training")
    assert len(segments) == 5
    # Include the lead-in and the frames after each clip. Match both input seats,
    # event ordering and the SHA-256 of serialized post-commit BattleState at every step.
    timeline = [STEP.findall(segment) for segment in segments[1:]]
    assert all(row[1] == "False" for path in timeline[:3] for row in path)
    assert [int(row[0]) for row in timeline[-1] if row[1] == "True"] == list(range(30, 30 + CLIP))
    reference = timeline[0]
    count = min(map(len, timeline))
    assert count == 175, [len(rows) for rows in timeline]
    for i, row in enumerate(reference[:count]):
        assert int(row[0]) == i
        for j, rows in enumerate(timeline[1:], 1):
            assert (rows[i][0], *rows[i][2:]) == (row[0], *row[2:]), (i, j, row, rows[i])
        rows_out.append([dummy_mode, i, *row[2].split(","), timeline[-1][i][1], row[4],
                         *(path[i][3] for path in timeline)])
    events = [e for row in reference[:count] for e in row[4].split(",") if e]
    assert [int(row[0]) for row in reference[:count] if row[2] == "16,0"] == [105, 106, 107]
    assert events[:2] == ["MoveStarted", "ProjectileHit"], events
    # Default's wave knocks P1 down. The same punch input can start a move
    # only against Mode 2 or RB2, where P1 has already recovered.
    if dummy_mode == "Default":
        assert flow[1470]["meterPhase"] == "Down" and events.count("MoveStarted") == 1, events
    else:
        assert events[2:] == ["MoveStarted", "AttackActive"], events
    assert flow[1620]["pauseMenu"] and flow[1650]["pauseMenu"] and flow[1620]["recordFrames"] == CLIP
    assert flow[1650]["logic"] == flow[1620]["logic"]
    assert flow[1650]["recordFrames"] == CLIP and not flow[1650]["recording"], flow[1650]
    return dict(fighters=fighters, clipFrames=CLIP, pausedPreview=frozen["preview"], steps=CLIP,
                snapshotsPerPath=count, snapshotPairs=3 * count, events=events, finalSha256=reference[count - 1][3],
                pauseClipFrames=[flow[t]["recordFrames"] for t in (1620, 1650)])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--vulkan", action="store_true")
    parser.add_argument("--compare", type=Path, help="Compare all committed frames against an earlier probe directory")
    args = parser.parse_args()
    out = args.out.resolve()
    out.mkdir(parents=True)
    roster = json.loads((ROOT / "data/roster.json").read_bytes())
    ids = {c["mode"]: c["fighterId"] for c in roster["characters"] if not c.get("hidden")}
    results = {}
    rows = [["dummyMode", "frame", "p1Bits", "p2Bits", "manualStep", "events", "liveSHA256", "recordSHA256",
             "replaySHA256", "stepReplaySHA256"]]
    for pair in PAIRS:
        name = pair[1].replace(" ", "").lower()
        folder = out / name
        log = run(args.godot.resolve(), folder, pair, args.vulkan)
        result = check(log, [ids[m] for m in pair[:2]], pair[1], rows)
        if args.compare:
            before = (args.compare / name / "engine.log").read_text(encoding="utf-8-sig")
            commits = STEP.findall(log)
            for i, (a, b) in enumerate(zip(commits, STEP.findall(before), strict=True)):
                assert a == b, (name, i, a, b)
            result["comparedCommits"] = len(commits)
        if args.vulkan:
            images = {img.name[3:8]: sha256(img.read_bytes()).hexdigest() for img in folder.glob("ui-*.png")}
            assert images["01170"] == images["01260"], images
            assert images["01200"] != images["01170"] != images["01530"], images
            result["captureSha256"] = images
        result["logSha256"] = sha256((folder / "engine.log").read_bytes()).hexdigest()
        results[name] = result
        print(name, result, flush=True)
    with (out / "snapshot-pairs.csv").open("w", encoding="utf8", newline="") as stream:
        csv.writer(stream, lineterminator="\n").writerows(rows)
    (out / "summary.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()
