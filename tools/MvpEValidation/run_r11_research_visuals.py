"""Rerun existing signed Stage32/33 Vulkan gates with the locked current Debug DLLs."""
import argparse
import hashlib
import json
from pathlib import Path
import shlex
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--gate", choices=("stage32-strong", "stage32-weak", "stage33", "gpu-pixels"), action="append")
    options = parser.parse_args()
    directory = ROOT / ".godot/mono/temp/bin/Debug"
    locked = {name: hashlib.sha256((directory/name).read_bytes()).hexdigest() for name in ("NewKOF.dll", "NewKOF.BattleCore.dll")}
    commands = json.loads((ROOT / "tools/Stage32Validation/strong-vulkan-evidence.json").read_text(encoding="utf-8"))["commands"]
    jobs = []
    for name in ("strong", "weak"):
        args = shlex.split(commands[name])
        args[0] = sys.executable
        args[args.index("--godot")+1] = str(options.godot)
        args[args.index("--output")+1] = f"local-mugen/r11-{options.run_id}-stage32-{name}"
        jobs.append(("stage32-"+name, args))
    scenes = ("hit-100", "guard-100", "crouch-guard-100", "hit-150", "hit-160", "jump-120", "interrupt36k", "cancel205")
    jobs.append(("stage33", [sys.executable, "-I", "tools/Stage33Validation/mode2_wave_duel.py",
        "--godot", str(options.godot), "--profile-dir", "data/imported-characters/terry98-stage33-wave-r1",
        "--reference", "local-mugen/stage33-native-probe-r1", "--compare-plain", "--fixed-resolution", "320x180",
        "--output", f"local-mugen/r11-{options.run_id}-stage33", *[item for scene in scenes for item in ("--scene", scene)]]))
    jobs.append(("gpu-pixels", [str(options.godot), "--path", str(ROOT), "--rendering-method", "forward_plus",
         "--rendering-driver", "vulkan", "res://tests/fixtures/mugen/SpriteSmoke.tscn", "--", "--gpu-pixels"]))
    results = []
    for name, args in jobs:
        if options.gate and name not in options.gate:
            continue
        log = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists():
            raise FileExistsError(log)
        with log.open("wb") as stream:
            code = subprocess.run(args, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT).returncode
        assert locked == {name: hashlib.sha256((directory/name).read_bytes()).hexdigest() for name in locked}, "Debug DLL changed"
        text = log.read_text(encoding="utf-8-sig")
        if name == "gpu-pixels": assert "MUGEN_GPU_PIXELS_PASS" in text
        results.append({"gate": name, "exit_code": code, "arguments": args, "log_sha256": hashlib.sha256(log.read_bytes()).hexdigest()})
        (ROOT / f"docs/mvp-e/e5/r11/{options.run_id}-research-visuals.json").write_text(json.dumps({"build": locked, "results": results}, indent=2)+"\n", encoding="utf-8")
        print(name, code, flush=True)
        if code:
            raise RuntimeError(name)


if __name__ == "__main__":
    main()
