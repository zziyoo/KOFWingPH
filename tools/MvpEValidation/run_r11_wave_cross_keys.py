"""Wave versus the vulnerable end of an opponent's AB cross-through, via saved keys."""
import argparse
import hashlib
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bindings", type=Path, required=True)
    parser.add_argument("--run-id", required=True)
    options = parser.parse_args()
    bindings = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    pck_sha = hashlib.sha256((ROOT / "build/windows-mvp-e/NewKOF.pck").read_bytes()).hexdigest()
    for actor in (0, 1):
        name = f"p{actor+1}"
        log = ROOT / f"local-mugen/r11-wave-cross-{options.run_id}-{name}.log"
        if log.exists():
            raise FileExistsError(log)
        shots = ROOT / f"docs/mvp-e/e5/r11/wave-cross/{options.run_id}-{name}"
        shots.mkdir(parents=True, exist_ok=True)
        events = []

        def hold(first, last, action, seat):
            key = action if action in ("Escape", "Enter") else bindings[f"p{seat+1}"][action][0]
            events.extend((f"--ui-key={first}:down:{key}", f"--ui-key={last}:up:{key}"))

        for frame, action in ((700, "Escape"), (708, "Down"), (718, "Enter"), (730, "Left"), (792, "Escape")):
            hold(frame, frame+1, action, 0)
        target = 1-actor
        hold(993, 997, "Right" if target == 0 else "Left", target)
        hold(993, 997, "LightPunch", target)
        hold(993, 997, "LightKick", target)
        hold(1000, 1008, "Down", actor)
        hold(1004, 1012, "Right" if actor == 0 else "Left", actor)
        hold(1008, 1012, "LightPunch", actor)
        args = [str(ROOT / "build/windows-mvp-e/NewKOF.exe"), "--fixed-fps", "60",
                "--log-file", str(log), "--", "--ui-auto-start=training",
                f"--ui-shot-dir={shots}", "--ui-shot-frames=990,1015,1023,1028,1040,1100",
                "--ui-quit-frame=1200", "--move-audit", "--sprite-frame-audit", *events]
        if actor == 0:
            args.append("--ui-mode2")
        log.with_suffix(".args.json").write_text(json.dumps({"package_pck_sha256": pck_sha,
            "actor": actor, "target": target, "arguments": args}, indent=2)+"\n", encoding="utf-8")
        code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        print(options.run_id, name, code, flush=True)
        if code:
            raise RuntimeError(name)


if __name__ == "__main__":
    main()
