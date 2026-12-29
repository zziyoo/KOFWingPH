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
    "bounds": [],
    "bounds-mirror": [],
}


def import_fighter(folder, seat, case):
    policy = json.loads((SOURCE / "policy.json").read_text(encoding="utf-8"))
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
    if case.startswith("bounds"):
        script = (SOURCE / "sample.cns").read_text(encoding="utf-8").replace(
            "edgebound = 40", "projedgebound = 40\nprojstagebound = 40").replace("39,-60", "39,-150")
        air = (SOURCE / "sample.air").read_text(encoding="utf-8")
        archive = folder / f"probe-{seat}.zip"
        with zipfile.ZipFile(archive, "w") as z:
            z.writestr("probe.def", "[Files]\ncmd=source.cmd\nanim=probe.air\n")
            z.writestr("source.cmd", script)
            z.writestr("probe.air", air)
        inputs = ["--archive", archive]
        rules["projectiles"][0]["edgeBoundSource"] = "matchedFixedBounds"
        rules["reviewedSourceSha256"] = hashlib.sha256(
            json.dumps([script, air], separators=(",", ":"), ensure_ascii=False).encode()).hexdigest()
    config = folder / f"policy-{seat}.json"
    config.write_text(json.dumps(policy), encoding="utf-8")
    output = folder / f"seat-{seat}"
    subprocess.run([
        sys.executable, "-m", "mugen_importer.combat", *inputs, "--policy", config, "--fighter-id", f"WaveProbe{seat}",
        "--visual-id", f"wave-probe-{seat}", "--output", output,
    ], cwd=ROOT / "tools/MugenImporter", check=True, timeout=60,
        env={**os.environ, "PYTHONDONTWRITEBYTECODE": "1"})
    report = json.loads((output / "import-report.json").read_text(encoding="utf-8"))
    if report["gaps"] or len(report["projectileInteractions"]["linked"]) != 2:
        raise RuntimeError(f"{case} seat {seat} import gaps: {report['gaps']}")
    return output / "fighter.json"


def duel(binary, project, folder, case):
    keys = ["1:down:Key1", "5:down:J", "7:down:Comma", "9:down:Enter",
            "11:up:J", "11:up:Comma", "11:up:Enter"]
    actions = [(28, "Slash" if case.endswith("mirror") else "U")]
    if case.endswith("clash"):
        actions.append((28, "Slash"))
    elif not case.startswith("bounds"):
        actions.append((43, "K" if case == "mirror" else "Period"))
    if case in ("rally", "reset"):
        actions.extend([(53, "K"), (67, "Period")])
    for frame, key in actions:
        keys.extend([f"{frame}:down:{key}", f"{frame + 2}:up:{key}"])
    # Like godot_duel.py, activate capture input but quit before the headless screenshot.
    stage = ["--duel=121", "--stage-bounds=-160,160"] if case.startswith("bounds") else ["--duel=120"]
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
    bounds = case.startswith("bounds")
    end, outcome, owner, damage = expected[-1] if expected else (0, "Miss", caster, 0)
    clash = outcome == "Clash"
    paid = outcome == "Hit"
    attempts = re.findall(r"Type = MoveStarted, SourceFighterId = (\d), TargetFighterId = \d, MoveId = WaveProbe\dState210,", log)
    windows = ["1", "0", "1"] if case in ("rally", "reset") else [str(1 - caster)]
    check("response inputs", attempts, [] if clash or bounds else windows)
    states = {int(f): rows.split(";") if rows else [] for f, rows in re.findall(
        r"^\[EntityAudit\] .*?state=(\d+) .*?projectiles=(.*)$", log, re.M)}

    def wave(age, origin, credit, x, entity_id=1):
        # Raw Q16.16 coordinates. Source identity never flips.
        return (f"{entity_id},{credit},WaveProbe{origin}Projectile9,WaveProbe{origin}State200,"
                f"{x * 65536},{(150 if bounds else 60) * 65536},{(6 if credit == 0 else -6) * 65536},0,{90 - age}")

    if bounds:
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
        # The State 210 recovery pose is narrower than the default standing hurtbox.
        contact_x = 99 if owner == 0 and case != "mirror" else 81
        check("contact", states[end + 1], [wave(end - 24, caster, owner, contact_x if owner == 0 else -contact_x)])
        check("post-contact removal", states[end + 2], [])
    contacts = [tuple(map(int, row)) for row in re.findall(
        r"^\[ProjectileContactAudit\] logic=(\d+) owner=(\d+) .*?id=(\d+) .*?age=(\d+) .*?damage=(\d+)", log, re.M)]
    check("paid contacts", contacts, [(end, owner, 1, end - 24, damage)] if paid else [])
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
