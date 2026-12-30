"""Exercise opt-in local PvP recording and playback in independent Godot processes.

Run after importing and building NewKOF. Each case owns a new Godot user profile.
Only menu and fight inputs are injected, never match state or simulated results.
"""
import argparse
from hashlib import sha256
from io import BytesIO
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]


def keys(sequence, clock="ui-key"):
    for frame, key, *hold in sequence:
        yield f"--{clock}={frame}:down:{key}"
        yield f"--{clock}={frame + (hold or [1])[0]}:up:{key}"


def live(enable=True, save=True, swapped=False):
    taps = [(12, "Enter"), (40, "Enter"), (76, "J"), (97, "Comma"), (160, "Enter"),
            (331, "S", 34), (338, "Down", 29)]
    if swapped:
        taps.extend([(65, "D"), (65, "Left"), (110, "Right")])
    if enable:
        taps.append((125, "F7"))
    if save:
        taps.extend([(1170, "F7"), (1210, "F7")])
    # UiCapture re-arms these logical inputs on each new round.
    moves = ([(24, "Down", 6), (27, "Left", 6), (30, "Comma", 3), (30, "S", 7), (83, "J", 3)]
             if swapped else [(24, "S", 6), (27, "D", 6), (30, "J", 3), (30, "Down", 7), (83, "Comma", 3)])
    return ["--ui-round-time=2", "--ui-rounds=2", "--ui-quit-frame=1250",
            *keys(sorted(taps)), *keys(moves, "ui-logic-key")] + (["--damage-seed=246801357"] if swapped else [])


def launch(engine, folder, phase, flags, language, buffer=None, fps=60):
    run = folder / phase
    run.mkdir(parents=True)
    app = "APPDATA/Godot" if sys.platform == "win32" else "XDG_DATA_HOME/godot"
    profile = folder / app / "app_userdata/NewKOF"
    profile.mkdir(parents=True, exist_ok=True)
    settings = profile / "settings.json"
    settings.write_text(json.dumps({"language": language, "actionBufferFrames": buffer}), encoding="utf8")
    original = settings.read_bytes()
    env = dict(os.environ, **{key: str(folder / key) for key in
               ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "APPDATA", "LOCALAPPDATA")})
    cmd = [str(engine), "--headless", "--path", str(ROOT), "--fixed-fps", str(fps),
           "--log-file", str(run / "engine.log"), "--", "--no-preload",
           "--ui-flow-audit", "--ui-menu-audit", "--local-match-audit", *flags]
    (run / "args.json").write_text(json.dumps(cmd, indent=2), encoding="utf8")
    with (run / "console.log").open("wb") as stream:
        subprocess.run(cmd, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=360)
    assert settings.read_bytes() == original, f"{phase} unexpectedly changed the player settings"
    log = (run / "engine.log").read_text(encoding="utf-8-sig")
    errors = [line for line in log.splitlines() if "ERROR:" in line or "Exception:" in line or "帧积压" in line]
    assert not errors, errors[:5]
    flow = {s["render"]: s for s in (json.loads(line[12:]) for line in log.splitlines()
                                      if line.startswith("[FlowAudit] "))}
    verify_menu(log, flow, language, phase)
    assert flow[30]["mainId"] == "menu.pvp"
    assert not any(row.get("matchError") for row in flow.values()), run
    return profile / "match_replays", log, flow


def verify_menu(log, flow, language, phase):
    labels = {s["render"]: s["labels"] for s in (json.loads(line[12:]) for line in log.splitlines()
                                                  if line.startswith("[MenuAudit] "))}
    strings = json.loads((ROOT / "data/localization" / f"{language}.json").read_text(encoding="utf-8-sig"))

    def check(t, key, shortcut=""):
        expected = (shortcut + " " + strings[key]).split()
        matches = [label for label in labels[t] if label["text"].split() == expected]
        assert matches, (language, t, key)
        assert matches[0]["neededWidth"] <= matches[0]["width"], matches[0]

    check(30, "menu.pvp")
    if flow[60]["screen"] == "MatchReplays":
        details = [label for label in labels[60] if strings["replays.seed"] in label["text"]]
        assert len(details) == 1 and details[0]["neededWidth"] <= details[0]["width"]
        detail = details[0]["text"]
        assert "v1" in detail and "Core 23" in detail and "60 Hz" in detail
        if language == "en":
            assert "UNDERGROUND SORCERY LAB" in detail or "TWIN DRAGON TOWER" in detail
    if phase == "restart":
        check(1440, "replays.save", "F7")
        check(1470, "replays.saved")
        return
    if phase == "knockout":
        check(150, "replays.on", "F7")
        check(3900, "replays.save", "F7")
        check(4110, "replays.saved")
    elif phase == "watch-ko" or phase.startswith("rate-"):
        check(60, "replays.title")
    elif phase == "record":
        check(120, "replays.off", "F7")
        check(150, "replays.on" if flow[150]["matchArmed"] else "replays.off", "F7")
        if flow[150]["matchArmed"]:
            check(1140, "replays.save", "F7")
            if flow[1200]["matchSaved"]:
                check(1200, "replays.saved")
        else:
            assert not any("F7" in label["text"] for label in labels[1140])
    else:
        check(30, "replays.title", "F11")
        for t in (60, 720):
            check(t, "replays.title")
            check(t, "replays.listHelp")


def playback():
    taps = [(12, "Enter"), (40, "F11"), (89, "Enter"), (130, "F3"),
            (155, "F10"), (165, "F10"), (175, "F10"), (185, "F5"), (212, "F3"),
            (229, "F5"), (244, "F5"), (255, "F3"), (275, "F10"), (305, "F3"),
            (335, "F5"), (460, "Home"), (500, "F5"), (552, "F5"),
            (710, "Escape"), (730, "Escape")]
    # Hold both seats' attack buttons while paused, while playing and after Home.
    # The directional holds also serve as timing markers for the speed checks.
    for start, duration in [(142, 53), (209, 115), (468, 146)]:
        taps.extend([(start, "J", duration), (start, "Comma", duration)])
    taps.extend([(214, "W", 10), (231, "Right", 9), (308, "Up", 10)])
    return ["--ui-quit-frame=765", *keys(sorted(taps))]


def steps(log):
    pattern = (r"^\[LocalMatchStep\] round=(\d+) frame=(\d+) input=(\d+),(\d+) "
               r"digest=([0-9A-F]{64}) events=(\S*)$")
    rows = [(int(r), int(f), int(a), int(b), digest, events)
            for r, f, a, b, digest, events in re.findall(pattern, log, re.M)]
    assert len(rows) == log.count("[LocalMatchStep]"), "Malformed local match audit line"
    return rows


def verify_file(data, ids, live_steps, swapped):
    """Decode independently to compare each stored input and witness to live play."""
    assert sha256(data[:-32]).digest() == data[-32:]
    body = BytesIO(data[:-32])

    def read(fmt):
        codec = struct.Struct("<" + fmt)
        return codec.unpack(body.read(codec.size))

    assert read("4s4i") == (b"NKMR", 1, 23, 60, 30)
    assert tuple(body.read(read("B")[0]).decode("ascii") for _ in range(3)) == ids
    assert re.fullmatch(rb"[0-9A-F]{64}", body.read(64))
    seed, wins, limit, seconds, buffer, rounds = read("I5B")
    assert (wins, limit, seconds, buffer, rounds) == (2, 5, 2, 7 if swapped else 255, 2)
    if swapped:
        assert seed == 246801357
    for number in range(1, rounds + 1):
        opening, count = read("Bi")
        assert (opening, count) == (11, 132), (number, opening, count)
        samples = [read("iHH") for _ in range(opening)]
        assert [f for f, _, _ in samples] == list(range(opening))
        if number == 1:
            assert samples[-1][1:] == (2, 2), samples
        else:
            assert all((a, b) == (0, 0) for _, a, b in samples), samples
        group = [row for row in live_steps if row[0] == number]
        assert len(group) == count
        assert any("ProjectileHit" in row[-1].split(",") for row in group)
        # UiCapture dispatches at logic 30. The input buffer commits the three-frame hold at 32..34.
        chord = (2, 20) if swapped else (24, 2)
        assert [row[1] for row in group if row[2:4] == chord] == [32, 33, 34]
        for index, row in enumerate(group, opening):
            frame, a, b, digest = read("iHH32s")
            assert frame == index and row[:5] == (number, frame, a, b, digest.hex().upper()), row
    assert not body.read() and len(live_steps) == 264


def verify_playback(log, flow, expected, result):
    assert flow[60]["screen"] == "MatchReplays" and flow[60]["matchFiles"] == 1
    assert flow[90]["matchChecking"] and not flow[120]["matchChecking"]
    assert flow[120]["matchPlayback"] and not flow[120]["matchPaused"]
    assert all(flow[t]["matchPaused"] for t in (150, 180, 210, 270, 300))
    assert flow[150]["logic"] + 3 == flow[180]["logic"] == flow[210]["logic"]
    assert [flow[t]["matchSpeed"] for t in (120, 210, 240, 270)] == [1, 2, 4, 1]
    assert flow[270]["phase"] == "BetweenRounds"
    assert flow[300]["round"] == 2 and flow[300]["logic"] == 12
    assert not flow[330]["matchPaused"]
    for start, key, duration, speed in [(214, "W", 10, 2), (231, "Right", 9, 4), (308, "Up", 10, 1)]:
        segment = log.split(f"[UiCapture] frame={start} key={key} down\n")[1]
        segment, _ = segment.split(f"[UiCapture] frame={start + duration} key={key} up\n")
        assert len(steps(segment)) == duration * speed, (start, speed, len(steps(segment)))
    assert flow[450]["matchSpeed"] == 2 and flow[480]["matchSpeed"] == 1
    assert flow[480]["round"] == 1 and flow[480]["logic"] > 11 and not flow[480]["matchPaused"]
    for t in (420, 450, 660, 690):
        row = flow[t]
        assert row["screen"] == "Battle" and row["matchEnded"] and row["phase"] == "MatchFinished"
        for key in ("p1", "p2", "stage", "round", "logic", "reason", "wins1", "wins2", "timer", "health", "power"):
            assert row[key] == result[key], (t, key, row[key], result[key])
    assert flow[720]["screen"] == "MatchReplays" and flow[720]["matchFiles"] == 1
    assert flow[750]["screen"] == "MainMenu"
    for key in ("p1", "p2", "stage"):
        assert flow[750][key] == flow[30][key], ("Selection leaked out of playback", key)
    before, restart = log.split("[UiCapture] frame=460 key=Home down\n")
    for label, part in (("auto", before), ("Home", restart)):
        rows = steps(part)
        assert len(rows) == len(expected), (label, len(rows), len(expected))
        for row, recorded in zip(rows, expected):
            assert row == recorded, (label, row, recorded)


def run_case(engine, folder, enable=True, save=True, swapped=False):
    language = "en" if swapped else "zh_CN"
    directory, log, flow = launch(engine, folder, "record", live(enable, save, swapped),
                                  language, 7 if swapped else None)
    assert flow[60]["screen"] == "CharacterSelect"
    assert flow[90]["ready1"] and not flow[90]["ready2"] and flow[120]["screen"] == "StageSelect"
    assert flow[510]["phase"] == "BetweenRounds" and flow[750]["round"] == 2
    result = flow[1140]
    assert result["screen"] == "Results" and result["phase"] == "MatchFinished"
    assert (result["wins1"], result["wins2"]) == ((0, 2) if swapped else (2, 0))
    assert min(result["health"]) < 1000
    files = list(directory.glob("*"))
    if enable and save:
        assert len(files) == 1, ("F7 at stage selection and F7 at results did not save one local PvP match", files)
    else:
        assert not files, ("Unexpected recording", files)
    assert not flow[120]["matchArmed"] and flow[150]["matchArmed"] == enable
    assert not result["matchSaved"] and flow[1200]["matchSaved"] == (enable and save)
    if not files:
        return {"files": 0}
    path, = files
    assert re.fullmatch(r"\d{8}-\d{6}-\d{7}-[0-9a-fA-F]{32}\.nkmr", path.name)
    terry = "TerryStrongRisingTackle"
    ids = ((terry + "Mode2", terry, "wing-underground-lab") if swapped else
           (terry, terry + "Mode2", "wing-twin-dragon-tower"))
    assert tuple(result[k] for k in ("p1", "p2", "stage")) == ids
    data = path.read_bytes()
    expected = steps(log)
    verify_file(data, ids, expected, swapped)
    # Start a fresh process with different current settings and no match-rule overrides.
    _, log, replay = launch(engine, folder, "play", playback(), language, None if swapped else 4)
    verify_playback(log, replay, expected, result)
    assert list(directory.glob("*")) == files and path.read_bytes() == data
    return {"files": 1, "language": language, "selection": ids, "rounds": 2, "openingInputs": 22,
            "liveFrames": len(expected), "replayFramesCompared": 2 * len(expected)}


def run_restart(engine, folder):
    # Discard a partially played round via the real pause menu. Saving and
    # choosing a rematch must not implicitly arm the following match.
    flags = [k for k in live(save=False) if not k.startswith("--ui-quit-frame=")]
    flags += ["--ui-quit-frame=1570", *keys([(400, "Escape"), (421, "Down"), (437, "Enter"),
                                            (1450, "F7"), (1490, "Enter")])]
    directory, log, flow = launch(engine, folder, "restart", flags, "en")
    assert flow[420]["pauseMenu"] and flow[450]["logic"] == 0 and flow[450]["matchArmed"]
    assert flow[1470]["matchSaved"] and flow[1500]["screen"] == "Versus"
    assert not flow[1500]["matchArmed"] and not flow[1500]["matchSaved"]
    path, = directory.glob("*.nkmr")
    data = path.read_bytes()
    before, second = log.split("[UiCapture] frame=437 key=Enter down\n")
    expected = steps(second)
    assert len(steps(before)) == 45 and len(expected) == 264
    _, watch, replay = launch(engine, folder, "play", playback(), "en")
    verify_playback(watch, replay, expected, flow[1470])
    assert path.read_bytes() == data
    return dict(files=1, rounds=2, discardedFrames=45, liveFrames=264, replayFramesCompared=528)


def run_rates(engine, folder):
    # Reuse the opt-in duel generated above. Only the render interval changes.
    expected = steps((folder / "record/engine.log").read_text(encoding="utf-8-sig"))
    assert len(expected) == 264
    flags = ["--ui-quit-frame=423", *keys([(12, "Enter"), (40, "F11"), (89, "Enter"),
             (130, "F3"), (155, "F10"), (191, "F3"), (205, "F5"), (221, "F5")])]
    first = {}
    for fps in (30, 120):
        _, log, flow = launch(engine, folder, f"rate-{fps}", flags, "zh_CN", fps=fps)
        assert flow[150]["matchPaused"] and flow[180]["matchPaused"]
        first[fps] = flow[150]["logic"]
        assert flow[180]["logic"] == first[fps] + 1
        assert flow[420]["matchEnded"] and flow[420]["matchSpeed"] == 4
        assert steps(log) == expected
    assert first[30] > first[120] > 11
    return dict(firstPause=first, replayFramesCompared=2 * len(expected))


def run_ko(engine, folder):
    # Stock first-to-two / 99 s rules. Select RB2 and walk into repeated real
    # throws. Continue holding on both seats throughout each knockout outro.
    taps = [(12, "Enter"), (40, "Enter"), (60, "A"), (76, "J"), (97, "Comma"), (160, "Enter")]
    moves = [(24, "D", 1720), (260, "Down", 1480), *((t, "K", 3) for t in range(84, 1600, 110))]
    flags = ["--ui-quit-frame=4140", "--ui-mouse=125:Left:410:648", "--ui-mouse=4050:Left:600:536",
             *keys(taps), *keys(moves, "ui-logic-key")]
    directory, log, flow = launch(engine, folder, "knockout", flags, "en")
    assert flow[150]["matchArmed"] and flow[4110]["matchSaved"]
    assert flow[3900]["p1"] == "TerryStrongRisingTackleMode1"
    assert flow[3900]["wins1"] == 2 and flow[3900]["health"] == [1000, 0]
    path, = directory.glob("*.nkmr")
    data = path.read_bytes()
    expected = steps(log)
    assert len(expected) == 2908
    assert [(r, f) for r, f, *_, events in expected if events == "Knockout,RoundEnded"] == [(1, 1464), (2, 1464)]
    masked = re.compile(r"^\[LocalMatchMasked\] round=(\d+) frame=(\d+) effective=0,0$", re.M)
    assert len(masked.findall(log)) == 70
    assert all(a and b for r, f, a, b, *_ in expected if f > 1429)
    flags = ["--ui-quit-frame=1100", "--ui-mouse=40:Left:205:630", "--ui-mouse=89:Left:480:177",
             *keys([(12, "Enter"), (170, "F5"), (180, "F5"), (210, "J", 500), (420, "Left", 270)])]
    _, played, watch = launch(engine, folder, "watch-ko", flags, "en")
    assert watch[90]["matchChecking"] and watch[210]["matchSpeed"] == 4
    assert watch[1080]["matchEnded"] and watch[1080]["wins1"] == 2
    assert steps(played) == expected and masked.findall(played) == masked.findall(log)
    assert path.read_bytes() == data
    return dict(files=1, rounds=2, knockoutOutros=2, maskedFrames=70,
                liveFrames=len(expected), replayFramesCompared=len(expected))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    if sys.platform not in ("linux", "win32"):
        raise SystemExit("Use an isolated Linux or Windows profile.")
    out = args.out.resolve()
    out.mkdir(parents=True)
    cases = {"duel": {}, "swap": {"swapped": True}, "disabled": {"enable": False}, "unsaved": {"save": False}}
    summary = {}
    for name, flags in cases.items():
        summary[name] = run_case(args.godot.resolve(), out / name, **flags)
        print(name, summary[name], flush=True)
    summary["knockout"] = run_ko(args.godot.resolve(), out / "knockout")
    summary["restart"] = run_restart(args.godot.resolve(), out / "restart")
    summary["rates"] = run_rates(args.godot.resolve(), out / "duel")
    print("knockout", summary["knockout"], "restart", summary["restart"], flush=True)
    (out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf8")


if __name__ == "__main__":
    main()
