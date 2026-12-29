"""Play the three default Terry lessons in Godot and check the empty RB2 listing."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def key(frame, name, duration=1):
    return [f"--ui-key={frame}:down:{name}", f"--ui-key={frame + duration}:up:{name}"]


def wave(frame):
    return key(frame, "S", 6) + key(frame + 3, "D", 6) + key(frame + 6, "J", 3)


def run(godot, output, vulkan, empty):
    folder = output / ("empty" if empty else "practice")
    folder.mkdir(parents=True, exist_ok=False)
    env = dict(os.environ, APPDATA=str(folder / "user"), LOCALAPPDATA=str(folder / "local"))
    controls = key(405, "Escape") + key(415, "Down") + key(425, "Enter") + key(438, "F4")
    if empty:
        controls += ["--ui-rb2-p1"] + key(464, "Enter") + key(475, "F4") + key(490, "Right")
        controls += key(528, "Escape") + key(548, "Escape") + key(568, "Escape")
        captures, end = [450, 510, 540], 625
    else:
        # Wrong button, retry and hit. Run the wave by keyboard and the trial first
        # with playback, then with a dropped combo and a genuine two-move cancel.
        controls += key(462, "Enter") + key(475, "U") + key(505, "F5") + key(522, "J")
        controls += key(552, "Escape") + key(566, "Right") + key(600, "Enter") + wave(622)
        controls += key(680, "Escape") + ["--ui-mouse=693:Left:941:203"] + key(740, "F4")
        controls += key(777, "F3") + key(794, "F10") + key(815, "F3")
        controls += key(875, "F5") + key(888, "K", 3)
        controls += ["--ui-mouse=965:Left:960:255"] + key(984, "K", 3) + wave(991)
        controls += key(1060, "Escape") + key(1085, "Escape") + key(1120, "Escape") + key(1150, "Escape")
        captures = [450, 495, 540, 583, 659, 720, 790, 855, 950, 1040, 1100]
        end = 1210

    renderer = ["--minimized", "--rendering-method", "forward_plus", "--rendering-driver", "vulkan"] if vulkan else ["--headless"]
    args = [str(godot), "--path", str(ROOT), *renderer, "--audio-driver", "Dummy",
            "--fixed-fps", "60", "--disable-vsync", "--log-file", str(folder / "godot.log"), "--",
            "--ui-auto-start=training", "--frozen-default-bindings", "--ui-flow-audit",
            "--ui-initial-window=1280x720", f"--ui-quit-frame={end}", *controls]
    if vulkan:
        args += [f"--ui-shot-dir={folder}", "--ui-shot-frames=" + ",".join(map(str, captures))]
    with (folder / "console.log").open("wb") as stream:
        subprocess.run(args, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT, timeout=180, check=True)
    log = (folder / "godot.log").read_text(encoding="utf-8-sig")
    errors = [s for s in log.splitlines() if s.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))]
    assert not errors, errors[:4]
    if vulkan:
        assert "Vulkan " in log and "Forward+" in log and len(list(folder.glob("ui-*.png"))) == len(captures)
    prefix = "[FlowAudit] "
    flow = {q["render"]: q for q in (json.loads(s[len(prefix):]) for s in log.splitlines() if s.startswith(prefix))}
    assert flow[450]["lessons"] and not flow[450]["lessonRunning"] and flow[450]["paused"]
    assert "[Lesson] back" in log
    if empty:
        assert "mode=RB2 count=0" in log and "[Lesson] begin" not in log
        assert flow[510]["lessons"] and not flow[510]["lessonRunning"] and flow[540]["trainingMenu"]
        assert not flow[600]["paused"]
        return {"empty": True}
    assert "mode=Default count=3" in log
    assert flow[780]["framePaused"] and flow[810]["framePaused"]
    assert flow[810]["logic"] == flow[780]["logic"] + 1
    assert flow[1110]["trainingMenu"] and flow[1140]["pauseVisible"] and not flow[1170]["paused"]
    steps = [dict(re.findall(r"(\w+)=([^ ]+)", line)) for line in log.splitlines() if line.startswith("[Lesson] step ")]
    results = [(q["id"], q["demo"], q["result"]) for q in steps if q["result"] != "Active"]
    assert results == [
        ("terry.closeA", "False", "WrongMove"), ("terry.closeA", "False", "Complete"),
        ("terry.wave", "False", "Complete"), ("terry.cancel", "True", "Complete"),
        ("terry.cancel", "False", "Dropped"), ("terry.cancel", "False", "Complete")
    ], results
    assert [q["bits"] for q in steps if q["id"] == "terry.wave"][:3] == ["2", "10", "24"]
    assert steps[-1]["move"] == "TerryPowerWave1000" and steps[-1]["combo"] == "2"
    return {"runs": results, "manualCombo": steps[-1], "singleStep": True}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--vulkan", action="store_true")
    options = parser.parse_args()
    out = options.out.resolve()
    summary = [run(options.godot.resolve(), out, options.vulkan, empty) for empty in (False, True)]
    (out / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    print(summary)
