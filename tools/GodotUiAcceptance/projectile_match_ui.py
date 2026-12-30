"""Opt-in NKMR round trip driven only by menu and fight inputs on public synthetic data.

Use a regular Debug build and a fresh Linux output directory. The generated
fighters, stage and roster live only inside a temporary test project.
"""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

from local_match_compatibility import make_project, IDS, RESULT, decode, compare
from local_match_replay import ROOT, keys, steps


def fighter(fid, points):
    base = json.loads((ROOT / "docs/examples/SegmentedStrike.fighter.json").read_bytes())
    extra = json.loads((ROOT / "tests/fixtures/contact-projectile/actions.json").read_bytes())
    base["fighterId"] = fid
    for key in ("commands", "moves"):
        base[key].extend(extra[key])
    orb = extra["moves"][0]["projectiles"][0]
    orb["sourcePriorityPoints"] = points
    box = orb["interaction"]["clashHitbox"]
    span = orb["timeline"]["hitSpans"][0]
    span["clashHitbox"] = box
    if points > 1:
        # Same controlled geometry as LateReflectTransfersASpentShotAndChangesWhichControllerCanFire.
        orb["speedX"]["numerator"] = 0
        orb["hit"]["offsetForward"]["numerator"] = 10
        box["maxX"]["numerator"] = 34
        span["localHitbox"]["minY"]["numerator"] = 80
        span["localHitbox"]["maxY"]["numerator"] = 90
    return base


def record_keys(actor, reflect, *, finish=None):
    taps = [(12, "Enter"), (40, "Enter"), (76, "J"), (97, "Comma"), (125, "F7"),
            (160, "Enter"), (2150, "F7"), (2180, "F7")]
    down, forward, punch, away, response, kick = (("Down", "Left", "Comma", "A", "I", "Slash")
                                                   if actor else ("S", "D", "J", "Right", "Semicolon", "U"))
    moves = [(22, "K"), (22, "Period"), (26, down, 2), (28, forward, 2), (29, punch), (32, away)]
    if reflect:
        moves.extend([(26, response), (56, "K"), (56, "Period")])
    moves.extend(finish if finish is not None else ((frame, kick, 2) for frame in range(77, 580, 14)))
    return ["--ui-quit-frame=2240", *keys(taps), *keys(sorted(moves), "ui-logic-key")]


def play_keys():
    taps = [(12, "Enter"), (40, "F11"), (89, "Enter"), (135, "F3"), (154, "F10"),
            (175, "F3"), (200, "F5"), (225, "F5"), (710, "Home"), (750, "F5"), (775, "F5"),
            (1300, "Escape")]
    return ["--ui-quit-frame=1340", *keys(taps)]


def run(engine, project, folder, flags, archive=None, reject=False, *, blur=False, preload=False):
    home = folder / "XDG_DATA_HOME/godot/app_userdata/NewKOF"
    home.mkdir(parents=True)
    settings = home / "settings.json"
    settings.write_text('{"language":"en","runBlurPercent":100,"hyperJumpBlurPercent":100}' if blur
                        else '{"language":"en"}', encoding="utf8")
    initial = settings.read_bytes()
    library = home / "match_replays"
    if archive is not None:
        library.mkdir()
        (library / "test.nkmr").write_bytes(archive)
    cmd = [str(engine), "--headless", "--path", str(project), "--fixed-fps", "60",
           "--log-file", str(folder / "engine.log"), "--", *([] if preload else ["--no-preload"]), "--ui-flow-audit",
           "--move-audit", "--local-match-audit", "--ui-menu-audit", *flags]
    env = dict(os.environ, **{key: str(folder / key) for key in
                            ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME")})
    (folder / "args.json").write_text(json.dumps(cmd, indent=2), encoding="utf8")
    with (folder / "console.log").open("wb") as f:
        subprocess.run(cmd, cwd=project, env=env, stdout=f, stderr=subprocess.STDOUT, timeout=360, check=True)
    log = (folder / "engine.log").read_text(encoding="utf-8-sig")
    errors = [line for line in log.splitlines() if "ERROR:" in line or "Exception:" in line or "帧积压" in line]
    assert not errors, errors[:2]
    assert settings.read_bytes() == initial
    path, = library.iterdir()
    data = path.read_bytes()
    assert path.suffix == ".nkmr" and (archive is None or data == archive)
    states = {row["render"]: row for row in (json.loads(line[12:]) for line in log.splitlines()
                                              if line.startswith("[FlowAudit] "))}
    if reject:
        assert not steps(log) and states[120]["matchError"] and not states[120]["battle"]
        assert states[120]["screen"] == "MatchReplays"
        labels, = (menu["labels"] for menu in (json.loads(line[12:]) for line in log.splitlines()
                                                if line.startswith("[MenuAudit] ")) if menu["render"] == 120)
        strings = json.loads((project / "data/localization/en.json").read_bytes())
        assert strings["replays.configMismatch"] in [label["text"] for label in labels]
        return
    assert not any(s["matchError"] for s in states.values())
    return data, log, states


def exercise(engine, project, folder, actor, reflect, *, cross_blur=None):
    points = [1, 1]
    if reflect:
        points[actor] = 3
    for seat, fid in enumerate(IDS[:2]):
        (project / f"data/{fid}.json").write_text(json.dumps(fighter(fid, points[seat])), encoding="utf8")
    data, log, flow = run(engine, project, folder / "record", record_keys(actor, reflect),
                          blur=cross_blur == "on-to-off", preload=cross_blur is not None)
    assert not flow[120]["matchArmed"] and flow[150]["matchArmed"]
    assert flow[2100]["screen"] == "Results" and not flow[2100]["matchSaved"] and flow[2220]["matchSaved"]
    result = {k: flow[2100][k] for k in RESULT}
    assert result["reason"] == "Knockout" and result["round"] == 2 and result["phase"] == "MatchFinished"
    assert (result["wins1"], result["wins2"]) == ((0, 2) if actor else (2, 0))
    assert result["logic"] == 549
    assert result["health"][actor] == 1000 and result["health"][1 - actor] == 0
    rows = steps(log)
    assert len(rows) == 1076
    ids, _, seed, seconds, _ = decode(data, rows)
    assert ids == IDS and seed == 1337 and seconds == 99
    for rd in (1, 2):
        assert [(a, b) for r, f, a, b, _, _ in rows if r == rd and f == 24] == [(32, 32)]
        events = [(f, e) for r, f, _, _, _, names in rows if r == rd for e in names.split(",") if e]
        assert [(f, e) for f, e in events if e.startswith("Projectile")] == (
            [(25, "ProjectileClash"), (29, "ProjectileReflected"), (59, "ProjectileClash")]
            if reflect else [(25, "ProjectileClash")])
        assert [(f, e) for f, e in events if f < 70 and e in ("Hit", "Blocked")] == [
            (34, "Blocked"), (43, "Hit")]
        assert [(f, e) for f, e in events if e in ("Knockout", "RoundEnded")] == [
            (result["logic"] - 1, "Knockout"), (result["logic"] - 1, "RoundEnded")]
    for frame, segment, status, group, mask in (
            (34, 1, "SegmentSpent", 0, 1), (43, 2, "HitLocked", 1 << 31, 3), (52, 3, "HitLocked", 1 << 31, 3)):
        found = [line for line in log.splitlines() if line.startswith(f"[StrikeAudit] logic={frame} fighter={actor} ")
                 and f"mode=HitOnly group=0 segment={segment} status={status} groups={group} segments={mask}" in line]
        assert len(found) == 2, (frame, found)
    playback, log, flow = run(engine, project, folder / "play", play_keys(), data,
                              blur=cross_blur == "off-to-on", preload=cross_blur is not None)
    assert flow[150]["matchPaused"] and not flow[180]["matchPaused"]
    paused = log.split("frame=136 key=F3 up\n")[1].split("frame=175 key=F3 down\n")[0]
    assert [row[:2] for row in steps(paused)] == [(1, 44)]
    assert flow[240]["matchSpeed"] == 4 and flow[720]["matchSpeed"] == 1
    for part, t in zip(log.split("[UiCapture] frame=710 key=Home down\n"), (690, 1260), strict=True):
        assert flow[t]["matchEnded"]
        checked = compare((data, rows, result), (playback, steps(part), {k: flow[t][k] for k in RESULT}))
    if reflect:
        fid = IDS[actor]
        (project / f"data/{fid}.json").write_text(json.dumps(fighter(fid, 2)), encoding="utf8")
        run(engine, project, folder / "reject", ["--ui-quit-frame=155",
            *keys([(12, "Enter"), (40, "F11"), (89, "Enter")])], data, reject=True)
    return dict(recorded=len(rows), replayed=2 * len(rows), result=result, points=points,
                sha256=checked["sha256"], rejectedPriorityChange=reflect)


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--godot", type=Path, required=True)
    p.add_argument("--out", type=Path, required=True)
    p.add_argument("--cross-blur", choices=("off-to-on", "on-to-off"),
                   help="Use normal preloading and opposite local blur settings for recording and playback.")
    args = p.parse_args()
    if not __debug__ or sys.platform != "linux":
        p.error("Use regular assertions and isolated Linux profiles.")
    out = args.out.resolve()
    out.mkdir(parents=True)
    with TemporaryDirectory(dir=out) as tmp:
        project = Path(tmp) / "game"
        builds = make_project(ROOT, project, fighter(IDS[0], 1))
        result = dict(builds=builds)
        for name, actor, reflect in (("first", 0, True), ("swapped", 1, True), ("equal", 0, False)):
            result[name] = exercise(args.godot.resolve(), project, out / name, actor, reflect,
                                    cross_blur=args.cross_blur)
            (out / "summary.json").write_text(json.dumps(result, indent=2), encoding="utf8")
            print(name, result[name], flush=True)


if __name__ == "__main__":
    main()
