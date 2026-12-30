"""Import both synthetic fighters via the CLI and play their untouched output through Boot."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
from tempfile import TemporaryDirectory
import zipfile

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "tests/fixtures/generic-import/interactions"
# Logical frame, event, credited seat, damage. Both controls still allow interactions.
CASES = {
    "attack": [(53, "Hit", 0, 40)],
    "default": [(41, "Reflected", 1, 0), (59, "Hit", 1, 40)],
    "enhanced": [(41, "Reflected", 1, 0), (59, "Hit", 1, 60)],
    "mirror": [(41, "Reflected", 0, 0), (59, "Hit", 0, 60)],
    "nonreflectable": [(53, "Hit", 0, 40)],
    "destroy": [(41, "Destroyed", 1, 0)],
    "protected": [(53, "Hit", 0, 40)],
    "reset": [(41, "Reflected", 1, 0), (50, "Reflected", 0, 0), (71, "Hit", 0, 40)],
    "rally": [(41, "Reflected", 1, 0), (50, "Reflected", 0, 0), (71, "Hit", 0, 50)],
    "clash": [(34, "Clash", 0, 0)],
    "attack-clash": [(35, "Clash", 0, 0)],
    "priority-even": [(34, "Clash", 0, 0)],
    "priority": [(34, "Clash", 0, 0), (50, "Hit", 0, 40)],
    "priority-mirror": [(34, "Clash", 0, 0), (50, "Hit", 1, 40)],
    "bounds": [],
    "bounds-mirror": [],
    "timing": [],
    "timing-mirror": [],
    "count": [],
    "count-mirror": [],
    "return-last": [(41, "Reflected", 1, 0), (59, "Hit", 1, 60)],
    "return-last-mirror": [(41, "Reflected", 0, 0), (59, "Hit", 0, 60)],
    "return-expired": [(41, "Reflected", 1, 0)],
    "return-expired-mirror": [(41, "Reflected", 0, 0)],
    "p1-touch": [(28, "Hit", 0, 40)],
    "p1-touch-mirror": [(28, "Hit", 1, 40)],
    "p1-clash": [(24, "Clash", 0, 0)],
    "p1-win": [(24, "Clash", 0, 0), (28, "Hit", 0, 40)],
    "p1-win-mirror": [(24, "Clash", 0, 0), (28, "Hit", 1, 40)],
    "p1-default": [],
    "p1-default-mirror": [],
    "p1-paired": [],
    "p1-paired-mirror": [],
}
HIGH_CASES = {"bounds", "bounds-mirror", "timing", "timing-mirror", "count", "count-mirror"}
PRIORITIES = {"priority-even": (2, 2), "priority": (2, 1), "priority-mirror": (1, 2)}
RETURN_TTL = {"return-last": 36, "return-last-mirror": 36, "return-expired": 35, "return-expired-mirror": 35}


def timed_pair(script, rules):
    # Element 3 starts at tick 6. Both alternatives for ID 9 select tick 7.
    start = script.index("[State 200, wave]")
    end = script.index("[State 200, finish]")
    controller = script[start:end].replace("projremovetime = 90", "projremovetime = 12")
    original = "trigger1 = animelem = 2"
    first = controller.replace(original, "triggerall = time = 7\ntrigger1 = AnimElem = 3, = 1\n"
                                         "trigger2 = AnimElemTime(3) = 1")
    second = controller.replace("projid = 9", "projid = 10").replace(original, "trigger1 = AnimElem = 3, 4")
    rules["projectiles"].append({**rules["projectiles"][0], "projId": 10})
    return script[:start] + first + second + script[end:]


def import_fighter(folder, seat, case):
    p1 = case.startswith("p1-")
    fixture = SOURCE.parent / "p1" if p1 else SOURCE
    policy = json.loads((fixture / "policy.json").read_text(encoding="utf-8"))
    rules = policy["projectileInteractions"]
    if case in ("attack", "attack-clash"):
        rules["projectiles"][0]["clashBoxSource"] = "attack"
    if case == "default" or (seat == 0 and case == "reset"):
        rules["responses"][0].pop("reflectionDamageMultiplier")
    if case == "rally" and seat == 0:
        rules["responses"][0]["reflectionDamageMultiplier"] = 1.25
    if case == "nonreflectable":
        profile = rules["projectiles"][0]["interaction"]
        profile["reflectable"] = False
        profile.pop("maxReflections")
    if case in ("destroy", "protected"):
        response = rules["responses"][0]
        response["projectileResponse"] = "Destroy"
        response.pop("reflectionDamageMultiplier")
        rules["projectiles"][0]["interaction"]["destructibleByStrikes"] = case == "destroy"
    inputs = ["--source", SOURCE / "sample.cns", "--air", SOURCE / "sample.air"]
    if p1 or case in HIGH_CASES or case in RETURN_TTL or case in PRIORITIES:
        stem = "shot" if p1 else "sample"
        script = (fixture / f"{stem}.cns").read_text(encoding="utf-8")
        air = (fixture / f"{stem}.air").read_text(encoding="utf-8")
        if p1:
            if case.startswith("p1-win") and seat != int(case.endswith("mirror")):
                script = script.replace("projpriority = 2", "projpriority = 1")
            if case.startswith(("p1-default", "p1-paired")):
                script = script.replace("16,-60", "16,-120")
            if case.startswith("p1-paired"):
                script = script.replace("postype = P1", "postype = P1\nprojedgebound=24\nprojstagebound=24")
                rules["projectiles"][0]["edgeBoundSource"] = "matchedFixedBounds"
        elif case in PRIORITIES:
            projectile = rules["projectiles"][0]
            projectile["prioritySource"] = "ikemenSingleHit"
            projectile["interaction"].pop("priority")
            script = script.replace("projhits = 1", f"projhits = 1\nprojpriority = {PRIORITIES[case][seat]}", 1)
        elif case in RETURN_TTL:
            # The first trigger belongs to the projectile. Keep the response unchanged.
            script = script.replace("trigger1 = animelem = 2", "trigger1 = Time = 5 && AnimElem = 2, = 0", 1)
            script = script.replace("projremovetime = 90", f"projremovetime = {RETURN_TTL[case]}")
        else:
            script = script.replace("edgebound = 40", "projedgebound = 40\nprojstagebound = 40")
            script = script.replace("39,-60", "39,-150")
            rules["projectiles"][0]["edgeBoundSource"] = "matchedFixedBounds"
            if case.startswith("timing"):
                script = timed_pair(script, rules)
            elif case.startswith("count"):
                script = script.replace("trigger1 = animelem = 2",
                                        "triggerall = NumProjID(9) = 0\ntrigger1 = AnimElem = 3, >= 1", 1)
                script = script.replace("projremovetime = 90", "projremovetime = 3")
                rules["projectiles"][0]["countSource"] = "ownerAtFrameStart"
                policy["projectileMaxAlive"] = 2  # The capacity alone would allow overlapping shots.
        archive = folder / f"probe-{seat}.zip"
        with zipfile.ZipFile(archive, "w") as z:
            info = "[Info]\nmugenversion=1.1\nlocalcoord=320,240\n" if p1 else ""
            z.writestr("probe.def", info + "[Files]\ncmd=source.cmd\nanim=probe.air\n")
            z.writestr("source.cmd", script)
            z.writestr("probe.air", air)
        inputs = ["--archive", archive]
        rules["reviewedSourceSha256"] = hashlib.sha256(
            json.dumps([script, air], separators=(",", ":"), ensure_ascii=False).encode()).hexdigest()
    config = folder / f"policy-{seat}.json"
    config.write_text(json.dumps(policy), encoding="utf-8")
    output = folder / f"seat-{seat}"
    result = subprocess.run([
        sys.executable, "-m", "mugen_importer.combat", *inputs, "--policy", config, "--fighter-id", f"WaveProbe{seat}",
        "--visual-id", f"wave-probe-{seat}", "--output", output,
    ], cwd=ROOT / "tools/MugenImporter", timeout=60,
        env={**os.environ, "PYTHONDONTWRITEBYTECODE": "1"})
    report = json.loads((output / "import-report.json").read_text(encoding="utf-8"))
    if report["gaps"]:
        raise RuntimeError(f"{case} seat {seat} import gaps: {report['gaps']}")
    result.check_returncode()
    linked = report["projectileInteractions"]["linked"]
    if len(linked) != len(rules["projectiles"]) + len(rules["responses"]):
        raise RuntimeError(f"{case} seat {seat} incomplete links: {linked}")
    return output / "fighter.json"


def duel(binary, project, folder, case):
    keys = ["1:down:Key1", "5:down:J", "7:down:Comma", "9:down:Enter",
            "11:up:J", "11:up:Comma", "11:up:Enter"]
    actions = [(28, "Slash" if case.endswith("mirror") else "U")]
    if case.endswith("clash") or case in PRIORITIES or case.startswith("p1-win"):
        actions = [(28, "U"), (28, "Slash")]
    elif case not in HIGH_CASES and not case.startswith("p1-"):
        actions.append((43, "K" if case.endswith("mirror") else "Period"))
    if case in ("rally", "reset"):
        actions.extend([(53, "K"), (67, "Period")])
    for frame, key in actions:
        keys.extend([f"{frame}:down:{key}", f"{frame + 2}:up:{key}"])
    # Like godot_duel.py, activate capture input but quit before the headless screenshot.
    stage = ["--duel=121", "--stage-bounds=-160,160"] if case in HIGH_CASES else ["--duel=120"]
    if case.startswith("p1-"):
        stage = ["--duel=40", "--stage-bounds=-160,160"]
    args = [binary, "--headless", "--path", project, "--fixed-fps", "60", "--quit-after", "100",
            "--", "--frozen-default-bindings", "--capture-input-only", "--visual-audit", "--entity-audit",
            "--power=0", "--power-audit", "--projectile-contact-audit", *stage,
            f"--shot={folder / 'unused.png'}", "--shotframes=130",
            *[f"--p{i + 1}-fighter-file={import_fighter(folder, i, case)}" for i in (0, 1)],
            *["--renderkey=" + key for key in keys]]
    proc = subprocess.run(args, cwd=project, capture_output=True, text=True, timeout=90,
                          env={**os.environ, "XDG_DATA_HOME": str(folder), "APPDATA": str(folder)})
    log = proc.stdout + proc.stderr
    errors = [line for line in log.splitlines() if line.startswith(("ERROR:", "SCRIPT ERROR:"))]
    if proc.returncode or errors:
        raise RuntimeError(f"{case} exit={proc.returncode} errors={errors}")
    return log


def verify(log, case, expected):
    def check(label, actual, want):
        if actual != want:
            raise RuntimeError(f"{case} {label}: expected {want}, got {actual}")

    events = [(int(f), kind, int(s), int(d)) for f, kind, s, d in re.findall(
        r"Frame = (\d+), EventId = \d+, Type = Projectile(\w+), SourceFighterId = (\d+), .*?Amount = (\d+)", log)]
    check("events", events, expected)
    caster = int(case.endswith("mirror"))
    bounds = case in HIGH_CASES
    timing = case.startswith("timing")
    count = case.startswith("count")
    lifetime = 3 if count else 12 if timing else RETURN_TTL.get(case, 90)
    end, outcome, owner, damage = expected[-1] if expected else (0, "Miss", caster, 0)
    clash = any(kind == "Clash" for _, kind, _, _ in expected)
    paid = outcome == "Hit"
    attempts = re.findall(r"Type = MoveStarted, SourceFighterId = (\d), TargetFighterId = \d, MoveId = WaveProbe\dState210,", log)
    windows = ["1", "0", "1"] if case in ("rally", "reset") else [str(1 - caster)]
    p1 = case.startswith("p1-")
    check("response inputs", attempts, [] if clash or bounds or p1 else windows)
    states = {int(f): rows.split(";") if rows else [] for f, rows in re.findall(
        r"^\[EntityAudit\] .*?state=(\d+) .*?projectiles=(.*)$", log, re.M)}

    def wave(age, origin, credit, x, entity_id=1, proj_id=9):
        # Raw Q16.16 coordinates. Source identity never flips.
        y = 150 if bounds else 120 if p1 and not expected else 60
        vx = (8 if p1 else 6) * (1 - 2 * credit)
        return (f"{entity_id},{credit},WaveProbe{origin}Projectile{proj_id},WaveProbe{origin}State200,"
                f"{x * 65536},{y * 65536},{vx * 65536},0,{lifetime - age}")

    if p1:
        last_age = 4 if paid else -1 if clash else 26 if case.startswith("p1-paired") else 28
        for state in range(19, 91):
            age = state - 25
            live = []
            if 0 <= age <= last_age:
                x = (1 - 2 * caster) * (-16 + age * 8)
                live.append(wave(age, caster, caster, x, caster + 1 if clash else 1))
            check(f"P1 state {state}", states[state], live)
    elif timing or count:
        casts = re.findall(r"Frame = (\d+), EventId = \d+, Type = MoveStarted, SourceFighterId = (\d), "
                           r"TargetFighterId = \d, MoveId = WaveProbe\dState200,", log)
        check("single cast", casts, [("19", str(caster))])
        # The one-shot pair uses ticks 7 and 10. NumProjID instead sees the expiring
        # shot at frame start, so states 30 and 34 are empty. Tick 16 ends the window.
        births = ((27, 1, 9), (31, 2, 9), (35, 3, 9)) if count else ((27, 1, 9), (30, 2, 10))
        # The first displacement counts at age zero. Each wave starts at ±(121 - 39 - 6).
        sign = 1 if caster == 0 else -1
        for state in range(19, 91):
            live = []
            for birth, entity, projectile in births:
                age = state - birth
                if 0 <= age < lifetime:
                    live.append(wave(age, caster, caster, sign * (-76 + 6 * age), entity, projectile))
            check(f"state {state}", states[state], live)
    elif bounds:
        sign = 1 if caster == 0 else -1
        check("exact limit", states[71], [wave(46, caster, caster, sign * 200)])
        check("crossed", states[72], [wave(47, caster, caster, sign * 206)])
        check("removed", states[73], [])
    elif clash:
        # At age 9 the centres are ±21. At age 10 they reach ±15 and the forward
        # edge changes from 16 to 36. The 14-unit attack boxes need another tick.
        check("age 9", states[34], [wave(9, 0, 0, -21), wave(9, 1, 1, 21, 2)])
        if case == "attack-clash":
            check("age 10", states[35], [wave(10, 0, 0, -15), wave(10, 1, 1, 15, 2)])
        if paid:
            # The survivor crosses the neutral axis without changing its ID, owner or TTL.
            sign = 1 if owner == 0 else -1
            for age in range(10, 27):
                x = sign * (-75 + age * 6)
                check(f"survivor age {age}", states[25 + age], [wave(age, owner, owner, x, owner + 1)])
            # At F49 the centres are 45 units apart, just outside 30 + 14.
            # At F50 the gap is 39. Neither fighter is in the narrow response pose.
            poses = re.findall(r"^\[VisualAudit\] .*?frame=49 p1=1000,-?\d+,0,(\w+),.*? p2=1000,-?\d+,0,(\w+),", log, re.M)
            check("pre-contact pose", poses, [("Standing", "Standing")])
            check("spent survivor removed", states[end + 2], [])
        else:
            check("simultaneous removal", states[end + 1], [])
    elif outcome == "Destroyed":
        check("incoming", states[41], [wave(16, 0, 0, 21)])
        check("destroyed", states[42], [])
    else:
        sign = 1 if caster == 0 else -1
        check("incoming", states[41], [wave(16, caster, caster, 21 * sign)])
        check("first window", states[42], [wave(17, caster, expected[0][2], 27 * sign)])
        if case in ("rally", "reset"):
            check("second window", states[51], [wave(26, 0, 0, -27)])
        if case in RETURN_TTL:
            # Reflection changes credit at age 17, never the original expiry.
            check("before return", states[59], [wave(34, caster, owner, -75 * sign)])
            check("return", states[60], [wave(35, caster, owner, -81 * sign)] if paid else [])
            check("return removed", states[61], [])
        else:
            # The State 210 recovery pose is narrower than the default standing hurtbox.
            contact_x = 99 if owner == 0 and case != "mirror" else 81
            check("contact", states[end + 1], [wave(end - 24, caster, owner, contact_x if owner == 0 else -contact_x)])
            check("post-contact removal", states[end + 2], [])
    contacts = [tuple(map(int, row)) for row in re.findall(
        r"^\[ProjectileContactAudit\] logic=(\d+) owner=(\d+) .*?id=(\d+) .*?age=(\d+) .*?damage=(\d+)", log, re.M)]
    contact_id = owner + 1 if clash else 1
    check("paid contacts", contacts, [(end, owner, contact_id, end - 24, damage)] if paid else [])
    payments = [tuple(map(int, row)) for row in re.findall(
        r"^\[PowerAudit\] logic=(\d+) fighter=(\d+) .*?delta=(-?\d+)", log, re.M)]
    gains = [(19, seat, 20) for seat in ((0, 1) if clash else (caster,))]
    if paid:
        gains.extend((end, seat, 30 if seat == owner else 12) for seat in (0, 1))
    check("power", payments, gains)
    final = re.findall(r"^\[VisualAudit\] .*?frame=(\d+) p1=(\d+),.*? p2=(\d+),", log, re.M)
    hp = [1000, 1000]
    hp[1 - owner] -= damage
    check("final HP", tuple(map(int, final[-1])), (89, *hp))
    print(f"PASS {case}  HP {hp}  events {events}  power {payments}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--binary", required=True, type=Path, help="Godot .NET executable")
    parser.add_argument("--project", type=Path, default=ROOT, help="Built game directory")
    options = parser.parse_args()
    for name, results in CASES.items():
        with TemporaryDirectory() as scratch:
            verify(duel(options.binary.resolve(), options.project.resolve(), Path(scratch), name), name, results)
