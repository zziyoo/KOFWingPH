"""Drive public synthetic projectiles through Godot's F7 recording and F11 viewer.

Only the Debug binaries, runtime scripts, scenes and localization come from the
built project. Generate a temporary roster, stage, two source ZIPs and textures
for this test. Never load installed characters, change settings or open a room.
"""
import argparse
import json
from pathlib import Path
import re
import shutil
import sys
from tempfile import TemporaryDirectory

sys.dont_write_bytecode = True
from local_match_compatibility import RESULT, compare, decode, make_project
from local_match_replay import ROOT, keys, steps
from projectile_match_ui import run

sys.path.insert(0, str(ROOT / "tests/ProjectileInteractions"))
import removal_duel

FLAGS = ["--ui-logic", "--projectile-box-audit", "--projectile-contact-audit", "--power-audit",
         "--visual-audit", "--entity-audit", "--sprite-load-audit"]
IDS = ("WaveProbe0", "WaveProbe1", "compat-arena")
BUTTONS = ("U", "Slash")


def assets(engine, folder):
    game = folder / "assets"
    visuals = {variant: removal_duel.import_actors(game, variant) for variant in ("contact", "expired")}
    (game / "project.godot").write_text('config_version=5\n[application]\nconfig/name="Removal Match"\n',
                                        encoding="utf8")
    removal_duel.run(engine, game, ["--editor", "--import"], folder / "import-home")
    return visuals


def stage(source, folder):
    project = folder / "runtime"
    builds = make_project(source, project, {})
    for name in ("data/imported-characters", ".godot/imported"):
        shutil.copytree(folder / "assets" / name, project / name, dirs_exist_ok=True)
    (project / "data/presentation").mkdir()
    arena = project / "data/stages/test.json"
    doc = json.loads(arena.read_bytes())
    doc["playBounds"].update(left=-160, right=160)
    doc["camera"].update(boundLeft=0, boundRight=0)
    doc["player"].update(p1StartX=-40, p2StartX=40)
    removal_duel.write(arena, doc)
    return project, builds


def roster(project, visuals, actor):
    path = project / "data/roster.json"
    doc = json.loads(path.read_bytes())
    for side, row in enumerate(doc["characters"]):
        variant = "contact" if side == actor else "expired"
        source = project.parent / variant / f"actor{side}" / "fighter.json"
        assert json.loads(source.read_bytes())["fighterId"] == IDS[side]
        shutil.copyfile(source, project / row["fighterPath"].removeprefix("res://"))
        row.update(fighterId=IDS[side], displayName=IDS[side], visualId=visuals[variant][side])
        # BattleScene resolves the combatant's sprite through AnimationSet. The
        # selection portrait alone does not bind the projectile atlas.
        removal_duel.write(project / f"data/presentation/{IDS[side]}.json", dict(
            schemaVersion=1, fighterId=IDS[side], visualId=row["visualId"], states={"Standing": "idle"},
            animations=[dict(name="idle", frames=[dict(width=20, height=80)])]))
    removal_duel.write(path, doc)


def record_keys(actor):
    taps = [(12, "Enter"), (40, "Enter"), (76, "J"), (97, "Comma"), (125, "F7"),
            (160, "Enter"), (1170, "F7"), (1210, "F7")]
    moves = [(22, "U"), (22, "Slash"), (45, BUTTONS[1 - actor]), (68, BUTTONS[actor])]
    return [*FLAGS, "--ui-round-time=2", "--ui-rounds=2", "--ui-quit-frame=1230",
            *keys(taps), *keys(moves, "ui-logic-key")]


def play_keys():
    taps = [(12, "Enter"), (40, "F11"), (89, "Enter"), (113, "F3"), (128, "F10"),
            (150, "F3"), (460, "Home"), (465, "F5"), (469, "F5"), (700, "Escape")]
    return [*FLAGS, "--ui-quit-frame=740", *keys(taps)]


def expected_poses(actor):
    def pose(tick, entity, side, why, action, age, x):
        return tick, entity, side, why, action, age, bool(side), (1 - 2 * side) * x * 65536, 60 * 65536

    for tick, action, age in ((29, 300, 0), (30, 303, 0), (31, 303, 1)):
        for side in range(2):
            yield pose(tick, 1 + side, side, "Cancel", action, age, -16)
    for age in range(2):
        yield pose(56 + age, 3, 1 - actor, "Expired", 302, age, 8)
    for age in range(3):
        yield pose(80 + age, 4, actor, "Hit", 301, age, 16)


def picture(row, tick):
    return (tick, int(row["id"]), int(row["owner"]), row["reason"], int(row["action"]),
            int(row["age"]), row["left"] == "True", int(row["x"]), int(row["y"]))


def verify_live_entities(log, actor, rounds):
    # Both birth-tick cancellations are absent even on their first state.
    # The next two IDs fly under their own source definition and their own TTL.
    found = re.findall(r"^\[EntityAudit\] scope=(\d+) state=(\d+) grab=- projectiles=(.*)$", log, re.M)
    assert len(found) == rounds * 120, len(found)
    for scope, state, entity in found:
        tick = int(state) - 1
        expected = ""
        for start, owner, pid, life in ((52, 1 - actor, 3, 4), (75, actor, 4, 90)):
            age = tick - start
            if 0 <= age < min(5, life):
                sign = 1 - 2 * owner
                x = sign * (-16 + age * 8)
                expected = (f"{pid},{owner},WaveProbe{owner}Projectile9,WaveProbe{owner}State200,"
                            f"{x * 65536},{60 * 65536},{sign * 8 * 65536},0,{life-age}")
        assert entity == expected, (scope, state, entity, expected)


def verify_steps(log, rows, actor, rounds=2):
    for rd in range(1, rounds + 1):
        group = [row for row in rows if row[0] == rd]
        assert [r[1] for r in group] == list(range(11, 131))
        inputs = [(f, a, b) for _, f, a, b, *_ in group if a or b]
        actions = [(24, 64, 64), (47, 0, 64), (70, 64, 0)]
        assert inputs == ([(f, b, a) for f, a, b in actions] if actor else actions), inputs
        events = [(f, e) for _, f, _, _, _, names in group for e in names.split(",") if e.startswith("Projectile")]
        assert events == [(29, "ProjectileClash"), (79, "ProjectileHit")], events
    verify_live_entities(log, actor, rounds)
    contacts = re.findall(r"^\[ProjectileContactAudit\] logic=(\d+) owner=(\d+) .*?id=(\d+) .*?age=(\d+) .*?damage=(\d+)", log, re.M)
    assert contacts == [("79", str(actor), "4", "4", "40")] * rounds, contacts
    payments = [tuple(map(int, line)) for line in re.findall(
        r"^\[PowerAudit\] logic=(\d+) fighter=(\d+) .*?delta=(-?\d+)", log, re.M)]
    expected = [(24, 0, 20), (24, 1, 20), (47, 1 - actor, 20), (70, actor, 20),
                (79, 0, 12 if actor else 30), (79, 1, 30 if actor else 12)]
    assert payments == expected * rounds, payments


def verify_pictures(log, actor, fast=False):
    expected = [(rd, *pose) for rd in (1, 2) for pose in expected_poses(actor)]
    committed, rendered = [], []
    scope = last = None
    for line in log.splitlines():
        if line.startswith("[LocalMatchStep]"):
            scope, last = map(int, re.match(r"\[LocalMatchStep\] round=(\d+) frame=(\d+)", line).groups())
        elif line.startswith("[ProjectileRemovalStep]"):
            row = dict(re.findall(r"(\w+)=([^\s]+)", line))
            committed.append((int(row["scope"]), *picture(row, int(row["logic"]))))
        elif line.startswith("[ProjectileRemovalAudit]"):
            row = dict(re.findall(r"(\w+)=([^\s]+)", line))
            tick = int(row["state"]) - 1
            assert row["sprite"] == "True" and tick == last, (last, line)
            rendered.append((scope, *picture(row, tick)))
    assert committed == expected, committed
    assert "[ProjectileEndAudit]" not in log
    # Repeated renders of a paused state are allowed. At 4x a draw can skip
    # samples, but every committed frame above must be observed in sequence.
    distinct = list(dict.fromkeys(rendered))
    assert all(p in expected for p in rendered), rendered
    if fast:
        assert 0 < len(distinct) < len(expected)
    else:
        assert distinct == expected, distinct
        # The fixture assigns a different atlas page to each ending element.
        # Check the rendered clips independently from action numbers.
        loads = set(re.findall(r"^\[SpriteLoadAudit\] clip=(projectile\w+) page=(\d+) "
                                r"path=res://data/imported-characters/(\S+)", log, re.M))
        wanted = set()
        for owner in range(2):
            source = "contact" if owner == actor else "expired"
            end = [("Hit", 1), ("Hit", 2)] if owner == actor else [("Remove", 3), ("Remove", 4)]
            for prefix, page in [("", 0), ("Cancel", 5), *end]:
                wanted.add((f"projectile{prefix}_WaveProbe{owner}Projectile9", str(page),
                            f"shot-{source}-{owner}/atlas-{page:03}.png"))
        assert loads == wanted, loads ^ wanted
    return len(rendered)


def verify_controls(log, flow):
    assert flow[60]["matchFiles"] == 1 and flow[90]["matchChecking"]
    assert flow[120]["matchPaused"] and flow[150]["matchPaused"] and not flow[180]["matchPaused"]
    assert flow[450]["matchEnded"] and flow[690]["matchEnded"]
    assert flow[450]["matchSpeed"] == 1 and flow[480]["matchSpeed"] == 4
    paused = log.split("[UiCapture] frame=113 key=F3 down\n")[1].split("[UiCapture] frame=150 key=F3 down\n")[0]
    begin, single = paused.split("[UiCapture] frame=128 key=F10 down\n")
    # Entering pause completes frame 30 and redraws the same two sprites.
    # Stepping advances both just once. Holding the pause never pays again.
    assert [r[:2] for r in steps(begin)] == [(1, 30)]
    assert [r[:2] for r in steps(single)] == [(1, 31)]
    for part, state, repetitions in ((begin, 31, 2), (single, 32, 1)):
        assert part.count("[ProjectileRemovalStep]") == 2
        assert part.count(f"[ProjectileRemovalAudit] state={state} ") == 2 * repetitions
        assert "[PowerAudit]" not in part


def exercise(engine, project, visuals, out, actor):
    roster(project, visuals, actor)
    data, log, flow = run(engine, project, out / "record", record_keys(actor))
    rows = steps(log)
    ids, _, seed, seconds, _ = decode(data, rows)
    assert ids == IDS and seed == 1337 and seconds == 2
    assert not flow[120]["matchArmed"] and flow[150]["matchArmed"]
    assert not flow[1140]["matchSaved"] and flow[1200]["matchSaved"]
    result = {key: flow[1200][key] for key in RESULT}
    assert result["phase"] == "MatchFinished" and result["round"] == 2, result
    assert (result["wins1"], result["wins2"]) == ((0, 2) if actor else (2, 0))
    assert result["health"][actor] == 1000 and result["health"][1 - actor] == 960
    assert result["power"][actor] == 140 and result["power"][1 - actor] == 104
    verify_steps(log, rows, actor)
    visible = verify_pictures(log, actor)
    playback, log, flow = run(engine, project, out / "play", play_keys(), data)
    verify_controls(log, flow)
    shown = []
    for index, (part, tick) in enumerate(zip(log.split("[UiCapture] frame=460 key=Home down\n"),
                                              (450, 690), strict=True)):
        replayed = steps(part)
        checked = compare((data, rows, result), (playback, replayed, {k: flow[tick][k] for k in RESULT}))
        verify_steps(part, replayed, actor)
        shown.append(verify_pictures(part, actor, fast=index == 1))
    # Only one byte of the admitted fighter JSON changes. The old recording
    # must fail the configuration check without entering a single battle step.
    roster_doc = json.loads((project / "data/roster.json").read_bytes())
    path = project / roster_doc["characters"][actor]["fighterPath"].removeprefix("res://")
    original = path.read_bytes()
    changed, count = re.subn(rb'("hit": \{\s+"action": 301,\s+"frames": )3\b', rb'\g<1>4', original)
    assert count == 1
    path.write_bytes(changed)
    run(engine, project, out / "reject", ["--ui-quit-frame=155",
        *keys([(12, "Enter"), (40, "F11"), (89, "Enter")])], data, reject=True)
    path.write_bytes(original)
    return dict(**checked, posesPerPass=log.count("[ProjectileRemovalStep]") // 2,
                visible=visible, replayed=len(rows) * 2, replayVisible=shown, pauseStepped=True,
                changedDurationRejected=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--project", type=Path, default=ROOT, help="Built Godot Debug project root")
    parser.add_argument("--out", type=Path, required=True, help="Fresh private output directory")
    args = parser.parse_args()
    if not __debug__ or sys.platform != "linux":
        parser.error("Run on Linux with standard assertions and isolated XDG profiles.")
    engine, out = args.godot.resolve(), args.out.resolve()
    out.mkdir(parents=True)
    with TemporaryDirectory(dir=out) as tmp:
        folder = Path(tmp)
        visuals = assets(engine, folder)
        project, builds = stage(args.project.resolve(), folder)
        summary = dict(builds=builds)
        for actor, name in enumerate(("first", "swapped")):
            summary[name] = exercise(engine, project, visuals, out / name, actor)
            (out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf8")
            print(name, summary[name], flush=True)


if __name__ == "__main__":
    main()
