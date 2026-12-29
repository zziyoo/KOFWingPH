"""Fill every recording slot by single-stepping the exported game, with both palette seats active."""
import argparse
import json
import os
from pathlib import Path
import subprocess
from palette_menu import COLORS, ROOT, fixture


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--exe", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--third-heights", action="store_true",
                        help="Exercise the MIT stage, warm hit effect and a real wave alongside the eight clips")
    args = parser.parse_args()
    exe, out = args.exe.resolve(), args.out.resolve()
    out.mkdir(parents=True)
    for entry in json.loads((ROOT / "data/roster.json").read_bytes())["characters"]:
        if not entry.get("hidden"):
            fixture(out / "Godot/app_userdata/NewKOF", entry, COLORS)
    # Allow extra time to traverse the carousel and launch the attack before F3.
    delay = 90 if args.third_heights else 0
    start = 360 + delay
    keys = [(96, "P"), (98, "L"), (341 + delay, "F3"), (347 + delay, "F2")]
    tick = start + 5
    points = []

    def tap(*names):
        nonlocal tick
        for key in names:
            keys.append((tick, key))
            tick += 4

    def checkpoint():
        nonlocal tick
        t = (tick + 29) // 30 * 30
        tick = t + 5
        return t

    for i in range(8):
        tap("F7", *(["F10"] * (i + 1)), "F7")
        points.append(checkpoint())
        tap("Escape", "Down", "Enter", "Tab")
        if i < 7:
            tap("Right", "Tab", "Escape", "Escape")
    filled = checkpoint()
    revisit = []
    for _ in range(8):
        tap("Right")
        revisit.append(checkpoint())
    tap("Tab", "Escape", "Escape", "F9", *(["F10"] * 9))
    repeat = checkpoint()
    tap("F3")
    live = checkpoint() + 30
    cmd = [exe, "--minimized", "--fixed-fps", "60", "--disable-vsync", "--audio-driver", "Dummy",
           "--log-file", out / "godot.log", "--", "--ui-flow-audit", "--ui-auto-start=training",
           "--ui-palette-audit", "--frozen-default-bindings", "--training-step-audit",
           f"--ui-shot-dir={out}", f"--ui-shot-frames={filled},{repeat},{live}",
           f"--ui-quit-frame={live+10}", "--ui-initial-window=1280x720"]
    if args.third_heights:
        preset = ROOT / "tests/CombatVisuals/ember.json"
        cmd += ["--ui-auto-stage=stage3d-third-heights", f"--combat-visuals={preset}", "--combat-visual-audit"]
        for edge in ("10:down:S", "13:down:D", "16:up:S", "17:down:J", "21:up:D", "21:up:J"):
            cmd.append(f"--ui-logic-key={edge}")
    for f, key in keys:
        cmd.extend([f"--ui-key={f}:down:{key}", f"--ui-key={f+1}:up:{key}"])
    env = dict(os.environ, APPDATA=str(out), LOCALAPPDATA=str(out))
    with (out / "console.log").open("wb") as log:
        subprocess.run(cmd, cwd=exe.parent, env=env, stdout=log, stderr=subprocess.STDOUT, check=True, timeout=240)
    text = (out / "godot.log").read_text(encoding="utf-8-sig")
    assert "ERROR:" not in text
    for player, slot in [(1, 2), (2, 8)]:
        assert any(s.startswith(f"[Palette] P{player} member=0 ") and s.endswith(f"slot={slot}") for s in text.splitlines())
    flow = {s["render"]: s for s in (json.loads(l[12:]) for l in text.splitlines() if l.startswith("[FlowAudit] "))}
    if args.third_heights:
        assert "[Stage3D] id=stage3d-third-heights " in text and "using 2D fallback" not in text
        assert "events=ProjectileHit" in text and "move=TerryPowerWave1020 age=0 " in text
    first = flow[start]["logic"]
    for i, (t, again) in enumerate(zip(points, revisit), 1):
        assert flow[t]["framePaused"] and flow[t]["debugBoxes"] and not flow[t]["recording"]
        assert flow[t]["slot"] == flow[again]["slot"] == i - 1, (t, again)
        assert flow[t]["recordFrames"] == flow[again]["recordFrames"] == i
        assert flow[t]["logic"] == flow[t]["meterFrame"] + 1 == first + i * (i + 1) // 2
        assert flow[again]["logic"] == flow[filled]["logic"] == first + 36
    assert text.count("single=True input=") == 45
    assert flow[repeat]["framePaused"] and flow[repeat]["logic"] == first + 45
    assert flow[repeat]["loops"] == 1 and flow[repeat]["preview"] == 1
    assert not flow[live]["framePaused"] and flow[live]["logic"] > flow[repeat]["logic"]
    summary = {t: {k: flow[t][k] for k in ("logic", "meterFrame", "framePaused", "slot", "recordFrames", "loops",
                                           "preview", "debugBoxes")} for t in [start, *points, filled, *revisit, repeat, live]}
    (out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf8")
    print("Eight clips verified twice, 45 real steps and live resumption passed.")


if __name__ == "__main__":
    main()
