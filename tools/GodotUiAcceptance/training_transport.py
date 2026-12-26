"""Verify that manual steps, recordings and the frame meter share a single combat clock."""
import argparse
import json
import os
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    out = args.out.resolve()
    out.mkdir(exist_ok=True, parents=True)
    keys = [(340, "F6"), (355, "J", 3), (424, "F7"), (435, "I", 3), (454, "F3"),
            (505, "F10"), (518, "F10"), (528, "F10"), (551, "F7"), (559, "F9"),
            (580, "F10"), (590, "F10"), (605, "F10"), (638, "F3"), (698, "F3"),
            (715, "Escape"), (730, "Down"), (745, "Enter"), (770, "Tab"),
            (833, "Up"), (841, "Up"), (852, "Right"), (862, "Up"), (870, "Right"),
            (906, "Escape"), (916, "Escape"), (926, "Escape"), (957, "F5"), (988, "F5"), (1008, "F3")]
    shots = [365, 414, 480, 545, 633, 693, 781, 800, 889, 945, 981, 1035]
    cmd = [args.godot.resolve(), "--path", ROOT, "--audio-driver", "Dummy", "--disable-vsync",
           "--fixed-fps", "60", "--log-file", out / "godot.log", "--minimized", "--", "--frozen-default-bindings",
           "--ui-auto-start=training", "--ui-flow-audit", "--ui-initial-window=1280x720", "--ui-quit-frame=1050",
           "--training-spot=3", "--training-step-audit", "--ui-mouse=790:Left:618:132", "--ui-mouse=815:Left:560:132",
           f"--ui-shot-dir={out}", "--ui-shot-frames=" + ",".join(map(str, shots))]
    for f, key, *duration in keys:
        cmd.extend([f"--ui-key={f}:down:{key}", f"--ui-key={f + (duration or [1])[0]}:up:{key}"])
    env = dict(os.environ, **{k: str(out / k) for k in ("APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME")})
    result = subprocess.run(cmd, cwd=ROOT, env=env, timeout=150, stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)
    text = (out / "godot.log").read_text(encoding="utf-8-sig")
    errors = [x for x in text.splitlines() if x.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))]
    assert result.returncode == 0 and not errors, (result.returncode, errors[:4])
    s = {r["render"]: r for r in (json.loads(l[12:]) for l in text.splitlines() if l.startswith("[FlowAudit] "))}
    assert s[420]["meterAdv"] == 4
    for t in range(480, 631, 30):
        assert s[t]["framePaused"] and s[t]["meterFrame"] + 1 == s[t]["logic"]
    assert text.count("single=True input=") == 6
    assert s[480]["recording"] and s[540]["recording"]
    assert s[540]["logic"] - s[480]["logic"] == s[540]["recordFrames"] - s[480]["recordFrames"] == 3
    assert s[570]["playing"] and s[570]["logic"] == s[540]["logic"] and s[570]["preview"] == 0
    assert s[630]["logic"] - s[570]["logic"] == s[630]["preview"] == 3
    assert not s[690]["framePaused"] and s[690]["loops"] == 1 and s[690]["meterAdv"] == -5
    assert s[780]["trainingTools"] and s[780]["slot"] == 0 and s[810]["slot"] == 1
    assert s[810]["recordFrames"] == 0 and s[840]["slot"] == 0 and s[840]["recordFrames"] == s[540]["recordFrames"]
    assert s[930]["meterTop"] and s[930]["meterScale"] == 2 and s[930]["meter"]
    assert not s[960]["meter"] and s[990]["meter"] and s[990]["logic"] == s[720]["logic"]
    assert s[1020]["logic"] > s[990]["logic"] and not s[1020]["framePaused"]
    assert all(list(out.glob(f"ui-{n:05}-state-*.png")) for n in shots)
    summary = {t: {k: s[t][k] for k in ("logic", "framePaused", "recordFrames", "preview", "loops", "slot",
                                         "meter", "meterAdv", "meterFrame", "meterScale", "meterTop")}
               for t in range(420, 1021, 30)}
    (out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf8")
    print("Six paused commits, looping, slot clicks, frame advantage, zoom, placement and visibility passed.")


if __name__ == "__main__":
    main()
