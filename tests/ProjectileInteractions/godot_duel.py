"""Run the research duel through Boot and the game's capture keys. No character installation."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[2]
EXAMPLE = ROOT / "docs/examples/R17EditorExample.fighter.json"
# Variant, final HP, ordered events (logic frame, type, source seat, amount).
CASES = [
    ("control", (1000, 960), [(50, "Hit", 0, 40)]),
    ("normal", (960, 1000), [(41, "Reflected", 1, 0), (59, "Hit", 1, 40)]),
    ("enhanced", (940, 1000), [(41, "Reflected", 1, 0), (59, "Hit", 1, 60)]),
    ("fixed", (927, 1000), [(41, "Reflected", 1, 0), (59, "Hit", 1, 73)]),
    ("gap", (1000, 960), [(50, "Hit", 0, 40)]),
    ("burst", (1000, 1000), [(31, "Clash", 0, 0), (33, "Clash", 0, 0), (35, "Clash", 0, 0)]),
    ("mirror", (1000, 940), [(41, "Reflected", 0, 0), (59, "Hit", 0, 60)]),
    ("clash", (1000, 1000), [(31, "Clash", 0, 0)]),
    ("capped", (940, 1000), [(41, "Reflected", 1, 0), (59, "Hit", 1, 60)]),
    ("reset", (1000, 960), [(41, "Reflected", 1, 0), (50, "Reflected", 0, 0), (68, "Hit", 0, 40)]),
    ("rally", (1000, 950), [(41, "Reflected", 1, 0), (50, "Reflected", 0, 0), (68, "Hit", 0, 50)]),
]
REPEATED = ("capped", "reset", "rally")


def fighter_file(folder, seat, variant):
    doc = json.loads(EXAMPLE.read_text(encoding="utf-8-sig"))
    doc["fighterId"] = f"WaveProbe{seat}"
    moves = {move["moveId"]: move for move in doc["moves"]}
    policy = moves["Fireball"]["projectiles"][0]["interaction"]
    policy["clashHits"] = 1
    if variant != "control":
        policy["clashHitbox"] = {
            name: {"numerator": value, "denominator": 1}
            for name, value in dict(minX=-8, maxX=36, minY=-8, maxY=8).items()
        }
        policy["maxReflections"] = 1 if variant == "capped" else 2
    if variant in ("fixed", "gap", "burst"):
        box = policy.pop("clashHitbox")
        policy["clashSpans"] = [{"firstFrame": 7, "lastFrame": 7, "boxes": [box]}]
        age = 1 if variant == "gap" else 17
        policy["reflectionSpans"] = [{"firstFrame": age, "lastFrame": age, "boxes": [box]}]
        moves["Reflect"]["reversals"][0]["reflectionFixedDamage"] = 73
    if variant == "burst":
        moves["Fireball"]["activeFrames"] = 5
        moves["Fireball"]["projectiles"][0].update(maxAlive=3, additionalSpawnFrames=[2, 4])
    if variant in ("enhanced", "mirror") or (variant in REPEATED and seat == 1):
        moves["Reflect"]["reversals"][0]["reflectionDamageMultiplier"] = 1.5
    elif variant in REPEATED and variant != "reset":
        moves["Reflect"]["reversals"][0]["reflectionDamageMultiplier"] = 1.25
    dest = folder / f"p{seat + 1}.json"
    dest.write_text(json.dumps(doc), encoding="utf-8")
    return dest


def entity_states(log):
    # Read ID, owner, both velocities and TTL from actual BattleScene states.
    return {
        int(frame): [tuple(int(fields[i]) for i in (0, 1, 6, 7, 8))
                     for fields in (entry.split(",") for entry in rows.split(";") if entry)]
        for frame, rows in re.findall(r"^\[EntityAudit\] .*?state=(\d+) .*?projectiles=(.*)$", log, re.M)
    }


def check_entities(log, variant):
    states = entity_states(log)
    speed = 6 * 65536
    if variant == "burst":
        pairs = [[(i+1, 0, speed, 0, 84+i), (i+2, 1, -speed, 0, 84+i)] for i in (0, 2, 4)]
        expected = {31: sum(pairs, []), 36: []}
        for elapsed in (1, 3):
            expected[31 + elapsed] = [(n, owner, dx, dy, ttl - elapsed)
                                      for n, owner, dx, dy, ttl in sum(pairs, []) if n > elapsed + 1]
    elif variant == "clash":
        expected = {31: [(1, 0, speed, 0, 84), (2, 1, -speed, 0, 84)], 32: []}
    else:
        caster = int(variant == "mirror")
        owner = caster if variant in ("control", "gap") else 1 - caster
        expected = {41: [(1, caster, -speed if caster else speed, 0, 74)],
                    42: [(1, owner, -speed if owner else speed, 0, 73)]}
    if variant in REPEATED:
        expected[50] = [(1, 1, -speed, 0, 65)]
        expected[51] = [(1, 1, -speed, 0, 64)] if variant == "capped" else [(1, 0, speed, 0, 64)]
        attempts = re.findall(r"Type = MoveStarted, SourceFighterId = (\d), TargetFighterId = \d, MoveId = Reflect,", log)
        if attempts != (["1", "0"] if variant == "capped" else ["1", "0", "1"]):
            raise RuntimeError(f"{variant} missing response attempts, saw {attempts}")
    expected[89] = []
    for frame, rows in expected.items():
        if states.get(frame) != rows:
            raise RuntimeError(f"{variant} state {frame} expected {rows}, got {states.get(frame)}")


def run(binary, project, folder, variant, health, events):
    keys = []
    response = {"clash": (28, "Slash"), "burst": (28, "Slash"), "mirror": (43, "K")}.get(variant, (43, "Period"))
    actions = [(28, "Slash" if variant == "mirror" else "U"), response]
    if variant in REPEATED:
        actions.append((53, "K"))
        if variant != "capped":
            actions.append((67, "Period"))
    for frame, key in actions:
        keys.extend([f"{frame}:down:{key}", f"{frame + 2}:up:{key}"])
    fighters = [fighter_file(folder, i, variant) for i in (0, 1)]
    log = capture(binary, project, folder, variant, health, events, keys, fighters, 120)
    check_entities(log, variant)
    print(f"PASS {variant}  HP {health}  {events}", flush=True)


def capture(binary, project, folder, variant, health, events, keys, fighters, half_distance):
    boot = ["1:down:Key1", "5:down:J", "7:down:Comma", "9:down:Enter",
            "11:up:J", "11:up:Comma", "11:up:Enter"]
    # --shot enables CaptureHelper. Stop before it tries to read a headless viewport.
    args = [binary, "--headless", "--path", project, "--fixed-fps", "60", "--quit-after", "100",
            "--", "--frozen-default-bindings", "--capture-input-only", "--visual-audit", "--entity-audit",
            f"--duel={half_distance}", "--player-recovery-rules", f"--shot={folder / 'unused.png'}", "--shotframes=130",
            *[f"--p{i + 1}-fighter-file={fighter}" for i, fighter in enumerate(fighters)],
            *["--renderkey=" + k for k in boot + keys]]
    env = {**os.environ, "XDG_DATA_HOME": str(folder), "APPDATA": str(folder)}
    proc = subprocess.run(args, cwd=project, env=env, capture_output=True, text=True, timeout=90)
    log = proc.stdout + proc.stderr
    actual = [(int(f), kind, int(s), int(d)) for f, kind, s, d in re.findall(
        r"Frame = (\d+), EventId = \d+, Type = Projectile(\w+), SourceFighterId = (\d+), .*?Amount = (\d+)", log)]
    frames = re.findall(r"^\[VisualAudit\] .*?frame=(\d+) p1=(\d+),.*? p2=(\d+),", log, re.M)
    errors = [line for line in log.splitlines() if line.startswith(("ERROR:", "SCRIPT ERROR:"))]
    if proc.returncode or errors or actual != events or not frames or tuple(map(int, frames[-1])) != (89, *health):
        raise RuntimeError(f"{variant} exit={proc.returncode} errors={errors} events={actual} final={frames[-1:]}")
    return log


def wave_keys(seat, strong):
    down, forward, light, heavy = [("S", "D", "J", "K"), ("Down", "Left", "Comma", "Period")][seat]
    punch = heavy if strong else light
    return [f"28:down:{down}", f"29:down:{forward}", f"30:up:{down}", f"30:down:{punch}",
            f"31:up:{punch}", f"31:up:{forward}"]


def run_terry(binary, project):
    roster = json.loads((project / "data/roster.json").read_text(encoding="utf-8-sig"))
    visible = {c["fighterId"]: c["fighterPath"] for c in roster["characters"] if not c.get("hidden", False)}
    profiles = [visible["TerryStrongRisingTackle" + suffix] for suffix in ("", "Mode1", "Mode2")]
    # Render-frame 28 is logic tick 19 in this Boot scenario. No changes to either move set.
    for mode, path in enumerate(profiles):
        for strong in (False, True):
            variant = f"terry-{mode}-236{'C' if strong else 'A'}"
            damage = (123 if strong else 92) if mode == 0 else 0
            events = ([(41, "Hit", i, damage) for i in (0, 1)] if mode == 0 else
                      [(39 if strong else 36, "Clash", 0, 0)])
            health = (1000 - damage,) * 2
            with TemporaryDirectory() as scratch:
                capture(binary, project, Path(scratch), variant, health, events,
                        wave_keys(0, strong) + wave_keys(1, strong), [path, path], 78)
            print(f"PASS {variant}  HP {health}  {events}", flush=True)

    def rect(x1, x2, y1, y2):
        return {k: {"numerator": v, "denominator": 1}
                for k, v in dict(minX=x1, maxX=x2, minY=y1, maxY=y2).items()}

    # Temporary opt-in copies match ProjectileWindowTerryTests. Keep the 1070 definition
    # on mode2 and the fixed-damage window on default, which has no corresponding 1050 move.
    for caster in (0, 1):
        variant = f"terry-opt-in-p{caster + 1}"
        with TemporaryDirectory() as scratch:
            folder = Path(scratch)
            paths = []
            for seat in (0, 1):
                path = profiles[2 if seat == caster else 0]
                doc = json.loads((project / path.removeprefix("res://")).read_text(encoding="utf-8-sig"))
                moves = {m["moveId"]: m for m in doc["moves"]}
                if seat == caster:
                    moves["TerryPowerWave1050"]["projectiles"][0]["interaction"] = {
                        "reflectable": True,
                        "reflectionSpans": [{"firstFrame": 6, "lastFrame": 6, "boxes": [rect(20, 30, 4, 32)]}]}
                else:
                    for move in ("TerryStandLightPunch200", "TerryStandLightPunch205"):
                        moves[move]["reversals"] = [{
                            "firstFrame": 0, "lastFrame": 11, "sourceHitstop": 0, "targetHitstop": 0,
                            "projectileResponse": "Reflect", "reflectionFixedDamage": 73, "boxes": [rect(0, 50, 0, 50)]}]
                paths.append(folder / f"p{seat + 1}.json")
                paths[-1].write_text(json.dumps(doc), encoding="utf-8")
            jab = "J" if caster else "Comma"
            keys = wave_keys(caster, False) + [f"45:down:{jab}", f"46:up:{jab}"]
            events = [(41, "Reflected", 1 - caster, 0), (49, "Hit", 1 - caster, 73)]
            health = (1000, 927) if caster else (927, 1000)
            states = entity_states(capture(binary, project, folder, variant, health, events, keys, paths, 78))
            speed = (-4 if caster else 4) * 65536
            for tick, expected in ((41, [(1, caster, speed, 0, 296)]), (42, [(1, 1 - caster, -speed, 0, 295)]), (89, [])):
                if states.get(tick) != expected:
                    raise RuntimeError(f"{variant} tick {tick} expected {expected}, got {states.get(tick)}")
            print(f"PASS {variant}  HP {health}  {events}", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--binary", required=True, type=Path, help="Godot .NET executable")
    parser.add_argument("--project", type=Path, default=ROOT, help="Built game directory")
    parser.add_argument("--terry", action="store_true", help="Also test six real mirrors and two temporary opt-in duels")
    options = parser.parse_args()
    for case in CASES:
        with TemporaryDirectory() as scratch:
            run(options.binary.resolve(), options.project.resolve(), Path(scratch), *case)
    if options.terry:
        run_terry(options.binary.resolve(), options.project.resolve())
