"""Godot in-process rollback test. No room, transport, or roster changes."""
import argparse
from collections import Counter
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "tests/ProjectileInteractions"))
from removal_duel import check, import_actors, run, stage_runtime


def prepare(binary, project, game):
    visuals = import_actors(game, "contact")
    stage_runtime(binary, project, game)
    # Use the provided cache for Godot imports only. Compile all current
    # product sources plus the probe inside this temporary copy.
    shutil.copyfile(ROOT / "NewKOF.csproj", game / "NewKOF.csproj")
    shutil.copytree(ROOT / "core/BattleCore", game / "core/BattleCore",
                    ignore=shutil.ignore_patterns("obj", "bin"))
    shutil.copytree(ROOT / "scripts", game / "scripts", dirs_exist_ok=True)
    shutil.copyfile(HERE / "RemovalLoopback.cs", game / "scripts/RemovalLoopback.cs")
    for i in (0, 1):
        shutil.copyfile(game.parent / "contact" / f"actor{i}/fighter.json", game / f"actor{i}.json")
    (game / "RemovalLoopback.tscn").write_text("""[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://scripts/RemovalLoopback.cs" id="1"]
[node name="RemovalLoopback" type="Node"]
script = ExtResource("1")
""", encoding="utf8")
    # Reuse locally installed packages and avoid modifying the supply project.
    packages = Path(os.environ.get("NUGET_PACKAGES", str(Path.home() / ".nuget/packages"))).resolve()
    subprocess.run(["dotnet", "build", "NewKOF.csproj", "-c", "Debug", "--source", packages,
                    "-p:NuGetAudit=false", "--nologo"], cwd=game, check=True)
    return visuals


def verify(log):
    # Every commit should independently obtain exactly these pictures on
    # both clients. A prediction, repeated draw or packet replay cannot
    # own a removal even if a later committed frame has the same number.
    expected = Counter()
    for caster in (0, 1):
        for client in (0, 1):
            for side in (0, 1):
                for frame, action, age in ((7, 300, 0), (8, 303, 0), (9, 303, 1)):
                    expected[caster, client, frame, side + 1, side, "Cancel", action,
                             age, str(bool(side)), -16 * (1 - 2 * side)] += 1
            for age in range(3):
                expected[caster, client, 33 + age, 3, caster, "Hit", 301, age,
                         str(bool(caster)), 16 * (1 - 2 * caster)] += 1
    current = None
    steps, draws = Counter(), Counter()
    commits = Counter()
    for line in log.splitlines():
        if line.startswith("LOOP_COMMIT "):
            check(current is None, "Nested presentation")
            current = tuple(map(int, line.split()[1:]))
            commits[current] += 1
        elif line == "LOOP_END":
            check(current is not None, "Orphan presentation")
            current = None
        elif line.startswith(("[ProjectileRemovalStep]", "[ProjectileRemovalAudit]")):
            check(current is not None, f"Speculative or duplicate publication: {line}")
            row = dict(re.findall(r"(\w+)=([^\s]+)", line))
            frame = current[2]
            check(int(row["y"]) == 60 * 65536 and int(row["x"]) % 65536 == 0, line)
            key = (*current, int(row["id"]), int(row["owner"]), row["reason"], int(row["action"]),
                   int(row["age"]), row["left"], int(row["x"]) // 65536)
            if line.startswith("[ProjectileRemovalStep]"):
                check(int(row["scope"]) == 1 and int(row["logic"]) == frame, line)
                steps[key] += 1
            else:
                check(int(row["state"]) == frame + 1 and row["sprite"] == "True", line)
                draws[key] += 1
    check(current is None and commits == Counter((a, c, f) for a in range(2) for c in range(2)
                                               for f in range(44)), "Missing or duplicate commits")
    for name, rows in (("steps", steps), ("draws", draws)):
        check(rows == expected, f"{name}: missing {expected - rows}, extra {rows - expected}")
    check("[ProjectileEndAudit]" not in log, "Unexpected legacy ending")
    check(log.splitlines().count("LOOP_REJECT equal-hash missing-cues") == 1,
          "Missing negative witness check")
    summaries = re.findall(r"^LOOP_PASS caster=([01]) commits=88 batches=3 replayed=24 hash=([A-F0-9]{16})$",
                           log, re.M)
    check([seat for seat, _ in summaries] == ["0", "1"], "Missing terminal checks")
    for seat, digest in summaries:
        print(f"PASS in-process caster={seat} commits=88 replays=24 pictures=18 hash={digest}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--binary", type=Path, required=True, help="Godot .NET executable")
    parser.add_argument("--project", type=Path, default=ROOT, help="Built and imported project for the resource cache")
    args = parser.parse_args()
    with TemporaryDirectory(prefix="removal-loop-") as tmp:
        game = Path(tmp) / "game"
        binary = args.binary.resolve()
        visuals = prepare(binary, args.project.resolve(), game)
        log = run(binary, game, ["res://RemovalLoopback.tscn", "--", "--projectile-box-audit",
                                 "--power=0", *[f"--p{i+1}-visual={v}" for i, v in enumerate(visuals)]],
                  game.parent / "probe-home")
        verify(log)


if __name__ == "__main__":
    main()
