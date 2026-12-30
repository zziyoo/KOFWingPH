"""Cross-play NKMR v1 between two built Godot projects using a synthetic, unsegmented fixture.

Use --history for offline comparison against the four outputs of local_match_replay.py.
No historical match or source roster is passed to a running game.
"""
import argparse
from hashlib import sha256
from io import BytesIO
import json
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from local_match_replay import keys, steps

BIN = Path(".godot/mono/temp/bin/Debug")
IDS = ("ContactGroupExampleA", "ContactGroupExampleB", "compat-arena")
RESULT = ("p1", "p2", "stage", "round", "logic", "phase", "reason", "wins1", "wins2", "timer", "health", "power")


def make_project(source, target, example):
    """Copy only the built runtime, scene scripts and localization. No art, sound or roster."""
    target.mkdir()
    shutil.copyfile(source / "project.godot", target / "project.godot")
    for part in (BIN, "scenes", "scripts", "data/localization"):
        shutil.copytree(source / part, target / part)
    data = target / "data"
    characters = []
    for fid in IDS[:2]:
        fighter = dict(example, fighterId=fid)
        (data / f"{fid}.json").write_text(json.dumps(fighter), encoding="utf8")
        characters.append(dict(fighterId=fid, displayName=fid, subtitle="", mode="test",
                               fighterPath=f"res://data/{fid}.json", visualId=fid, portrait="", fullBody=""))
    (data / "roster.json").write_text(json.dumps(dict(schemaVersion=1, characters=characters)), encoding="utf8")
    arena = dict(schemaVersion=1, stageId=IDS[2], displayName="Test Arena", author="", source="synthetic",
                 localCoord=[320, 240], worldScale=1, zOffset=155, playBounds=dict(left=-250, right=250),
                 camera=dict(startX=0, startY=0, boundLeft=-90, boundRight=90, boundHigh=-25, boundLow=0,
                             verticalFollow=0.2, floorTension=0, tension=50),
                 player=dict(p1StartX=-30, p2StartX=30), layers=[])
    (data / "stages").mkdir()
    (data / "stages/test.json").write_text(json.dumps(arena), encoding="utf8")
    return {dll: sha256((target / BIN / dll).read_bytes()).hexdigest()
            for dll in ("NewKOF.dll", "NewKOF.BattleCore.dll")}


def decode(data, expected):
    """Validate file framing, checksum and committed input/witness rows against the recording log."""
    assert sha256(data[:-32]).digest() == data[-32:], "Bad file checksum"
    body = BytesIO(data[:-32])

    def read(fmt):
        codec = struct.Struct("<" + fmt)
        return codec.unpack(body.read(codec.size))

    assert read("4s4i") == (b"NKMR", 1, 23, 60, 30)
    ids = tuple(body.read(read("B")[0]).decode("ascii") for _ in range(3))
    config = body.read(64)
    assert re.fullmatch(b"[0-9A-F]{64}", config)
    seed, wins, limit, seconds, buffer, rounds = read("I5B")
    assert (wins, limit, rounds) == (2, 5, 2)
    index = 0
    for number in range(1, rounds + 1):
        opening, count = read("Bi")
        assert opening == 11 and 1 <= count <= 36000
        for frame in range(opening + count):
            tick, a, b = read("iHH")
            assert tick == frame and (a | b) <= 511
            if frame < opening:
                continue
            row = (number, frame, a, b, body.read(32).hex().upper())
            assert row == expected[index][:5], ("Archive differs from log", number, frame)
            index += 1
    assert index == len(expected) and not body.read()
    return ids, config, seed, seconds, buffer


def historical(folder):
    # These artifacts never enter a Godot profile. Inspect only the four named test runs.
    result = {}
    for name, phase, count in (("duel", "record", 264), ("swap", "record", 264),
                               ("knockout", "knockout", 2908), ("restart", "restart", 264)):
        case = folder / name
        path, = case.glob("*/[Gg]odot/app_userdata/NewKOF/match_replays/*.nkmr")
        rows = steps((case / phase / "engine.log").read_text(encoding="utf-8-sig"))
        if name == "restart":
            assert len(rows) == 45 + count
            rows = rows[45:]  # The pause-menu restart discarded the initial partial round.
        assert len(rows) == count
        decode(path.read_bytes(), rows)
        result[name] = count
    return result


def record_keys():
    taps = [(12, "Enter"), (40, "Enter"), (76, "J"), (97, "Comma"), (125, "F7"), (160, "Enter"),
            (331, "S", 34), (338, "Down", 29), (1170, "F7")]
    # P1's 26A, then each player's 5C. Replay both rounds with the same logical inputs.
    moves = [(24, "S", 6), (30, "D", 6), (30, "J", 3), (30, "Down", 7),
             (66, "Slash", 3), (98, "U", 3), (113, "U", 3)]
    return ["--ui-round-time=2", "--ui-rounds=2", "--ui-quit-frame=1230",
            *keys(taps), *keys(moves, "ui-logic-key")]


def launch(engine, project, folder, match=None, reject_stage=False):
    profile = folder / "XDG_DATA_HOME/godot/app_userdata/NewKOF"
    profile.mkdir(parents=True)
    settings = profile / "settings.json"
    settings.write_text(json.dumps({"language": "en", "actionBufferFrames": 6 if match is None else 0}))
    initial = settings.read_bytes()
    replays = profile / "match_replays"
    if match is None:
        flags = record_keys()
    else:
        replays.mkdir()
        (replays / "synthetic.nkmr").write_bytes(match)
        flags = ["--ui-quit-frame=493", *keys([(12, "Enter"), (40, "F11"), (89, "Enter"), (440, "Escape")])]
        if reject_stage:
            flags = ["--ui-menu-audit", "--ui-quit-frame=150", *keys([(12, "Enter"), (40, "F11"), (89, "Enter")])]
    env = dict(os.environ, **{key: str(folder / key) for key in
                            ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME")})
    cmd = [str(engine), "--headless", "--path", str(project), "--fixed-fps", "60",
           "--log-file", str(folder / "engine.log"), "--", "--no-preload", "--ui-flow-audit",
           "--local-match-audit", *flags]
    (folder / "args.json").write_text(json.dumps(cmd, indent=2))
    with (folder / "console.log").open("wb") as stream:
        subprocess.run(cmd, env=env, cwd=project, stdout=stream, stderr=subprocess.STDOUT, timeout=180, check=True)
    log = (folder / "engine.log").read_text(encoding="utf-8-sig")
    errors = [line for line in log.splitlines() if "ERROR:" in line or "Exception:" in line or "帧积压" in line]
    assert not errors, (folder, errors[:3])
    assert settings.read_bytes() == initial
    flow = {row["render"]: row for row in (json.loads(line[12:]) for line in log.splitlines()
                                            if line.startswith("[FlowAudit] "))}
    assert flow[30]["count"] == 2 and tuple(flow[30][k] for k in RESULT[:3]) == IDS
    path, = replays.glob("*.nkmr")
    data = path.read_bytes()
    rows = steps(log)
    if reject_stage:
        assert data == match and not rows and f"[MvpStage] id={IDS[2]} " in log
        state = flow[120]
        assert state["screen"] == "MatchReplays" and state["matchError"] and not state["battle"]
        strings = json.loads((project / "data/localization/en.json").read_text(encoding="utf-8-sig"))
        menus = (json.loads(line[12:]) for line in log.splitlines() if line.startswith("[MenuAudit] "))
        labels, = (menu["labels"] for menu in menus if menu["render"] == 120)
        assert strings["replays.configMismatch"] in [label["text"] for label in labels]
        return
    assert not any(row["matchError"] for row in flow.values()), ("Match rejected", folder)
    if match is None:
        assert flow[150]["matchArmed"] and flow[1200]["matchSaved"] and flow[1200]["screen"] == "Results"
        result = flow[1200]
        ids, _, _, seconds, buffer = decode(data, rows)
        assert (ids, seconds, buffer) == (IDS, 2, 6)
        assert all(health < 1000 for health in result["health"]), result["health"]
        assert any(a and b for _, _, a, b, *_ in rows)
    else:
        assert data == match and flow[60]["screen"] == "MatchReplays" and flow[60]["matchFiles"] == 1
        assert flow[90]["matchChecking"] and flow[120]["matchPlayback"]
        assert flow[420]["matchEnded"] and flow[450]["screen"] == "MatchReplays"
        result = flow[420]
    assert result["round"] == 2 and result["phase"] == "MatchFinished"
    return data, rows, {key: result[key] for key in RESULT}


def compare(reference, replay):
    original, expected, result = reference
    data, actual, end = replay
    assert len(actual) == len(expected), ("Frame count", len(actual), len(expected))
    for live, row in zip(expected, actual):
        assert row == live, ("First divergent frame", live, row)
    assert result == end, ("Match result", result, end)
    assert original == data, "Identical inputs generated different NKMR bytes"
    return {"frames": len(expected), "result": end, "sha256": sha256(data).hexdigest()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("godot", "old-project", "new-project", "out"):
        parser.add_argument("--" + arg, type=Path, required=True)
    parser.add_argument("--history", type=Path, help="Offline output directory of local_match_replay.py")
    args = parser.parse_args()
    if sys.platform != "linux" or not __debug__:
        parser.error("Run with standard assertions and isolated Linux XDG profiles.")
    old, new = args.old_project.resolve(), args.new_project.resolve()
    assert not old.samefile(new), "Use two distinct built project roots"
    example = json.loads((new / "docs/examples/ContactGroupExample.fighter.json").read_text(encoding="utf8"))
    assert example["schemaVersion"] == 2 and example["fighterId"] == "ContactGroupExample"
    assert not any("segment" in k.lower() for m in example["moves"] for a in m["attacks"] for k in a)
    engine, out = args.godot.resolve(), args.out.resolve()
    out.mkdir(parents=True)
    summary = {"format": dict(schema=1, core=23, hz=60, state=30)}
    if args.history:
        summary["offlineOnly"] = historical(args.history)
        print("Offline input and witness rows", summary["offlineOnly"], flush=True)
    with tempfile.TemporaryDirectory(prefix="projects-", dir=out) as temp:
        projects = {name: Path(temp) / name for name in ("old", "new")}
        builds = {name: make_project(root, projects[name], example) for name, root in (("old", old), ("new", new))}
        for dll in builds["old"]:
            assert builds["old"][dll] != builds["new"][dll], ("Duplicate binary", dll)
        summary["builds"] = builds
        (out / "builds.json").write_text(json.dumps(builds, indent=2))
        records = {}
        for name, project in projects.items():
            records[name] = launch(engine, project, out / f"{name}-record")
            print(name, "recorded", len(records[name][1]), "commits", flush=True)
        for start, target in (("old", "new"), ("new", "old")):
            name = f"{start}-to-{target}"
            replay = launch(engine, projects[target], out / name, records[start][0])
            summary[name] = compare(records[start], replay)
            print(name, summary[name], flush=True)
        compare(records["old"], records["new"])
        summary["byteIdentical"] = True
        # StageRuntime derives the arena edges from camera limits and viewport
        # width. Change just the left edge of the temporary, synthetic stage.
        stage = projects["new"] / "data/stages/test.json"
        arena = json.loads(stage.read_bytes())
        arena["camera"]["boundLeft"] -= 1
        stage.write_text(json.dumps(arena), encoding="utf8")
        launch(engine, projects["new"], out / "changed-stage", records["old"][0], reject_stage=True)
        summary["changedArenaRejected"] = True
    (out / "summary.json").write_text(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
