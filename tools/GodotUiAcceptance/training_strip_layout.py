"""Live training strip UI checks. Use an isolated Linux display for --render."""
import argparse
import json
import os
from pathlib import Path
import sys
import subprocess

from training_layout import ROOT, check_layout

SHOTS = (360, 390, 420, 450, 510, 570, 630, 750, 810)


def launch(godot, folder, fps, args, resolution=None, lang="en", bindings=None):
    folder.mkdir(parents=True)
    profile = folder / "XDG_DATA_HOME/godot/app_userdata/NewKOF"
    profile.mkdir(parents=True)
    (profile / "settings.json").write_text(json.dumps({"language": lang}), encoding="utf8")
    if bindings is not None:
        (profile / "input_bindings.json").write_bytes(bindings)
    env = dict(os.environ, **{k: str(folder / k) for k in
               ("XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "APPDATA", "LOCALAPPDATA")})
    driver = ["--display-driver", "x11", "--resolution", resolution, "--rendering-method", "gl_compatibility",
              "--rendering-driver", "opengl3", "--audio-driver", "Dummy", "--disable-vsync"]
    cmd = [str(godot), "--path", str(ROOT), *(driver if resolution else ["--headless"]),
           "--fixed-fps", str(fps), "--log-file", str(folder / "engine.log"), "--",
           "--no-preload", "--ui-auto-start=training", "--ui-flow-audit",
           "--training-spot=3", *args]
    if bindings is None:
        cmd.append("--frozen-default-bindings")
    with (folder / "console.log").open("wb") as stream:
        subprocess.run(cmd, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=720)
    log = (folder / "engine.log").read_text(encoding="utf-8-sig")
    errors = [s for s in log.splitlines() if "ERROR:" in s or "Exception:" in s]
    assert not errors, errors[:4]
    if bindings is not None:
        assert (profile / "input_bindings.json").read_bytes() == bindings
    return log


def events(log, tag):
    return {e["render"]: e for e in (json.loads(s[len(tag):]) for s in log.splitlines() if s.startswith(tag))}


def taps(pairs):
    for when, key in pairs:
        yield f"--ui-key={when}:down:{key}"
        yield f"--ui-key={when + 1}:up:{key}"


def rebound(godot, folder):
    # A pre-existing menu binding has priority. The two style buttons still work.
    bindings = b'{"schemaVersion":6,"menu":{"Pause":["F12"]}}'
    args = ["--ui-quit-frame=585", "--ui-mouse=510:Left:935:507",
            *taps([(402, "F12"), (440, "Down"), (450, "Enter"), (475, "Tab"),
                   (545, "Escape"), (554, "Escape"), (565, "Escape")])]
    flow = events(launch(godot, folder, 60, args, bindings=bindings), "[FlowAudit] ")
    assert flow[420]["pauseMenu"] and not flow[420]["meterStrips"]
    assert flow[480]["trainingTools"] and not flow[480]["meterStrips"]
    assert flow[540]["meterStrips"] and flow[570]["meter"] and not flow[570]["pauseMenu"]
    return dict(pause="F12", retained=True, appliedByClick=True)


def timing(godot, folder, fps):
    args = ["--ui-quit-frame=1090", *taps([(670, "F12"), (920, "F3"), (985, "F10"), (1025, "F3")])]
    flow = events(launch(godot, folder, fps, args), "[FlowAudit] ")
    ticks = []
    for t in range(720, 901, 30):
        s = flow[t]
        assert s["meter"] and s["meterStrips"] and not s["framePaused"]
        assert s["meterFrame"] + 1 == s["logic"] and 0 < s["meterCount"] <= 160
        ticks.append(s["meterFrame"])
    assert all(b - a == 30 * 60 // fps for a, b in zip(ticks, ticks[1:])), ticks
    assert flow[930]["meterFrame"] == flow[960]["meterFrame"] == flow[1020]["meterFrame"] - 1
    assert flow[1080]["meterFrame"] > flow[1020]["meterFrame"]
    steady = [flow[t] for t in range(720, 901, 30)]
    assert len({s["nodes"] for s in steady}) == 1, "Node count changed during steady-state playback"
    sizes = [s["memory"] for s in steady]
    assert max(s["meterCount"] for s in steady) == 160
    return dict(nodes=[min(s["nodes"] for s in steady), max(s["nodes"] for s in steady)],
                staticMemoryRangeBytes=max(sizes) - min(sizes), renderIntervals=180, commits=ticks[-1] - ticks[0], manualSteps=1,
                maxHistory=max(s["meterCount"] or 0 for s in flow.values()))


def layout(godot, folder, lang, resolution):
    # A real close C into 236A. Stop after contact, then change only the view.
    full = resolution == "1280x720"
    shots = SHOTS if full else SHOTS[:4]
    args = [f"--ui-quit-frame={830 if full else 460}", "--ui-training-layout-audit",
            f"--ui-initial-window={resolution}", f"--ui-shot-dir={folder}",
            "--ui-shot-frames=" + ",".join(map(str, shots))]
    for when, key, duration in [(44, "K", 3), (51, "S", 6), (54, "D", 6), (57, "J", 3)]:
        args += [f"--ui-logic-key={when}:down:{key}", f"--ui-logic-key={when + duration}:up:{key}"]
    args += list(taps([(369, "F12"), (398, "F3"), (461, "Escape"), (469, "Down"), (477, "Enter"),
                       (486, "Tab"), (583, "Escape"), (592, "Escape"), (602, "Escape"),
                       (652, "Escape"), (662, "Down"), (670, "Enter"), (682, "Tab"),
                       (707, "Escape"), (715, "Escape"), (724, "Escape"), (763, "F10"), (783, "F3")]))
    args += [f"--ui-mouse={t}:Left:{x}:{y}" for t, x, y in [
        (434, 740, 645), (458, 100, 500), (516, 822, 507), (545, 935, 507), (552, 1010, 542),
        (559, 1010, 577), (620, 1000, 212), (695, 1010, 542), (701, 1010, 577), (740, 500, 643)]]
    log = launch(godot, folder, 60, args, resolution, lang)
    flow = events(log, "[FlowAudit] ")
    settings = events(log, "[TrainingLayout] ")
    if full:
        assert {510, 540, 570} <= settings.keys()
    for page in settings.values():
        check_layout(page["labels"])
    assert not flow[360]["meterStrips"] and flow[390]["meterStrips"]
    assert flow[450]["meterFrame"] == 87
    assert flow[420]["framePaused"] and flow[450]["meterInspect"] == flow[450]["meterFrame"] - 33
    if full:
        assert flow[510]["trainingTools"] and flow[510]["meterStrips"] and not flow[540]["meterStrips"]
        assert flow[570]["meterStrips"] and flow[570]["meterScale"] == 2 and flow[570]["meterTop"]
        assert flow[630]["meter"] and flow[630]["meterInspect"] == flow[630]["meterFrame"] - 9
        assert flow[750]["meterScale"] == 0 and not flow[750]["meterTop"] and flow[750]["meter"]
        assert flow[750]["meterInspect"] == flow[750]["meterFrame"] - 64
        assert len({flow[t]["logic"] for t in range(420, 751, 30)}) == 1
        assert flow[780]["logic"] == flow[750]["logic"] + 1 and flow[810]["meterInspect"] is None
    hud = events(log, "[TrainingHud] ")
    for t in ((390, 450, 630, 750) if full else (390, 450)):
        p1, p2, status, bar = hud[t]["labels"]
        assert bar["lines"] == 1 and bar["y"] + bar["height"] <= min(p1["y"], p2["y"], status["y"])
        if flow[t]["meterTop"]:
            assert bar["y"] >= 148 + 114
    size = tuple(map(int, resolution.split("x")))
    from PIL import Image
    for t in shots:
        path, = folder.glob(f"ui-{t:05}*.png")
        with Image.open(path) as shot:
            assert shot.size == size, (t, shot.size)
            def expect_rgb(x, y, color):
                pixel = shot.getpixel((round(x * size[0] / 1280), round(y * size[1] / 720)))[:3]
                assert max(abs(a - b) for a, b in zip(pixel, bytes.fromhex(color))) <= 3, (t, x, y, pixel, color)

            if t not in (360, 510, 570):
                # Both seat badges must remain on the two tracks at each resolution.
                y = (148 if t == 630 else 606) + 30
                expect_rgb(23, y, "244c74")
                expect_rgb(23, y + 27, "753c49")
            if t == 450:
                # The rightmost cell is F87. Sample away from the hit-stop slash.
                # Idle, startup, contact, freeze, cancel into a wave, emission, recovery.
                for frame, p1, p2 in [(47, "7287a3", "7287a3"), (49, "62a3ff", "7287a3"),
                                      (51, "ff635c", "ffaf52"), (53, "525e74", "525e74"),
                                      (65, "62a3ff", "ffaf52"), (78, "ff635c", "ffaf52"),
                                      (85, "b59cf7", "525e74")]:
                    x = 1139 - (87 - frame) * 12
                    expect_rgb(x, 644, p1)
                    expect_rgb(x, 671, p2)
    return dict(size=size, captures=len(shots), layoutPages=len(settings),
                scales=[1, 2, 0] if full else [1],
                inspectedFrames=[flow[t]["meterInspect"] for t in shots if flow[t]["meterInspect"] is not None])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--render", action="store_true")
    options = parser.parse_args()
    if sys.platform != "linux":
        parser.error("This probe isolates XDG profiles on Linux.")
    root = options.out.resolve()
    engine = options.godot.resolve()
    if options.render:
        # The X11 back buffer can keep its original size even after a resize event.
        # Use a fresh window and assert the dimensions from the captured texture.
        result = {}
        for resolution in ("1280x720", "960x540", "1920x1080"):
            for lang in ("en", "zh_CN"):
                name = f"{lang}-{resolution}"
                result[name] = layout(engine, root / name, lang, resolution)
                print(name, result[name], flush=True)
    else:
        result = {fps: timing(engine, root / str(fps), fps) for fps in (30, 120)}
        result["bindings"] = rebound(engine, root / "bindings")
    (root / "summary.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf8")
    print(result)
