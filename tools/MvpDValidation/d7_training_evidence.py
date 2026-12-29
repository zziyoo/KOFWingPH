"""D7 training-feature Vulkan evidence with real physical inputs.

Covers both-side power setting, infinite power, restore/reset, throw practice,
tech practice (P1's own bindings) and guard-cancel practice. Menu navigation uses
render-frame keys because pause stops the logic frame; gameplay inputs are sent by
render frame here too, since the logic frame restarts after each scenario reset.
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
OUT = ROOT / "build" / "mvp-d7"
SCREENSHOTS = ROOT / "docs" / "mvp-d" / "screenshots" / "training"

OPEN_MENU = ["370:down:Escape", "371:up:Escape", "380:down:Down", "381:up:Down",
             "390:down:Enter", "391:up:Enter"]


def downs(start: int, count: int) -> list[str]:
    keys = []
    for i in range(count):
        frame = start + i * 4
        keys += [f"{frame}:down:Down", f"{frame + 1}:up:Down"]
    return keys


# Visual row offsets in the grouped settings. Validate IDs as well as battle state below.
POWER_P1, INFINITE, RESTORE, RESET, SCENARIO = 6, 8, 9, 10, 11

SCENARIOS = {
    "power": {
        "keys": OPEN_MENU + downs(400, POWER_P1) + [
            "430:down:Right", "431:up:Right",
            "440:down:Down", "441:up:Down",
            "450:down:Right", "451:up:Right",
            "470:down:Escape", "471:up:Escape", "480:down:Escape", "481:up:Escape",
        ],
        "quit": 620,
        "shots": [180, 220],
    },
    "infinite": {
        "keys": OPEN_MENU + downs(400, INFINITE) + [
            "450:down:Right", "451:up:Right",
            "470:down:Escape", "471:up:Escape", "480:down:Escape", "481:up:Escape",
        ],
        "quit": 620,
        "shots": [90, 150],
    },
    "restore": {
        "keys": OPEN_MENU + downs(400, RESTORE) + [
            "460:down:Enter", "461:up:Enter",
            "480:down:Escape", "481:up:Escape", "490:down:Escape", "491:up:Escape",
        ],
        "quit": 640,
        "shots": [90, 120],
    },
    "reset": {
        "keys": OPEN_MENU + downs(400, POWER_P1) + [
            "430:down:Right", "431:up:Right",
            "440:down:Down", "441:up:Down",
            "450:down:Right", "451:up:Right",
            "470:down:Escape", "471:up:Escape", "480:down:Escape", "481:up:Escape",
            "650:down:Escape", "651:up:Escape",
            "660:down:Down", "661:up:Down",
            "670:down:Enter", "671:up:Enter",
        ] + downs(680, RESET) + [
            "750:down:Enter", "751:up:Enter",
            "770:down:Escape", "771:up:Escape", "780:down:Escape", "781:up:Escape",
        ],
        "quit": 980,
        "shots": [120, 210],
    },
    "throw": {
        "keys": OPEN_MENU + downs(400, SCENARIO) + [
            "480:down:Right", "481:up:Right",
            "490:down:Enter", "491:up:Enter",
        ],
        "logicKeys": ["100:down:D", "100:down:K", "103:up:K", "110:up:D"],
        "quit": 780,
        "shots": [133, 150],
        "audits": ["--training-audit", "--throw-audit"],
    },
    "tech": {
        "keys": OPEN_MENU + downs(400, SCENARIO) + [
            "480:down:Right", "481:up:Right",
            "500:down:Right", "501:up:Right",
            "520:down:Enter", "521:up:Enter",
        ],
        "logicKeys": ["30:down:D", "30:down:K", "31:up:K", "32:down:K", "33:up:K",
                        "34:down:K", "35:up:K", "36:down:K", "37:up:K", "38:down:K",
                        "39:up:K", "41:up:K", "41:up:D"],
        "quit": 800,
        "shots": [45, 90],
        "shotFrames": [600, 700],
        "audits": ["--training-audit", "--throw-audit"],
        "fps": 30,
    },
    "guard-cancel": {
        "keys": OPEN_MENU + downs(400, SCENARIO) + [
            "480:down:Right", "481:up:Right",
            "500:down:Right", "501:up:Right",
            "520:down:Right", "521:up:Right",
            "540:down:Enter", "541:up:Enter",
        ],
        "logicKeys": ["24:down:A", "55:down:O", "58:up:O"],
        "quit": 820,
        "shots": [120, 150],
        "shotFrames": [680, 690, 700],
        "audits": ["--training-audit", "--move-audit", "--power-audit"],
    },
}


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run(godot: Path, name: str, spec: dict, with_shots: bool) -> tuple[str, Path]:
    folder = OUT / ("%s-shots" % name if with_shots else name)
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    shots = folder / "shots"
    command = [
        str(godot), "--path", str(ROOT), "--rendering-method", "forward_plus",
        "--rendering-driver", "vulkan", "--audio-driver", "Dummy", "--",
        "--ui-maxfps=%d" % spec.get("fps", 60), "--ui-logic", "--frozen-default-bindings",
        "--ui-auto-start=training", f"--ui-quit-frame={spec['quit']}",
    ] + spec.get("audits", ["--training-audit"])
    if with_shots:
        command += [f"--ui-shot-dir={shots.as_posix()}"]
        if "shotFrames" in spec:
            command += ["--ui-shot-frames=" + ",".join(str(f) for f in spec["shotFrames"])]
        else:
            command += ["--ui-shot-logic=" + ",".join(str(f) for f in spec["shots"])]
    command += [f"--ui-key={step}" for step in spec["keys"]]
    command += [f"--ui-logic-key={step}" for step in spec.get("logicKeys", [])]
    log = folder / "run.log"
    with log.open("wb") as stream:
        result = subprocess.run(command, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT,
                                timeout=300)
    text = log.read_bytes().decode("utf-8", errors="replace")
    if result.returncode != 0:
        raise RuntimeError(f"{name}: Godot exit {result.returncode}; {log}")
    for line in text.splitlines():
        if line.startswith(("ERROR:", "SCRIPT ERROR:")):
            raise RuntimeError(f"{name}: {line}")
    return text, shots


def audits(text: str) -> list[dict]:
    rows = []
    for line in text.splitlines():
        if not line.startswith("[TrainingAudit]"):
            continue
        row = {}
        for key, value in re.findall(r"(\w+)=(\S+)", line):
            row[key] = value
        rows.append(row)
    return rows


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    args = parser.parse_args()
    SCREENSHOTS.mkdir(parents=True, exist_ok=True)
    report = {"scenarios": {}, "screenshots": {}}

    def record(name: str, text: str, checks: dict) -> None:
        report["scenarios"][name] = {
            "checks": checks,
            "log": f"{OUT.name}/{name}/run.log",
            "logSha256": sha(OUT / name / "run.log"),
        }
        print(f"{name}: {checks}")

    text, _ = run(args.godot, "power", SCENARIOS["power"], with_shots=False)
    assert re.search(r"\[MvpTraining\] menu .*power=\(500,0\).*setting=PowerP1", text)
    assert re.search(r"\[MvpTraining\] menu .*power=\(500,500\).*setting=PowerP2", text)
    tail = audits(text)[-1]
    assert tail["p1power"] == "500" and tail["p2power"] == "500", tail
    record("power", text, {"menu": [POWER_P1, POWER_P1 + 1], "p1power": 500, "p2power": 500})

    text, _ = run(args.godot, "infinite", SCENARIOS["infinite"], with_shots=False)
    assert re.search(r"\[MvpTraining\] menu .*infinite=True.*setting=InfinitePower", text)
    rows = audits(text)
    assert any(row["infinite"] == "True" and row["p1power"] == "3000" and
               row["p2power"] == "3000" for row in rows), rows[-3:]
    record("infinite", text, {"infinite": True, "p1power": 3000, "p2power": 3000})

    text, _ = run(args.godot, "restore", SCENARIOS["restore"], with_shots=False)
    assert "[MvpTraining] restore-power" in text
    rows = audits(text)
    assert any(row["p1power"] == "3000" and row["p2power"] == "3000" for row in rows), rows[-3:]
    record("restore", text, {"restore": 3000})

    text, _ = run(args.godot, "reset", SCENARIOS["reset"], with_shots=False)
    assert "[MvpTraining] reset-power" in text
    rows = audits(text)
    assert any(row["p1power"] == "500" and row["p2power"] == "500" for row in rows), rows[-3:]
    assert rows[-1]["p1power"] == "0" and rows[-1]["p2power"] == "0", rows[-1]
    record("reset", text, {"before": 500, "after": 0})

    text, _ = run(args.godot, "throw", SCENARIOS["throw"], with_shots=False)
    assert "scenario=1 stance=Stand spot=3" in text
    assert re.search(r"ThrowAudit.*logic=\d+ event=ThrowHit source=0 target=1 "
                     r"move=TerryHeavyPunchThrow800", text), "throw practice never landed"
    assert re.search(r"ThrowAudit.*event=ThrowDamage source=0 target=1 .*amount=148", text), \
        "throw practice damage missing"
    record("throw", text, {"scenario": 1, "move": "TerryHeavyPunchThrow800", "damage": 148})

    text, _ = run(args.godot, "tech", SCENARIOS["tech"], with_shots=False)
    assert "scenario=2 stance=Throw spot=3" in text
    assert re.search(r"ThrowAudit.*event=ThrowTech source=0 target=1 "
                     r"move=TerryHeavyPunchThrow800", text), "tech practice never teched"
    assert not re.search(r"ThrowAudit.*event=ThrowDamage .*move=TerryHeavyPunchThrow800", text)
    record("tech", text, {"scenario": 2, "tech": "TerryHeavyPunchThrow800"})

    text, _ = run(args.godot, "guard-cancel", SCENARIOS["guard-cancel"], with_shots=False)
    assert "scenario=3 stance=Rush spot=4" in text
    assert "move=TerryGuardCancelBack710" in text, "guard cancel never fired"
    spends = re.findall(r"PowerAudit.*delta=-1000", text)
    assert len(spends) == 1, f"expected one -1000 spend, got {len(spends)}"
    record("guard-cancel", text, {"scenario": 3, "move": "TerryGuardCancelBack710",
                                  "meterSpends": 1})

    for name, spec in SCENARIOS.items():
        _, shots = run(args.godot, name, spec, with_shots=True)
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
        report["screenshots"][name] = {
            "run": f"{OUT.name}/{name}-shots/run.log",
            "files": copied,
        }

    path = ROOT / "docs" / "mvp-d" / "d7_training_vulkan.json"
    path.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(path)


if __name__ == "__main__":
    main()
