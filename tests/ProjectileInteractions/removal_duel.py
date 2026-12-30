"""Check the imported projectile removal clips through the real Godot .NET Boot scene."""
import argparse
from collections import Counter
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile

from import_duel import CASES, ROOT, verify

IMPORTER = ROOT / "tools/MugenImporter"
sys.path.insert(0, str(IMPORTER))
from mugen_importer.air import parse_air
from mugen_importer.projectile_interactions import source_digest

FIXTURE = ROOT / "tests/fixtures/generic-import/p1"
ATLAS = ROOT / "tests/fixtures/mugen/fixture/atlas-000.png"
CASES_BY_SOURCE = {
    "contact": ("p1-touch", "p1-touch-mirror", "p1-clash", "p1-guard", "p1-guard-mirror"),
    "expired": ("p1-expired", "p1-expired-mirror"),
    "boundary": ("p1-default", "p1-default-mirror"),
}


def check(ok, message):
    if not ok:
        raise RuntimeError(message)


def write(path, value):
    path.write_text(json.dumps(value, separators=(",", ":")), encoding="utf-8")


def import_actors(game, variant):
    work = game.parent / variant
    work.mkdir()
    script = (FIXTURE / "shot.cns").read_text(encoding="utf-8").replace(
        "projhitanim = -1", "projhitanim = 301\nprojremanim = -1\nprojcancelanim = 303")
    if variant != "contact":
        script = script.replace("projremanim = -1", "projremanim = 302\nguard.dist = 0,0")
        if variant == "expired":
            script = script.replace("projremovetime = 90", "projremovetime = 4")
        else:
            script = script.replace("16,-60", "16,-120")
    air = (FIXTURE / "shot.air").read_text(encoding="utf-8").replace("-1, 0, 0, 0,", "1, 1, 0, 0,")
    air += """
[Begin Action 301]
1, 2, 0, 0, 1
1, 3, 0, 0, 2
[Begin Action 302]
1, 4, 0, 0, 1
1, 5, 0, 0, 1
[Begin Action 303]
1, 6, 0, 0, 2
[Begin Action 0]
1, 1, 0, 0, 1
"""
    policy = json.loads((FIXTURE / "policy.json").read_text(encoding="utf-8"))
    review = policy["projectileInteractions"]
    review["reviewedSourceSha256"] = source_digest({"shot.cns": script}, air)
    review["projectiles"][0]["removalSource"] = "ikemenFinite"
    # Provide the idle pose only. All projectile clips must come from the CLI.
    policy["binding"] = dict(schemaVersion=2, scale=1, fallback="idle", states={},
                             clips={"idle": dict(action=0, clock="phase", loop=True)})
    write(work / "policy.json", policy)
    archive = work / "shot.zip"
    with ZipFile(archive, "w") as source:
        source.writestr("shot.def", "[Info]\nmugenversion=1.1\nlocalcoord=320,240\n"
                                    "[Files]\ncmd=shot.cmd\nanim=shot.air\n")
        source.writestr("shot.cmd", script)
        source.writestr("shot.air", air)

    actions, diagnostics = parse_air(air)
    check(not diagnostics, diagnostics)
    # Give every distinct ending element its own atlas page, so a stale
    # flight image cannot pass by reporting the new simulation action.
    cells = [dict(group=1, image=page + 1, origin_x=1, origin_y=3,
                  region=dict(page=page, x=0, y=0, w=4, h=4)) for page in range(6)]
    for action in actions:
        for frame in action["frames"]:
            check(frame["group"] == 1 and 1 <= frame["image"] <= len(cells), "unexpected or blank sprite")
            frame["sprite_index"] = frame["image"] - 1
    visuals = [f"shot-{variant}-{seat}" for seat in (0, 1)]
    for seat, visual in enumerate(visuals):
        output = work / f"actor{seat}"
        fighter = f"WaveProbe{seat}"
        result = subprocess.run([
            sys.executable, "-B", "-m", "mugen_importer.combat", "--archive", archive,
            "--policy", work / "policy.json", "--fighter-id", fighter,
            "--visual-id", visual, "--output", output,
        ], cwd=IMPORTER, timeout=60)
        report = json.loads((output / "import-report.json").read_text(encoding="utf-8"))
        check(not report["gaps"] and not report["releaseAccepted"], report["gaps"])
        result.check_returncode()
        binding = json.loads((output / "binding.json").read_text(encoding="utf-8"))
        clips = {"projectile": 300, "projectileHit": 301, "projectileCancel": 303}
        if variant != "contact":
            clips["projectileRemove"] = 302
        else:
            check(f"projectileRemove_{fighter}Projectile9" not in binding["clips"], "unexpected removal clip")
        for prefix, action in clips.items():
            clip = binding["clips"][f"{prefix}_{fighter}Projectile9"]
            check(clip["action"] == action and clip["loop"] is False, f"wrong clip for {prefix}")
        assets = game / "data/imported-characters" / visual
        assets.mkdir(parents=True)
        shutil.copyfile(output / "binding.json", assets / "binding.json")
        for page in range(len(cells)):
            shutil.copyfile(ATLAS, assets / f"atlas-{page:03}.png")
        write(assets / "manifest.json", dict(localcoord=320, sprites=cells, actions=actions))
    return visuals


def run(binary, game, args, home):
    home.mkdir()
    proc = subprocess.run([binary, "--headless", "--path", game, *args], cwd=game, timeout=90,
                          env={**os.environ, "XDG_DATA_HOME": str(home), "APPDATA": str(home),
                               "XDG_CONFIG_HOME": str(home), "XDG_CACHE_HOME": str(home)},
                          capture_output=True, text=True)
    log = proc.stdout + proc.stderr
    errors = [s for s in log.splitlines() if s.startswith(("ERROR:", "SCRIPT ERROR:"))]
    check(not proc.returncode and not errors, f"Godot exit {proc.returncode}: {errors or log[-1000:]}")
    return log


def stage_runtime(binary, project, game):
    # Import just the public fixture textures. Overlay the built game in this
    # disposable directory, never editing the supplied project or its cache.
    config = game / "project.godot"
    config.write_text('config_version=5\n[application]\nconfig/name="Removal Probe"\n', encoding="utf-8")
    run(binary, game, ["--editor", "--import"], game.parent / "import-home")
    for name in ("project.godot", "icon.svg", "icon.svg.import", ".godot/global_script_class_cache.cfg"):
        if (project / name).is_file():
            shutil.copyfile(project / name, game / name)
    for name in ("data", "scenes", "scripts", ".godot/mono/temp/bin", ".godot/imported"):
        shutil.copytree(project / name, game / name, dirs_exist_ok=True,
                        ignore=shutil.ignore_patterns("imported-characters"))


def verify_short(log, seat, guard):
    states = {int(f): row for f, row in re.findall(r"^\[EntityAudit\] .*?state=(\d+) .*?projectiles=(.*)$", log, re.M)}
    sign = 1 - 2 * seat
    for state in range(19, 91):
        age = state - 25
        live = ""
        if 0 <= age < (5 if guard else 4):
            x = sign * (-16 + 8 * age)
            live = (f"1,{seat},WaveProbe{seat}Projectile9,WaveProbe{seat}State200,"
                    f"{x * 65536},{60 * 65536},{sign * 8 * 65536},0,{(90 if guard else 4) - age}")
        check(states[state] == live, f"unexpected entity at state {state}: {states[state]}")
    events = re.findall(r"Frame = (\d+), EventId = \d+, Type = Projectile(\w+), SourceFighterId = (\d+)", log)
    check(events == ([("28", "Blocked", str(seat))] if guard else []), f"unexpected events {events}")
    contacts = re.findall(r"^\[ProjectileContactAudit\] logic=(\d+) owner=(\d+) .*?age=(\d+) .*?damage=(\d+)", log, re.M)
    check(contacts == ([("28", str(seat), "4", "3")] if guard else []), f"unexpected contacts {contacts}")
    payments = re.findall(r"^\[PowerAudit\] logic=(\d+) fighter=(\d+) .*?delta=(-?\d+)", log, re.M)
    expected = [("19", str(seat), "20")]
    if guard:
        expected.extend(("28", str(i), "10" if i == seat else "8") for i in (0, 1))
    check(payments == expected, f"unexpected payment {payments}")
    final = re.findall(r"^\[VisualAudit\] .*?frame=(\d+) p1=(\d+),.*? p2=(\d+),", log, re.M)
    check(final[-1] == ("89", *("997" if guard and i != seat else "1000" for i in (0, 1))), "unexpected HP")


def duel(binary, game, variant, visuals, case, invalid=""):
    casters = (0, 1) if case == "p1-clash" else (int(case.endswith("mirror")),)
    keys = ["1:down:Key1", "5:down:J", "7:down:Comma", "9:down:Enter",
            "11:up:J", "11:up:Comma", "11:up:Enter"]
    for seat in casters:
        key = ("U", "Slash")[seat]
        keys += [f"28:down:{key}", f"30:up:{key}"]
    guard = case.startswith("p1-guard")
    if guard:
        for key in (("Down", "Right") if casters[0] == 0 else ("S", "A")):
            keys += [f"37:down:{key}", f"39:up:{key}"]
    work = game.parent / variant
    log = run(binary, game, [
        "--fixed-fps", "60", "--quit-after", "100", "--", "--frozen-default-bindings",
        "--capture-input-only", "--visual-audit", "--entity-audit", "--power=0", "--power-audit",
        "--projectile-contact-audit", "--projectile-box-audit", "--sprite-load-audit",
        "--duel=40", "--stage-bounds=-160,160", f"--shot={work / 'unused.png'}", "--shotframes=130",
        *[f"--p{i+1}-fighter-file={work / f'actor{i}' / 'fighter.json'}" for i in (0, 1)],
        *[f"--p{i+1}-visual={visual}" for i, visual in enumerate(visuals)],
        *["--renderkey=" + k for k in keys],
    ], work / (case + invalid))
    expected = Counter()
    for side in casters:
        sign = 1 - 2 * side
        y = 60
        if case == "p1-clash":
            # Birth was cancelled. The native draw still shows the flight
            # image on this tick, then exactly two ticks of action 303.
            sequence = [(25, 300, 0), (26, 303, 0), (27, 303, 1)]
            reason, x, entity = "Cancel", -16 * sign, side + 1
        elif variant == "expired":
            sequence = [(29, 302, 0), (30, 302, 1)]
            reason, x, entity = "Expired", 8 * sign, 1
        elif variant == "boundary":
            sequence = [(54, 302, 0), (55, 302, 1)]
            reason, x, y, entity = "Boundary", 208 * sign, 120, 1
        else:
            sequence = [(30 + age, 301, age) for age in range(3)]
            reason, x, entity = "Hit", 16 * sign, 1
        pages = {"Hit": ("Hit", (1, 2)), "Expired": ("Remove", (3, 4)),
                 "Boundary": ("Remove", (3, 4)), "Cancel": ("Cancel", (5,))}
        suffix, ending = pages[reason]
        path = f"res://data/imported-characters/{visuals[side]}/atlas-"
        loaded = [(clip, int(page)) for clip, page in re.findall(
            rf"^\[SpriteLoadAudit\] clip=(projectile\w+) page=(\d+) path={re.escape(path)}", log, re.M)]
        wanted = [(f"projectile_WaveProbe{side}Projectile9", 0)]
        if not invalid:
            wanted.extend((f"projectile{suffix}_WaveProbe{side}Projectile9", page) for page in ending)
        check(loaded == wanted, f"{case} seat {side}: expected sprite pages {wanted}, got {loaded}")
        # Each element has its own previously unused atlas page. Check the
        # first actual texture load against the exact presented state.
        if not invalid:
            pages_by_state = {}
            page = None
            for line in log.splitlines():
                if line.startswith("[SpriteLoadAudit] clip=projectile") and f"path={path}" in line:
                    page = int(re.search(r"\bpage=(\d+)", line)[1])
                if line.startswith("[ProjectileRemovalAudit]") and f" owner={side} " in line:
                    pages_by_state[int(re.search(r"\bstate=(\d+)", line)[1])] = page
            expected_pages = {301: [1, 2, 2], 302: [3, 4], 300: [0], 303: [5, 5]}
            check(pages_by_state == {s: expected_pages[a][age] for s, a, age in sequence},
                  f"{case} seat {side}: wrong element transitions {pages_by_state}")
        for state, action, age in sequence:
            expected[(state, entity, side, reason, action, age, str(bool(side)),
                      x * 65536, y * 65536, str(not invalid))] += 1
    actual = Counter()
    for line in log.splitlines():
        if line.startswith("[ProjectileRemovalAudit]"):
            row = dict(re.findall(r"(\w+)=([^\s]+)", line))
            actual[(int(row["state"]), int(row["id"]), int(row["owner"]), row["reason"], int(row["action"]),
                    int(row["age"]), row["left"], int(row["x"]), int(row["y"]), row["sprite"])] += 1
    check(actual == expected, f"{case}: missing {expected - actual}, extra {actual - expected}")
    check("[ProjectileEndAudit]" not in log, "legacy ending played alongside the source action")
    # The live entity, initiative, contact, payment and HP must still match
    # the non-animated P1 route, including every frame after the last sprite.
    if variant == "expired" or guard:
        verify_short(log, casters[0], guard)
    else:
        verify(log, case, CASES[case])
    print(f"PASS removal {case}{invalid} ({sum(actual.values())} presentation samples)")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--binary", type=Path, required=True, help="Godot .NET executable")
    parser.add_argument("--project", type=Path, default=ROOT, help="Built and imported game directory")
    args = parser.parse_args()
    with TemporaryDirectory(prefix="removal-probe-") as tmp:
        game = Path(tmp) / "game"
        visuals = {variant: import_actors(game, variant) for variant in CASES_BY_SOURCE}
        stage_runtime(args.binary.resolve(), args.project.resolve(), game)
        for variant, cases in CASES_BY_SOURCE.items():
            for case in cases:
                duel(args.binary.resolve(), game, variant, visuals[variant], case)

        # The idle fallback has a real sprite. None of these broken output
        # bindings may substitute that sprite or alter the battle outcome.
        binding = game / "data/imported-characters" / visuals["contact"][0] / "binding.json"
        original = binding.read_text(encoding="utf-8")
        for invalid in ("-missing", "-loop", "-wrong-action"):
            doc = json.loads(original)
            clips = doc["clips"]
            key = "projectileHit_WaveProbe0Projectile9"
            if invalid == "-missing":
                del clips[key]
            elif invalid == "-loop":
                clips[key]["loop"] = True
            else:
                clips[key]["action"] = 303
            write(binding, doc)
            duel(args.binary.resolve(), game, "contact", visuals["contact"], "p1-touch", invalid)


if __name__ == "__main__":
    main()
