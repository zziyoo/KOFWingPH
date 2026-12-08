"""D6 guard-cancel AB/CD Vulkan evidence with real physical inputs.

The defender holds Back into P2's heavy punch, then presses AB/CD during Blockstun.
Assertions come from MoveAudit and PowerAudit: dedicated guard-cancel moves, exactly one
-1000 meter event, rejection with insufficient meter, and normal AB/CD unaffected at idle.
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
OUT = ROOT / "build" / "mvp-d6-gc"
SCREENSHOTS = ROOT / "docs" / "mvp-d" / "screenshots" / "guard-cancel"

BLOCK = ["80:down:A", "40:down:Left", "105:up:Left", "108:down:Period", "111:up:Period"]
SCENARIOS = {
    "gc-back": {
        "keys": BLOCK + ["140:down:O", "142:up:O"],
        "power": True,
        "expect": "TerryGuardCancelBack710",
        "cost": 1,
        "shots": [142, 150, 160, 180],
    },
    "gc-forward": {
        "keys": BLOCK + ["139:up:A", "140:down:D", "140:down:O", "142:up:O", "144:up:D"],
        "power": True,
        "expect": "TerryGuardCancelForward700",
        "cost": 1,
        "shots": [142, 150, 160, 180],
    },
    "gc-blowback": {
        "keys": BLOCK + ["140:down:P", "142:up:P"],
        "power": True,
        "expect": "TerryGuardCancelBlowback255",
        "cost": 1,
        "shots": [142, 150, 160, 200],
    },
    "gc-insufficient": {
        "keys": BLOCK + ["140:down:O", "142:up:O"],
        "power": False,
        "expect": None,
        "cost": 0,
        "shots": [142, 150],
    },
    "normal-ab": {
        "keys": ["80:down:A", "80:down:O", "82:up:O", "84:up:A"],
        "power": True,
        "expect": "TerryDodgeBack710",
        "cost": 0,
        "shots": [80, 90],
    },
    "normal-cd": {
        "keys": ["80:down:P", "82:up:P"],
        "power": True,
        "expect": "TerryGroundBlowback250",
        "cost": 0,
        "shots": [80, 95],
    },
}


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run(godot: Path, name: str, spec: dict, with_shots: bool) -> tuple[str, Path]:
    folder = OUT / name
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    shots = folder / "shots"
    command = [
        str(godot), "--path", str(ROOT), "--rendering-method", "forward_plus",
        "--rendering-driver", "vulkan", "--audio-driver", "Dummy", "--",
        "--ui-maxfps=60", "--ui-logic", "--frozen-default-bindings",
        "--ui-auto-start=duel", "--ui-quit-frame=700",
        "--move-audit", "--power-audit",
    ]
    if spec["power"]:
        command.append("--power=1000")
    if with_shots:
        command += [f"--ui-shot-dir={shots.as_posix()}",
                    "--ui-shot-logic=" + ",".join(str(f) for f in spec["shots"])]
    command += [f"--ui-logic-key={step}" for step in spec["keys"]]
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


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    args = parser.parse_args()
    SCREENSHOTS.mkdir(parents=True, exist_ok=True)
    report = {"scenarios": {}}

    for name, spec in SCENARIOS.items():
        text, _ = run(args.godot, name, spec, with_shots=False)
        costs = len(re.findall(r"\[PowerAudit\].*delta=-1000", text))
        assert costs == spec["cost"], f"{name}: expected {spec['cost']} meter spends, got {costs}"
        gc_moves = set(re.findall(r"move=(TerryGuardCancel[A-Za-z0-9]*)", text))
        all_moves = set(re.findall(r"move=(Terry[A-Za-z0-9]+)", text))
        if spec["expect"] is None:
            assert not gc_moves, f"{name}: unexpected GC {gc_moves}"
        else:
            assert spec["expect"] in all_moves, f"{name}: missing {spec['expect']} in {all_moves}"
        if name.startswith("normal-"):
            assert not gc_moves, f"{name}: normal input used a GC move"
        if name == "gc-insufficient":
            assert "PowerStart]" in text and "p1=0" in text, f"{name}: power setup mismatch"
        # A shot run is separate: screenshot capture changes catch-up timing.
        shot_text, shots = run(args.godot, name + "-shots", spec, with_shots=True)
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
            "expectedMove": spec["expect"],
            "meterSpends": costs,
            "guardCancelMoves": sorted(gc_moves),
            "log": f"{OUT.name}/{name}/run.log",
            "logSha256": sha(OUT / name / "run.log"),
            "screenshotRun": f"{OUT.name}/{name}-shots/run.log",
            "screenshots": copied,
        }
        print(f"{name}: moves={sorted(gc_moves)} meterSpends={costs}")

    path = ROOT / "docs" / "mvp-d" / "d6_guard_cancel_vulkan.json"
    path.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(path)


if __name__ == "__main__":
    main()
