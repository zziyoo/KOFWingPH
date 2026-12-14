"""One-shot exported-package P2 fixtures through real menus and the user's P2 keys."""
import argparse
import hashlib
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CASES = (
    ("a", "LightPunch", False, False, False, False),
    ("c", "HeavyPunch", False, False, False, False),
    ("c-overlap-delay", "HeavyPunch", False, True, False, False),
    ("missing-down", "LightPunch", False, False, True, False),
    ("a-guard", "LightPunch", False, False, False, True),
    ("max-single-a", "LightPunch", True, False, False, False),
    ("max-single-c", "HeavyPunch", True, False, False, False),
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bindings", type=Path, required=True)
    parser.add_argument("--run-id", default="mirror")
    options = parser.parse_args()
    bindings = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    for name, button, maximum, overlap, missing_down, guard in CASES:
        log = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists():
            raise FileExistsError(log)
        shots = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}-keys/{name}"
        shots.mkdir(parents=True, exist_ok=True)
        events = []

        def edge(frame, action, down, seat=0):
            key = action if action in ("Escape", "Enter") else bindings[f"p{seat+1}"][action][0]
            events.append(f"--ui-key={frame}:{'down' if down else 'up'}:{key}")

        def tap(frame, action):
            edge(frame, action, True)
            edge(frame+1, action, False)

        tap(700, "Escape")
        tap(708, "Down")
        tap(718, "Enter")
        tap(730, "Left")  # Stand -> Manual, so P2 reads the saved human bindings.
        for index in range(6):
            tap(736+index*6, "Down")
        tap(778, "Enter")
        tap(792, "Escape")
        if guard:
            for action in ("Left", "Down"):
                edge(870, action, True)
                edge(1190, action, False)
        if maximum:
            for action in ("LightPunch", "LightKick", "HeavyPunch"):
                edge(805, action, True, 1)
                edge(811, action, False, 1)
        if not missing_down:
            edge(900, "Down", True, 1)
            edge(904, "Down", False, 1)
        # P2 faces left: world Right is relative4 and world Left is relative6.
        edge(904, "Right", True, 1)
        edge(908, "Left", True, 1)
        edge(910 if overlap else 908, "Right", False, 1)
        edge(910 if overlap else 912, "Left", False, 1)
        edge(914 if overlap else 908, button, True, 1)
        edge(918 if overlap else 912, button, False, 1)
        args = [str(ROOT / "build/windows-mvp-e/NewKOF.exe"), "--fixed-fps", "60",
                "--log-file", str(log), "--", "--ui-auto-start=training",
                f"--ui-shot-dir={shots}", "--ui-shot-frames=890,920,960,1020,1100,1200",
                "--ui-quit-frame=1300", "--move-audit", "--audio-audit", "--sprite-frame-audit", *events]
        log.with_suffix(".args.json").write_text(json.dumps({"pck_sha256": hashlib.sha256(
            (ROOT/"build/windows-mvp-e/NewKOF.pck").read_bytes()).hexdigest(), "arguments": args}, indent=2)+"\n", encoding="utf-8")
        code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        print(name, code, flush=True)
        if code:
            raise RuntimeError(name)


if __name__ == "__main__":
    main()
