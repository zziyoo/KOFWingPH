"""Native-sized Vulkan package captures, including resizing during the same battle."""
import json
import argparse
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", default="viewport-native")
    options = parser.parse_args()
    cases = [(str(w)+"x"+str(h), w, h, []) for w, h in
             ((960, 540), (1280, 720), (1600, 900), (1920, 1080))]
    cases.append(("resize", 1280, 720, ["--ui-window-size=900:960:540",
                  "--ui-window-size=960:1600:900", "--ui-window-size=1020:1920:1080",
                  "--ui-window-size=1080:1280:720"]))
    for name, width, height, changes in cases:
        log = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists():
            raise FileExistsError(log)
        shots = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}/{name}"
        shots.mkdir(parents=True, exist_ok=True)
        args = [str(ROOT / "build/windows-mvp-e/NewKOF.exe"), "--resolution", f"{width}x{height}",
                "--fixed-fps", "60", "--log-file", str(log), "--", "--ui-auto-start=pvp",
                f"--ui-initial-window={width}x{height}",
                "--ui-auto-stage=interactive-training", "--ui-all-stage-fixtures", "--ui-e5=walls",
                f"--ui-shot-dir={shots}", "--ui-shot-frames=890,930,990,1050,1110",
                "--ui-quit-frame=1350", "--move-audit", "--camera-audit", *changes]
        log.with_suffix(".args.json").write_text(json.dumps(args, indent=2)+"\n", encoding="utf-8")
        code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        print(name, code, flush=True)
        if code:
            raise RuntimeError(name)


if __name__ == "__main__":
    main()
