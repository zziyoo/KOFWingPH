"""Drive all 22 training options in a built and imported Godot source project."""

import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
IDS = """Stance Guard AiDifficulty AiTactic HealthRegen PowerRegen PowerP1 PowerP2
         InfinitePower RestorePower ResetPower Scenario ResetPosition Data Hitboxes GuardThreat
         Record PlayOnce PlayLoop RecordDirection ClearRecording Back""".split()
LABELS = """stance guard aiDifficulty aiTactic regen powerRegen powerP1 powerP2
            infinitePower restorePower resetPower scenario resetPos data hitbox guardThreat
            record playOnce playLoop recordDir clearRecord backPause""".split()


def inputs():
    """UiCapture injects real key edges. Sample after dispatch, on the 30-frame audit cadence."""
    frame, keys, points = 410, [], {}

    def sample(name, *actions, play=0):
        nonlocal frame
        for key in actions:
            keys.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + 1}:up:{key}"])
            frame += 5
        points[name] = (frame + play + 29) // 30 * 30
        frame = points[name] + 5

    def menu(setting):
        return ["Escape", "Down", "Enter"] + ["Down"] * IDS.index(setting)

    resume = ["Escape", "Escape"]
    sample("top", *menu("Stance"))
    sample("wrap", "Up")
    sample("dummy", "Down", "Right", "Down", "Right", "Down", "Enter", "Down", "Enter")
    sample("recovery", "Down", "Right", "Down", "Enter")
    sample("meters", "Down", "Right", "Down", "Right", "Right")
    sample("pause", "Escape")
    sample("regenLive", "Escape", play=45)
    sample("infinite", *menu("PowerRegen"), "Left", "Down", "Down", "Down", "Right")
    sample("infiniteLive", *resume, play=45)
    sample("reset", *menu("InfinitePower"), "Left", "Down", "Down", "Enter")
    sample("resetLive", *resume, play=45)
    sample("restore", *menu("RestorePower"), "Enter")
    sample("restoreLive", *resume, play=45)
    sample("scenario", *menu("Scenario"), "Right")
    sample("throwLive", "Enter", play=45)
    sample("position", *menu("ResetPosition"), "Left")
    sample("positionLive", "Enter", play=45)
    sample("data", *menu("Data"), "Enter")
    sample("boxes", "Down", "Enter")
    sample("both", "Down", "Enter")
    sample("guardOnly", "Up", "Enter")
    sample("record", "Down", "Down", "Enter")
    sample("recordLive", *resume, play=65)
    sample("stop", *menu("Record"), "Enter")
    sample("once", "Down", "Enter")
    sample("onceLive", *resume, play=140)
    sample("world", *menu("RecordDirection"), "Right")
    sample("loop", "Up", "Enter")
    sample("loopLive", *resume, play=140)
    sample("stopLoop", *menu("PlayLoop"), "Enter")
    sample("relative", "Down", "Left")
    sample("clear", "Down", "Enter")
    sample("empty", "Up", "Up", "Up", "Enter")
    sample("back", "Down", "Down", "Down", "Down")
    sample("returned", "Enter")
    sample("resumed", "Escape", play=45)
    return keys + [f"--ui-quit-frame={frame + 20}"], points


def check(text, points):
    strings = json.loads((ROOT / "data/localization/zh_CN.json").read_text(encoding="utf-8-sig"))
    expected_labels = [strings["train." + label] for label in LABELS]
    states = [json.loads(line.removeprefix("[FlowAudit] ")) for line in text.splitlines()
              if line.startswith("[FlowAudit] ")]
    by_frame = {state["render"]: state for state in states}
    snapshots = {name: by_frame[frame] for name, frame in points.items()}
    offsets = set()
    for state in states:
        if not state["trainingMenu"]:
            continue
        assert state["paused"] and not state["pauseVisible"], state
        assert state["trainingIds"] == IDS, state
        assert [r.split(" · ", 1)[0] for r in state["trainingRows"]] == expected_labels, state
        first = state["trainingScroll"]
        assert first <= state["trainingIndex"] < first + 14, state
        offsets.add(first)
    assert offsets == set(range(len(IDS) - 14 + 1)), offsets

    def menu(point, selected, **values):
        state = snapshots[point]
        assert state["trainingMenu"] and state["trainingIndex"] == IDS.index(selected), (point, state)
        rows = dict(zip(state["trainingIds"], (r.split(" · ", 1)[1] for r in state["trainingRows"])))
        for setting, expected in values.items():
            assert rows[setting] == expected, (point, setting, rows[setting], expected)
        return rows

    menu("top", "Stance", Stance="站立", Guard="不防御", Data="开", Hitboxes="关")
    menu("wrap", "Back")
    menu("dummy", "AiTactic", Stance="下蹲", Guard="站立防御", AiDifficulty="困难", AiTactic="进攻")
    menu("recovery", "PowerRegen", HealthRegen="1/帧", PowerRegen="1/帧")
    menu("meters", "PowerP2", PowerP1="500", PowerP2="1000")
    menu("infinite", "InfinitePower", InfinitePower="开", PowerRegen="0/帧")
    menu("reset", "ResetPower", InfinitePower="关", PowerP1="0", PowerP2="0")
    menu("restore", "RestorePower", PowerP1="3000", PowerP2="3000")
    menu("scenario", "Scenario", Scenario="投技训练")
    menu("position", "ResetPosition", ResetPosition="右侧", Stance="站立", Guard="不防御")
    menu("data", "Data", Data="关", Hitboxes="关")
    menu("boxes", "Hitboxes", Data="关", Hitboxes="开", GuardThreat="关")
    menu("both", "GuardThreat", Hitboxes="开", GuardThreat="开")
    menu("guardOnly", "Hitboxes", Hitboxes="关", GuardThreat="开")
    for point, boxes, threats in [("top", False, False), ("boxes", True, False),
                                  ("both", True, True), ("guardOnly", False, True),
                                  ("recordLive", False, True)]:
        assert snapshots[point]["debugBoxes"] == boxes and snapshots[point]["guardThreatBoxes"] == threats, point
    menu("record", "Record", Record="停止录制 · 0 帧")
    recorded = re.search(r"\[MvpTraining\] record-stop frames=(\d+) full=false", text)
    assert recorded and int(recorded[1]) > 30, "no live recording"
    frames = int(recorded[1])
    menu("stop", "Record", Record=f"开始录制 · {frames} 帧")
    menu("once", "PlayOnce", PlayOnce="回放中")
    menu("world", "RecordDirection", RecordDirection="世界方向（固定左右）")
    menu("loop", "PlayLoop", PlayLoop="停止回放")
    menu("stopLoop", "PlayLoop", PlayLoop="按 Enter")
    menu("relative", "RecordDirection", RecordDirection="相对方向（按朝向镜像）")
    menu("clear", "ClearRecording", Record="开始录制 · 未录制")
    menu("empty", "PlayOnce", PlayOnce="按 Enter")
    menu("back", "Back")

    for name in ("pause", "returned"):
        state = snapshots[name]
        assert state["paused"] and state["pauseVisible"] and not state["trainingMenu"], state
    assert snapshots["top"]["logic"] == snapshots["pause"]["logic"]
    for name, state in snapshots.items():
        if name.endswith("Live") or name == "resumed":
            assert not state["paused"] and not state["intro"] and state["logic"] > 0, (name, state)
    assert snapshots["resumed"]["logic"] > snapshots["returned"]["logic"]
    p1, p2 = snapshots["regenLive"]["power"]
    assert p1 > 500 and p2 - p1 == 500, (p1, p2)
    for name, power in (("infiniteLive", 3000), ("resetLive", 0), ("restoreLive", 3000)):
        assert snapshots[name]["power"] == [power, power], snapshots[name]
    x1, x2 = snapshots["throwLive"]["x"]
    assert x2 - x1 < 50 and sum(snapshots["positionLive"]["x"]) > 0, (x1, x2)
    for marker in ("restore-power", "reset-power", "scenario=1 stance=Stand spot=3", "reset-position=",
                   f"playback-start loop=false frames={frames} mode=Relative", "playback-finished loops=0",
                   f"playback-start loop=true frames={frames} mode=World", "playback-stop",
                   "record-clear", "playback-unavailable"):
        assert "[MvpTraining] " + marker in text, marker
    return {"settings": IDS, "scrollOffsets": sorted(offsets), "recordedFrames": frames,
            "powerAfterRegen": [p1, p2], "checkpoints": points}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", required=True, help="Godot 4.7.2 Mono console executable")
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    keys, points = inputs()
    command = [args.godot, "--headless", "--path", str(ROOT), "--fixed-fps", "60",
               "--log-file", str(out / "training.godot.log"), "--", "--ui-auto-start=training",
               "--frozen-default-bindings", "--no-preload", "--ui-flow-audit", "--training-audit", *keys]
    with tempfile.TemporaryDirectory(dir=out) as tmp:
        env = os.environ.copy()
        for name in ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "APPDATA", "LOCALAPPDATA"):
            env[name] = str(Path(tmp) / name)
        proc = subprocess.run(command, env=env, cwd=ROOT, capture_output=True, encoding="utf-8",
                              creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0), timeout=180)
    text = proc.stdout + "\n" + proc.stderr
    (out / "training.log").write_text(text, encoding="utf-8")
    errors = [line for line in text.splitlines() if "ERROR:" in line or "Exception:" in line]
    shutdown = [line for line in errors if re.match(r"^ERROR: \d+ resources still in use at exit ", line)]
    assert proc.returncode == 0 and errors == shutdown, (proc.returncode, errors[:6])
    summary = check(text, points)
    summary["shutdownDiagnostics"] = shutdown
    (out / "training.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(summary))


if __name__ == "__main__":
    main()
