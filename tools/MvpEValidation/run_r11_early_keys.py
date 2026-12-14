"""One-shot real-key fixtures for the supported player motions' attack aggregation."""
import argparse
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bindings", type=Path, required=True)
    parser.add_argument("--run-id", default="early")
    parser.add_argument("--case", action="append")
    options = parser.parse_args()
    bindings = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    cases = [(mode, seat, motion, 1) for mode in ("default", "mode2") for seat in (0, 1)
             for motion in (("236A", "623A", "623C") if mode == "default" else ("236A",))]
    cases += [("default", 0, motion, 3) for motion in ("236A", "623C")]
    manifest = []
    for mode, seat, motion, early in cases:
        name = f"{mode}-p{seat+1}-{motion}-early{early}"
        if options.case and name not in options.case:
            continue
        log = ROOT / f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists():
            raise FileExistsError(log)
        shots = ROOT / f"docs/mvp-e/e5/r11/{options.run_id}-keys/{name}"
        shots.mkdir(parents=True, exist_ok=True)
        events = []

        def edge(frame, action, down, player=seat):
            key = action if action in ("Escape", "Enter") else bindings[f"p{player+1}"][action][0]
            events.append(f"--ui-key={frame}:{'down' if down else 'up'}:{key}")

        def hold(first, last, action, player=seat):
            edge(first, action, True, player)
            edge(last, action, False, player)

        p2_default = mode == "default" and seat == 1
        if p2_default:
            hold(45, 46, "Left", 1)  # PvP character selection: P2 mode2 -> default.
        else:
            for frame, action in ((700, "Escape"), (708, "Down"), (718, "Enter")):
                hold(frame, frame+1, action, 0)
            if seat == 1:
                hold(730, 731, "Left", 0)
            hold(792, 793, "Escape", 0)
        forward = "Right" if seat == 0 else "Left"
        if motion == "236A":
            hold(900, 904, "Down")
            hold(902, 908, forward)
        else:
            hold(900, 902, forward)
            hold(902, 908, "Down")
            hold(904, 908, forward)
        hold(904-early, 908, "HeavyPunch" if motion == "623C" else "LightPunch")
        args = [str(ROOT / "build/windows-mvp-e/NewKOF.exe"), "--fixed-fps", "60",
                "--log-file", str(log), "--", f"--ui-auto-start={'pvp' if p2_default else 'training'}",
                f"--ui-shot-dir={shots}", "--ui-shot-frames=905,915,940,980,1060",
                "--ui-quit-frame=1200", "--move-audit", "--sprite-frame-audit", *events]
        # Auto training pairs default/mode2; reverse the selection when required by the actor seat.
        if mode == "mode2" and seat == 0:
            args.append("--ui-mode2")
        log.with_suffix(".args.json").write_text(json.dumps(args, indent=2)+"\n", encoding="utf-8")
        code = subprocess.run(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        print(name, code, flush=True)
        if code:
            raise RuntimeError(name)
        manifest.append({"name": name, "mode": mode, "seat": seat, "motion": motion, "early": early})
    (ROOT / f"docs/mvp-e/e5/r11/{options.run_id}-key-cases.json").write_text(json.dumps(manifest, indent=2)+"\n", encoding="utf-8")


if __name__ == "__main__":
    main()
