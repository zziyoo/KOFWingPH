"""Exercise the real menu and replay path using two public contact examples.

Build with tools/ContactGroup/Probe.targets first. Use a new temporary output
directory. Only ordinary menu and combat inputs drive the live match.
"""
import argparse
from collections import Counter
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

from local_match_replay import ROOT, keys, steps
from local_match_compatibility import decode, RESULT

SCENE = "res://tools/ContactGroup/ContactMatchProbe.tscn"
V3, V2 = "SegmentedStrike", "ContactGroupExample"
STAGE = "wing-twin-dragon-tower"


def roster(folder, change=None):
    rows = []
    for name in (V3, V2):
        filename = name + ".fighter.json"
        path = (ROOT / "docs/examples" / filename).as_posix()
        if name == V3 and change == "legacy":
            # The old loader only supports v1/v2. Even a v2 definition with
            # the recorded ID must not be mistaken for the v3 fighter.
            v2 = json.loads((ROOT / "docs/examples/ContactGroupExample.fighter.json").read_bytes())
            changed = folder / filename
            changed.write_text(json.dumps(dict(v2, fighterId=name)), encoding="utf8")
            path = changed.as_posix()
        elif name == V3 and change == "segment":
            # A legal segment renumbering alone must invalidate the header,
            # even if the unmodified strike would deal exactly the same damage.
            text = (ROOT / "docs/examples" / filename).read_text(encoding="utf-8-sig")
            assert text.count('"contactSegment": 3') == 1
            changed = folder / filename
            changed.write_text(text.replace('"contactSegment": 3', '"contactSegment": 31'), encoding="utf8")
            path = changed.as_posix()
        elif name == change:
            # Change unused damage in the actual JSON without changing the ID,
            # replay file, or outcome of any recorded contact.
            text = (ROOT / "docs/examples" / filename).read_text(encoding="utf-8-sig")
            assert text.count('"damage": 23') == 1
            changed = folder / filename
            changed.write_text(text.replace('"damage": 23', '"damage": 24'), encoding="utf8")
            path = changed.as_posix()
        rows.append(dict(fighterId=name, displayName=name, subtitle="Contact test", mode="Default",
                         fighterPath=path, portrait="res://icon.svg", fullBody="res://icon.svg", visualId=name))
    path = folder / "roster.json"
    path.write_text(json.dumps(dict(schemaVersion=1, characters=rows)), encoding="utf8")
    return path


def profile(folder):
    app = "APPDATA/Godot" if sys.platform == "win32" else "XDG_DATA_HOME/godot"
    return folder / app / "app_userdata/NewKOF"


def launch(engine, folder, job, flags, change=None, regular=None):
    run = folder / job
    run.mkdir(parents=True)
    config = roster(run, change)
    settings = profile(folder) / "settings.json"
    saved = settings.read_bytes()
    env = dict(os.environ, **{k: str(folder / k) for k in
               ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "APPDATA", "LOCALAPPDATA")})
    scene = "res://scenes/Game.tscn" if regular else SCENE
    cmd = [str(engine), "--headless", "--path", str(regular or ROOT), "--fixed-fps", "60",
           "--log-file", str(run / "engine.log"), scene, "--", "--no-preload",
           "--ui-flow-audit", "--ui-menu-audit", "--local-match-audit", "--move-audit",
           "--ui-roster=" + config.as_posix(), *flags]
    with (run / "console.log").open("wb") as output:
        subprocess.run(cmd, cwd=ROOT, env=env, stdout=output, stderr=subprocess.STDOUT, check=True, timeout=420)
    assert settings.read_bytes() == saved
    log = (run / "engine.log").read_text(encoding="utf-8-sig")
    errors = [line for line in log.splitlines() if "ERROR:" in line or "Exception:" in line or "帧积压" in line]
    assert not errors, (job, errors[:3])
    flow = {s["render"]: s for s in (json.loads(line[12:]) for line in log.splitlines()
                                      if line.startswith("[FlowAudit] "))}
    assert flow[60]["count"] == 2
    return log, flow


def record(swapped=False, mirror=False, enable=True, save=True):
    taps = [(12, "Enter"), (40, "Enter"), (76, "J"), (97, "Comma"), (160, "Enter")]
    if enable:
        taps.append((125, "F7"))
    if save:
        taps.extend([(2170, "F7"), (2220, "F7")])
    if swapped:
        taps.extend([(65, "D"), (65, "Left")])
    elif mirror:
        taps.append((65, "Left"))
    down, forward, punch, kick, back, toward = (
        ("Down", "Left", "Comma", "Slash", "A", "D") if swapped else
        ("S", "D", "J", "U", "Right", "Left"))
    # Walk together, then 26A three times. Hold back on all three segments,
    # release after the next first segment, then take a clean hit.
    moves = [(22, "D", 27), (22, "Left", 27), (65, back, 21), (90, toward, 10), (112, back, 3)]
    for t in (60, 107, 153):
        moves.extend([(t, down, 2), (t + 2, forward, 2), (t + 3, punch)])
    if mirror:
        moves.append((185, "Slash", 2))
    moves.extend((t, kick, 2) for t in range(200, 670, 14))
    return ["--ui-quit-frame=2250", *keys(sorted(taps)), *keys(sorted(moves), "ui-logic-key")]


def replay():
    # Stop on the eve of the first block, then in the gap between the two rounds.
    taps = [(12, "Enter"), (40, "F11"), (89, "Enter"), (162, "F3"),
            (185, "F10"), (195, "F10"), (205, "F10"), (225, "F3"),
            (241, "F5"), (255, "F5"), (400, "F3"), (425, "F10"), (460, "F3"),
            (710, "Home"), (730, "F5"), (744, "F5"), (1170, "Escape"), (1220, "Escape"),
            (130, "U", 500), (130, "Slash", 500), (770, "A", 320), (770, "Right", 320)]
    return ["--ui-quit-frame=1270", *keys(sorted(taps))]


def reject_config(engine, folder, language, change, old=None):
    flags = ["--ui-quit-frame=157", *keys([(12, "Enter"), (40, "F11"), (89, "Enter")])]
    log, flow = launch(engine, folder, "reject-" + change, flags, change, old)
    assert not steps(log) and "[ContactCheckpoint]" not in log
    state = flow[120]
    assert state["matchError"] and state["screen"] == "MatchReplays" and not state["battle"]
    assert not state["matchChecking"] and not state["matchPlayback"]
    # The matching names resolved to a real stage and duel before the data check.
    assert f"[MvpStage] id={STAGE} " in log
    if old:
        return
    menus = [json.loads(line[12:]) for line in log.splitlines() if line.startswith("[MenuAudit] ")]
    labels, = (m["labels"] for m in menus if m["render"] == 120)
    strings = json.loads((ROOT / "data/localization" / f"{language}.json").read_text(encoding="utf-8-sig"))
    assert "replays.configMismatch" in strings, "A changed fighter needs a distinct diagnostic."
    status, = (label for label in labels if label["text"] == strings["replays.configMismatch"])
    assert status["neededWidth"] <= status["width"]


def checkpoints(log):
    regex = (r"^\[ContactCheckpoint\] round=(\d+) frame=(\d+) format=(\d+) "
             r"segments=([\d,-]+) groups=([\d,]+) health=([\d,]+) sha256=([0-9A-F]{64})$")

    def pair(text):
        return tuple(int(x) if x != "-" else None for x in text.split(","))

    rows = [(int(r), int(f), int(wire), pair(spent), pair(hit), pair(hp), digest)
            for r, f, wire, spent, hit, hp, digest in re.findall(regex, log, re.M)]
    assert len(rows) == log.count("[ContactCheckpoint]")
    return rows


def verify_record(log, flow, data, swapped, mirror):
    assert not any(row["matchError"] for row in flow.values())
    assert not flow[120]["matchArmed"] and flow[150]["matchArmed"]
    result = flow[2100]
    assert result["screen"] == "Results" and not result["matchSaved"] and flow[2190]["matchSaved"]
    assert (result["wins1"], result["wins2"]) == ((0, 2) if swapped else (2, 0))
    assert result["round"] == 2 and result["reason"] == "Knockout"
    inputs = steps(log)
    states = checkpoints(log)
    ids, _, seed, seconds, buffer = decode(data, inputs)
    pair = (V2, V3) if swapped else (V3, V3 if mirror else V2)
    assert ids == (*pair, STAGE) and (seed, seconds, buffer) == (1337, 99, 255)
    assert len(states) == len(inputs) == 1322
    target = 0 if swapped else 1
    # Compare complete post-commit checkpoints separately from the NKMR witness.
    # The unsegmented player-arena base includes the ordinary target domains.
    for original, saved in zip(states, inputs):
        assert original[:2] == saved[:2]
        mask1, mask2 = original[3]
        assert original[2] == 60001 + 20 * (mask1 is not None) + 40 * (mask2 is not None)
    for number in (1, 2):
        events = [(f, kind) for r, f, a, b, _, names in inputs if r == number and f < 180
                  for kind in names.split(",") if kind in ("Blocked", "Hit")]
        assert events == [(68, "Blocked"), (77, "Blocked"), (86, "Blocked"),
                          (115, "Blocked"), (124, "Hit"), (161, "Hit")]
        by_frame = {row[1]: row for row in states if row[0] == number}
        assert by_frame[11][3:6] == ((None, None), (0, 0), (1000, 1000))
        lock = 1 << 31
        for frame, segment, group, health in [(68, 1, 0, 998), (77, 3, 0, 996), (86, 7, 0, 994),
                                              (115, 1, 0, 992), (124, 3, lock, 975), (133, 3, lock, 975),
                                              (161, 1, lock, 964), (177, 1, lock, 964)]:
            assert tuple(x[target] for x in by_frame[frame][3:6]) == (segment, group, health)
        assert by_frame[671][5][target] == 0
        if mirror:
            assert by_frame[189][2:6] == (60061, (1, 1), (lock, lock), (971, 964))
        assert (number, 671) in [(r, f) for r, f, *_, e in inputs if e == "Knockout,RoundEnded"]
    actor = 1 - target
    for frame, start, segment, status in [(68, 65, 1, "SegmentSpent"), (86, 65, 3, "SegmentSpent"),
                                          (124, 112, 2, "HitLocked"), (133, 112, 3, "HitLocked"),
                                          (161, 158, 1, "HitLocked")]:
        mark = (f"[StrikeAudit] logic={frame} fighter={actor} target={target} move=WindowStrike "
                f"started={start} box={segment - 1} mode=HitOnly group=0 segment={segment} status={status} ")
        assert log.count(mark) == 2, mark
    return inputs, states, result


def verify_play(log, flow, recorded):
    inputs, states, result = recorded
    assert not any(row["matchError"] for row in flow.values())
    assert flow[60]["matchFiles"] == 1 and flow[90]["matchChecking"] and not flow[120]["matchChecking"]
    assert flow[180]["matchPaused"] and flow[210]["matchPaused"]
    assert (flow[180]["logic"], flow[210]["logic"]) == (68, 71)
    assert flow[270]["matchSpeed"] == 4
    assert flow[420]["matchPaused"] and flow[420]["phase"] == "BetweenRounds"
    assert flow[450]["matchPaused"] and flow[450]["round"] == 2 and flow[450]["logic"] == 12
    assert flow[720]["round"] == 1 and flow[720]["matchSpeed"] == 1
    assert flow[1200]["screen"] == "MatchReplays" and flow[1260]["screen"] == "MainMenu"
    for render in (690, 1140):
        assert flow[render]["matchEnded"]
        assert all(flow[render][key] == result[key] for key in RESULT)
    first, restart = log.split("[UiCapture] frame=710 key=Home down\n")
    for part in (first, restart):
        assert steps(part) == inputs
        assert checkpoints(part) == states
    # Input.ParseInputEvent delivers each press after the current process
    # callback. Count between release markers so both edges use the new rate.
    span = first.split("frame=242 key=F5 up\n")[1].split("frame=256 key=F5 up\n")[0]
    assert len(steps(span)) == 2 * 14
    assert flow[330]["logic"] - flow[270]["logic"] == 4 * 60
    assert len(steps(first.split("frame=400 key=F3 down\n")[1].split("frame=460 key=F3 down\n")[0])) == 1


def verify_regular(engine, project, folder, source, observed):
    inputs, _, result = observed
    for name, enable in (("disabled", False), ("unsaved", True)):
        case = folder / name
        home = profile(case)
        home.mkdir(parents=True)
        (home / "settings.json").write_text('{"language":"en"}', encoding="utf8")
        flags = record(enable=enable, save=not enable)
        log, flow = launch(engine, case, "record", flags, regular=project)
        assert flow[150]["matchArmed"] == enable
        assert not any(row["matchError"] or row["matchSaved"] for row in flow.values())
        assert flow[2100]["screen"] == "Results"
        assert all(flow[2100][key] == result[key] for key in RESULT)
        assert steps(log) == (inputs if enable else [])
        assert not checkpoints(log) and not list(home.rglob("*.nkmr"))
    replay_copy(engine, project, folder / "regular", source, observed)
    return {"disabledFiles": 0, "unsavedFiles": 0, "regularReplayed": len(inputs) * 2}


def replay_copy(engine, project, case, source, observed):
    inputs, _, result = observed
    directory = profile(case) / "match_replays"
    directory.mkdir(parents=True)
    (directory.parent / "settings.json").write_text('{"language":"en"}', encoding="utf8")
    copy = directory / source.name
    shutil.copyfile(source, copy)
    log, flow = launch(engine, case, "play", replay(), regular=project)
    verify_play(log, flow, (inputs, [], result))
    assert list(directory.iterdir()) == [copy] and copy.read_bytes() == source.read_bytes()
    return {"commits": len(inputs), "regularReplayed": len(inputs) * 2,
            "wins": [result["wins1"], result["wins2"]]}


def replay_fixture(engine, project, out, original):
    """Read only a previously verified synthetic run from this tool, never a player profile."""
    summary = {}
    for name in ("first", "swapped", "mirror"):
        case = original / name
        source, = (profile(case) / "match_replays").glob("*.nkmr")
        log = (case / "record/engine.log").read_text(encoding="utf-8-sig")
        flow = {row["render"]: row for row in (json.loads(line[12:]) for line in log.splitlines()
                                               if line.startswith("[FlowAudit] "))}
        observed = verify_record(log, flow, source.read_bytes(), name == "swapped", name == "mirror")
        summary[name] = replay_copy(engine, project, out / name, source, observed)
        print(name, summary[name], flush=True)
    (out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf8")


def exercise(engine, folder, swapped=False, mirror=False, old=None, regular=None):
    language = "en" if swapped else "zh_CN"
    home = profile(folder)
    home.mkdir(parents=True)
    (home / "settings.json").write_text(json.dumps({"language": language}), encoding="utf8")
    log, flow = launch(engine, folder, "record", record(swapped, mirror))
    path, = (home / "match_replays").iterdir()
    archive = path.read_bytes()
    observed = verify_record(log, flow, archive, swapped, mirror)
    if not mirror:
        reject_config(engine, folder, language, V3)
        if swapped:
            reject_config(engine, folder, language, V2)
        else:
            reject_config(engine, folder, language, "segment")
            if old:
                reject_config(engine, folder, language, "legacy", old)
    played, flow = launch(engine, folder, "play", replay())
    verify_play(played, flow, observed)
    saved, = (home / "match_replays").iterdir()
    assert path == saved and saved.read_bytes() == archive
    extra = verify_regular(engine, regular, folder, saved, observed) if regular else {}
    return dict(**extra, commits=len(observed[0]), replayed=2 * len(observed[0]),
                formats=dict(Counter(row[2] for row in observed[1])), wins=[flow[690]["wins1"], flow[690]["wins2"]])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--old-project", type=Path, help="Built b988f8d project to check v3 rejection")
    parser.add_argument("--regular-project", type=Path, help="Separate normal build to verify opt-in and playback")
    parser.add_argument("--replay-fixture", type=Path, help="Replay the three synthetic recordings from an earlier run")
    args = parser.parse_args()
    if sys.platform not in ("linux", "win32") or not __debug__:
        parser.error("Use standard assertions with a Linux or Windows profile.")
    out = args.out.resolve()
    out.mkdir(parents=True)
    summary = {}
    old = args.old_project.resolve() if args.old_project else None
    regular = args.regular_project.resolve() if args.regular_project else None
    if args.replay_fixture:
        if old or not regular:
            parser.error("Use --replay-fixture with --regular-project only.")
        return replay_fixture(args.godot.resolve(), regular, out, args.replay_fixture.resolve())
    for name in ("first", "swapped", "mirror"):
        summary[name] = exercise(args.godot.resolve(), out / name, name == "swapped", name == "mirror",
                                 old, regular if name == "first" else None)
        print(name, summary[name], flush=True)
    (out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf8")


if __name__ == "__main__":
    main()
