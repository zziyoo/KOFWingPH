"""Observe both fighters and live sparks through two rounds, pause, step, 4x and Home.

Use the ordinary Linux Debug build. Only the disposable test project loads
the read-only observer. No rendering or timing conclusions from headless.
"""
import argparse
import json
from pathlib import Path
import re
import shutil
import sys
from tempfile import TemporaryDirectory

from local_match_compatibility import IDS, RESULT, compare, decode, make_project
from local_match_replay import ROOT, keys, steps
from projectile_match_ui import fighter, record_keys, run


def prepare(project):
    builds = make_project(ROOT, project, fighter(IDS[0], 1))
    movement = ROOT / "tests/fixtures/combat-import/generated/owned-a/fighter.json"
    advanced = json.loads(movement.read_bytes())["movement"]["advancedMovement"]
    advanced["runForwardSpeed"]["numerator"] = 384
    for fid, points in zip(IDS[:2], (3, 1)):
        definition = fighter(fid, points)
        definition["movement"]["advancedMovement"] = advanced
        # One wide finisher after separating with two backwards hyper jumps.
        kick = next(move for move in definition["moves"] if move["moveId"] == "FollowUp")
        kick["attacks"][0]["damage"] = 1000
        kick["attacks"][0]["halfWidth"]["numerator"] = 260
        (project / f"data/{fid}.json").write_text(json.dumps(definition), encoding="utf8")
    shutil.copyfile(Path(__file__).with_name("MatchMotionObserver.gd"), project / "MatchMotionObserver.gd")
    with (project / "project.godot").open("a", encoding="utf8") as settings:
        settings.write('\n[autoload]\nMatchMotionObserver="*res://MatchMotionObserver.gd"\n')
    return builds


def record_inputs():
    # First run against each other at minimum separation (no blur).
    # After the jumps both fighters have room to move on the second run.
    finish = [(68, "D", 2), (72, "D", 12), (68, "Left", 2), (72, "Left", 12),
              (96, "S", 4), (100, "W", 9), (100, "A", 9),
              (96, "Down", 4), (100, "Up", 9), (100, "Right", 9),
              (138, "D", 2), (142, "D", 12), (138, "Left", 2), (142, "Left", 12),
              (166, "U", 2)]
    return record_keys(0, True, finish=finish)


def play_inputs():
    taps = [(12, "Enter"), (40, "F11"), (89, "Enter"), (201, "F3"), (213, "F10"),
            (233, "F3"), (300, "F5"), (321, "F5"), (520, "Home"), (694, "F5"),
            (710, "F5"), (980, "Escape")]
    return ["--ui-quit-frame=1030", *keys(taps)]


def draws(log, blur, playback=False, stepped=False):
    # The draw uses the post-step frame number. The step and its event
    # identities use the pre-step number. At 4x only the final pose is drawn.
    expected = set(range(106, 130)) | set(range(149, 160))
    active = {1: [], 2: []}
    flashes = {1: set(), 2: set()}
    rd = 0
    for line in log.splitlines():
        if line.startswith("[LocalMatchStep] "):
            rd = int(line.split()[1].split("=")[1])
        if not line.startswith("[MatchDraw] "):
            continue
        frame, sparks, paused, mask = map(int, line.split()[1:])
        if not rd:
            # The preflight runs its own simulation in 90-step batches,
            # including a visit to round 2 frame 26. It must publish nothing.
            assert sparks == mask == 0, line
            continue
        assert mask == (3 if blur and not paused and frame in expected else 0), line
        if mask:
            active[rd].append(frame)
        if frame == 176:  # Terminal hold also ages sparks between commits.
            assert sparks <= 1
            continue
        lit = 26 <= frame <= 52 or 60 <= frame <= 68 or 171 <= frame <= 175
        assert sparks == int(lit), line
        if sparks:
            flashes[rd].add(frame)
    for rd in (1, 2):
        for start in (26, 35, 44, 60, 171):
            assert flashes[rd].intersection(range(start, start + 5)), (rd, start)
    first = expected - ({119} if stepped else set())
    second = {107, 111, 115, 119, 123, 127, 151, 155, 159} if playback else expected
    assert active[1] == (sorted(first) if blur else []), active[1]
    assert active[2] == (sorted(second) if blur else []), active[2]
    return [len(active[1]), len(active[2])]


def exercise(engine, project, folder, blur, reference):
    data, log, flow = run(engine, project, folder / "record", record_inputs(), blur=blur, preload=True)
    assert flow[150]["matchArmed"] and flow[2220]["matchSaved"]
    result = {k: flow[2100][k] for k in RESULT}
    assert (result["round"], result["wins1"], result["health"]) == (2, 2, [1000, 0])
    rows = steps(log)
    assert len(rows) == 330 and decode(data, rows)[0] == IDS
    for rd in (1, 2):
        events = [(f, event) for r, f, _, _, _, names in rows if r == rd
                  for event in names.split(",") if event in
                  ("Hit", "Blocked", "ProjectileClash", "ProjectileReflected", "Knockout", "RoundEnded")]
        assert events == [(25, "ProjectileClash"), (29, "ProjectileReflected"), (34, "Blocked"),
                          (43, "Hit"), (59, "ProjectileClash"), (170, "Hit"),
                          (175, "Knockout"), (175, "RoundEnded")], events
    recorded = (data, rows, result)
    if reference is not None:
        compare(reference, recorded)
    stats = [draws(log, blur)]
    # Replay each recording with the opposite local setting.
    archive, log, flow = run(engine, project, folder / "play", play_inputs(), data, blur=not blur, preload=True)
    assert flow[90]["matchChecking"] and flow[210]["matchPaused"] and not flow[240]["matchPaused"]
    paused = log.split("frame=202 key=F3 up\n")[1].split("frame=233 key=F3 down\n")[0]
    assert [row[:2] for row in steps(paused)] == [(1, 118)]
    assert "[MatchDraw] 118 0 1 0" in paused and "[MatchDraw] 119 0 1 0" in paused
    assert [flow[t]["matchSpeed"] for t in (330, 540, 720)] == [4, 1, 4]
    for part, t in zip(log.split("[UiCapture] frame=520 key=Home down\n"), (510, 960), strict=True):
        assert flow[t]["matchEnded"]
        checked = compare(recorded, (archive, steps(part), {k: flow[t][k] for k in RESULT}))
        stats.append(draws(part, not blur, playback=True, stepped=t == 510))
    assert flow[990]["screen"] == "MatchReplays" and not flow[990]["battle"]
    return recorded, dict(recorded=len(rows), replayed=2 * len(rows), sha256=checked["sha256"],
                          bytes=len(data), twoSeatBlurDrawsByRound=stats)


def restart_while_active(engine, project, folder, recording):
    data, rows, _ = recording
    taps = [(12, "Enter"), (40, "F11"), (89, "Enter"), (112, "Home"), (217, "Home"),
            (362, "Home"), (406, "Escape")]
    _, log, _ = run(engine, project, folder, ["--ui-quit-frame=420", *keys(taps)],
                    data, blur=True, preload=True)
    # Split at the first committed frame, not when UiCapture queues the key.
    parts = re.split(r"(?=^\[LocalMatchStep\] round=1 frame=11 )", log, flags=re.M)
    assert len(parts) == 5 and not steps(parts[0])
    for part, end in zip(parts[1:], ("29 1 0 0", "116 0 0 3", "156 0 0 3", None), strict=True):
        played = steps(part)
        assert played == rows[:len(played)]
        samples = [line.split("] ")[1] for line in part.splitlines() if line.startswith("[MatchDraw] ")]
        assert samples[0] == "12 0 0 0" and samples.count("26 1 0 0") == 1
        if end:
            assert samples[-1] == end, samples[-1]
    return [len(steps(part)) for part in parts[1:]]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    if not __debug__ or sys.platform != "linux":
        parser.error("Use regular assertions and isolated Linux profiles.")
    out = args.out.resolve()
    out.mkdir(parents=True)
    with TemporaryDirectory(dir=out) as tmp:
        project = Path(tmp) / "game"
        result = dict(builds=prepare(project))
        reference = None
        for name, blur in (("offToOn", False), ("onToOff", True)):
            reference, result[name] = exercise(args.godot.resolve(), project, out / name, blur, reference)
            (out / "summary.json").write_text(json.dumps(result, indent=2), encoding="utf8")
            print(name, result[name], flush=True)
        result["partialRestarts"] = restart_while_active(args.godot.resolve(), project, out / "restart", reference)
        (out / "summary.json").write_text(json.dumps(result, indent=2), encoding="utf8")
        print("Partial playback lengths", result["partialRestarts"])


if __name__ == "__main__":
    main()
