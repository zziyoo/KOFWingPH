"""Package wall scenarios driven by saved keys and the real Manual training menu."""
import argparse
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CASES = ("both-left", "both-right", "push-right", "run-right", "backdash-left",
         "ab-left", "jump-left", "normal-right", "throw-right", "wave-right",
         "geyser-right", "quick248-left")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bindings", type=Path, required=True)
    parser.add_argument("--run-id", default="wall-keys")
    parser.add_argument("--case", choices=CASES, action="append")
    options = parser.parse_args()
    bindings = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    for name in options.case or CASES:
        log = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists():
            raise FileExistsError(log)
        shots = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}/{name}"
        shots.mkdir(parents=True, exist_ok=True)
        events = []

        def edge(frame, action, down, seat=0):
            key = action if action in ("Escape", "Enter") else bindings[f"p{seat+1}"][action][0]
            events.append(f"--ui-key={frame}:{'down' if down else 'up'}:{key}")

        def hold(first, last, action, seat=0):
            edge(first, action, True, seat)
            edge(last, action, False, seat)

        def tap(frame, action):
            hold(frame, frame+1, action)

        for frame, action in ((700, "Escape"), (708, "Down"), (718, "Enter"), (730, "Left")):
            tap(frame, action)
        for index in range(6):
            tap(736+index*6, "Down")
        tap(778, "Enter")
        tap(792, "Escape")
        direction = "Left" if name.endswith("left") else "Right"
        if name == "run-right":
            hold(810, 812, "Right")
            hold(814, 1040, "Right")
        else:
            hold(810, 1040 if name == "push-right" else 1010, direction)
            if name not in ("push-right", "backdash-left", "ab-left", "jump-left", "quick248-left"):
                hold(810, 1010, direction, 1)
        if name == "backdash-left":
            hold(1100, 1102, "Left")
            hold(1104, 1106, "Left")
        elif name == "ab-left":
            hold(1100, 1104, "Left")
            hold(1100, 1104, "LightPunch")
            hold(1100, 1104, "LightKick")
        elif name == "jump-left":
            hold(1100, 1106, "Left")
            hold(1100, 1106, "Up")
        elif name in ("normal-right", "throw-right"):
            if name == "throw-right":
                hold(1100, 1104, "Right")
            hold(1100, 1104, "HeavyPunch")
        elif name == "wave-right":
            hold(1100, 1108, "Down")
            hold(1104, 1112, "Right")
            hold(1108, 1112, "LightPunch")
        elif name == "geyser-right":
            hold(1100, 1104, "Down")
            hold(1104, 1108, "Left")
            hold(1108, 1112, "Right")
            hold(1108, 1112, "LightPunch")
        elif name == "quick248-left":
            hold(1100, 1102, "Down")
            hold(1102, 1104, "Left")
            hold(1104, 1106, "Up")
        args = [str(ROOT / "build/windows-mvp-e/NewKOF.exe"), "--fixed-fps", "60",
                "--log-file", str(log), "--", "--ui-auto-start=training",
                f"--ui-shot-dir={shots}", "--ui-shot-frames=1020,1105,1120,1140,1180,1260",
                "--ui-quit-frame=1350", "--move-audit", "--camera-audit", "--sprite-frame-audit", *events]
        if name in ("wave-right", "geyser-right"):
            args.append("--ui-mode2")
        log.with_suffix(".args.json").write_text(json.dumps(args, indent=2)+"\n", encoding="utf-8")
        code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        print(name, code, flush=True)
        if code:
            raise RuntimeError(name)


if __name__ == "__main__":
    main()
