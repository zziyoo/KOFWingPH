"""One-shot package fixtures through saved physical key bindings and real training menus.

No state injection, retries, key remapping or direct move starts.
"""
import argparse
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CASES = ("buster-c-hit", "buster-c-whiff", "buster-c-guard", "buster-c-near",
         "mode2-geyser-a-crouch", "mode2-geyser-c-air", "mode2-geyser-a-guard",
         "mode2-geyser-c-overlap-delay", "mode2-geyser-missing-down",
         "buster-c-crouch-guard", "mode2-geyser-a-crouch-guard")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--case", choices=CASES, action="append")
    parser.add_argument("--bindings", type=Path, required=True)
    parser.add_argument("--run-id", default="raw", choices=("raw", "raw-fixed"))
    options = parser.parse_args()
    keys = json.loads(options.bindings.read_text(encoding="utf-8-sig"))["p1"]
    startup = subprocess.STARTUPINFO()
    startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    startup.wShowWindow = 0
    for name in options.case or CASES:
        folder = ROOT / "docs/mvp-e/e5/r11" / (options.run_id+"-keys") / name
        folder.mkdir(parents=True, exist_ok=True)
        log = ROOT / "local-mugen" / f"r11-{options.run_id}-{name}.log"
        if log.exists():
            raise FileExistsError(f"Refusing to overwrite a previous attempt: {log}")
        events = []
        def event(frame, action, down):
            key = action if action in ("Escape", "Enter") else keys[action][0]
            events.append(f"--ui-key={frame}:{'down' if down else 'up'}:{key}")
        def tap(frame, action):
            event(frame, action, True)
            event(frame+1, action, False)
        if name.endswith("whiff"):
            event(500, "Left", True)
            event(675, "Left", False)
        if name.endswith("near"):
            event(600, "Right", True)
            event(627, "Right", False)
        tap(700, "Escape")
        tap(708, "Down")
        tap(718, "Enter")
        if name.endswith("crouch") or name.endswith("air") or name.endswith("crouch-guard"):
            tap(730, "Right")
        if name.endswith("air"):
            tap(732, "Right")
        for i in range(6):
            tap(736+i*6, "Down")
        if name.endswith("guard"):
            tap(738, "Right")
        tap(778, "Enter")
        tap(792, "Escape")
        if name.startswith("buster"):
            event(820, "Down", True)
            event(824, "Right", True)
            event(828, "Down", False)
            event(832, "Right", False)
            event(832, "Down", True)
            event(836, "Right", True)
            event(840, "Down", False)
            event(840, "HeavyPunch", True)
            event(844, "Right", False)
            event(844, "HeavyPunch", False)
        else:
            if not name.endswith("missing-down"):
                event(820, "Down", True)
                event(824, "Down", False)
            event(824, "Left", True)
            event(828, "Right", True)
            delayed = name.endswith("overlap-delay")
            event(830 if delayed else 828, "Left", False)
            button = "LightPunch" if "-a-" in name else "HeavyPunch"
            if delayed:
                event(830, "Right", False)
                tap(834, button)
            else:
                event(828, button, True)
                event(832, button, False)
                event(832, "Right", False)
        args = [str(ROOT / "build/windows-mvp-e/NewKOF.exe"), "--disable-vsync", "--fixed-fps", "60",
                "--log-file", str(log), "--", "--ui-auto-start=training", f"--ui-shot-dir={folder}",
                "--ui-quit-frame=1250", "--ui-shot-frames=800,845,880,920,960,1000,1080,1160",
                "--move-audit", "--audio-audit", "--sprite-frame-audit", *events]
        if name.startswith("mode2"):
            args.append("--ui-mode2")
        log.with_suffix(".args.json").write_text(json.dumps(args, indent=2)+"\n", encoding="utf-8")
        result = subprocess.run(args, startupinfo=startup)
        print(name, "exit", result.returncode, flush=True)
        if result.returncode:
            raise RuntimeError(name)


if __name__ == "__main__":
    main()
