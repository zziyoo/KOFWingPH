"""D5 real-input Vulkan evidence for Terry 800/805 throws and the original tech window.

Runs the normal game entry (Vulkan) with frozen default bindings, walks into throw range,
and schedules the physical F/B + HeavyPunch/HeavyKick chord. Captures logic-frame screenshots
and asserts the authoritative ThrowAudit stream (grab, one-shot damage, release, tech).
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "build" / "mvp-d5-throw"
SCREENSHOTS = ROOT / "docs" / "mvp-d" / "screenshots" / "throw"

SCENARIOS = {
    "punch800-default": {
        "keys": ["40:down:D", "130:down:K", "133:up:K", "145:up:D"],
        "shots": [133, 145, 155, 161, 170, 190],
        "move": "TerryHeavyPunchThrow800",
        "damage": {134, 142, 148},
    },
    "punch800-mode2": {
        "keys": ["40:down:Left", "130:down:Period", "133:up:Period", "145:up:Left"],
        "shots": [138, 150, 160, 166, 175, 195],
        "move": "TerryHeavyPunchThrow800",
        "damage": {134, 142, 148},
    },
    "kick805-default": {
        "keys": ["40:down:D", "130:down:I", "133:up:I", "145:up:D"],
        "shots": [133, 150, 166, 181, 190, 210],
        "move": "TerryHeavyKickThrow805",
        "damage": {119, 126, 134},
    },
    "tech800-default": {
        "keys": ["40:down:D", "130:down:K", "133:up:K",
                 "133:down:Right", "133:down:Period", "140:up:Period", "140:up:Right", "145:up:D"],
        "shots": [133, 134, 141, 145, 155, 170],
        "move": "TerryHeavyPunchThrow800",
        "tech": True,
    },
}


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run(godot: Path, name: str, spec: dict, quit_frame: int, with_shots: bool = True) -> tuple[str, Path]:
    folder = OUT / name
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    shots = folder / "shots"
    command = [
        str(godot), "--path", str(ROOT), "--rendering-method", "forward_plus",
        "--rendering-driver", "vulkan", "--audio-driver", "Dummy", "--",
        "--ui-maxfps=60", "--ui-logic", "--frozen-default-bindings",
        "--ui-auto-start=duel", f"--ui-quit-frame={quit_frame}",
        "--throw-audit",
    ] + ([f"--ui-shot-dir={shots.as_posix()}",
          "--ui-shot-logic=" + ",".join(str(frame) for frame in spec["shots"])]
         if with_shots else []) + [f"--ui-logic-key={step}" for step in spec["keys"]]
    log = folder / "run.log"
    with log.open("wb") as stream:
        result = subprocess.run(command, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT,
                                timeout=240)
    text = log.read_bytes().decode("utf-8", errors="replace")
    if result.returncode != 0:
        raise RuntimeError(f"{name}: Godot exit {result.returncode}; {log}")
    for line in text.splitlines():
        if line.startswith(("ERROR:", "SCRIPT ERROR:")):
            raise RuntimeError(f"{name}: {line}")
    return text, shots


def events(text: str) -> list[dict]:
    rows = []
    for line in text.splitlines():
        if not line.startswith("[ThrowAudit]"):
            continue
        row = {"event": re.search(r"event=(\S+)", line).group(1)}
        for key in ("logic", "source", "target", "amount", "tick", "health", "mask", "vstate"):
            match = re.search(rf" {key}=(\S+)", line)
            if match:
                row[key] = int(match.group(1)) if key not in ("vstate",) else match.group(1)
        move = re.search(r" move=(\S+)", line)
        if move:
            row["move"] = move.group(1)
        rows.append(row)
    return rows


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    args = parser.parse_args()
    SCREENSHOTS.mkdir(parents=True, exist_ok=True)
    report = {"godot": str(args.godot), "scenarios": {}}

    for name, spec in SCENARIOS.items():
        text, shots = run(args.godot, name, spec, 760, with_shots=not spec.get("tech"))
        shot_text = None
        if spec.get("tech"):
            shot_text, shots = run(args.godot, name + "-shots", spec, 760, with_shots=True)
        if "[MvpScreen] Battle" not in text:
            raise RuntimeError(f"{name}: battle never started")
        rows = events(text)
        hits = [row for row in rows if row["event"] == "ThrowHit"]
        damages = [row for row in rows if row["event"] == "ThrowDamage"]
        releases = [row for row in rows if row["event"] == "ThrowRelease"]
        techs = [row for row in rows if row["event"] == "ThrowTech"]
        locks = [row for row in rows if row["event"] == "Lock"]
        assert len(hits) == 1, f"{name}: expected one grab, got {hits}"
        assert hits[0]["move"] == spec["move"], f"{name}: {hits[0]}"
        if spec.get("tech"):
            assert len(techs) == 1, f"{name}: tech missing {rows}"
            assert not damages, f"{name}: damage after tech {damages}"
            assert not releases, f"{name}: release after tech {releases}"
        else:
            assert len(damages) == 1, f"{name}: expected one scheduled damage, got {damages}"
            assert damages[0]["amount"] in spec["damage"], f"{name}: {damages[0]}"
            assert len(releases) == 1, f"{name}: expected release, got {releases}"
            assert len([row for row in locks if row.get("mask") == 1]) >= 1, f"{name}: damage mask missing"
        images = sorted(shots.glob("*.png"))
        assert images, f"{name}: no screenshots"
        destination = SCREENSHOTS / name
        if destination.exists():
            shutil.rmtree(destination)
        destination.mkdir(parents=True)
        copied = []
        for image in images:
            target = destination / image.name
            shutil.copy2(image, target)
            copied.append({"file": image.name, "sha256": sha(target)})
        report["scenarios"][name] = {
            "grab": hits[0],
            "damage": damages,
            "release": releases,
            "tech": techs,
            "log": f"{OUT.name}/{name}/run.log",
            "logSha256": sha(OUT / name / "run.log"),
            "screenshots": copied,
            "screenshotRun": (f"{OUT.name}/{name}-shots/run.log" if shot_text else None),
        }
        print(f"{name}: grab={hits[0].get('logic')} "
              f"damage={[d.get('amount') for d in damages]} "
              f"release={[r.get('logic') for r in releases]} tech={[t.get('logic') for t in techs]}")

    report_path = ROOT / "docs" / "mvp-d" / "d5_throw_vulkan.json"
    report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(report_path)


if __name__ == "__main__":
    main()
