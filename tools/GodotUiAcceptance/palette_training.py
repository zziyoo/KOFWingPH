"""Vulkan integration run for training, lessons, re-selection and palette reload.

Use --godot with a built Windows project, or --exe with its export. Requires Pillow.
Only the test directory receives player presets. Screenshots are original viewport PNGs.
"""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import subprocess

from PIL import Image, ImageColor

ROOT = Path(__file__).resolve().parents[2]
# Both seats use slot 3. Mode 2 and RB2 even share an atlas, so a bank cached by
# atlas or slot instead of the fighter would show the wrong color in the screenshots.
COLORS = {
    "Default": ("Lagoon", ["#35EBC9", "#006F67"],
                ["#D0F5F8", "#98F8F0", "#78F8DB", "#40F8C0", "#18F093", "#00D873", "#00C861"]),
    "Mode 2": ("Orchid", ["#EA81FF", "#802D96"],
               ["#FFDCF9", "#FFBDF9", "#FCA4F2", "#EF75E9", "#D947DC", "#B22FBE", "#8B138D"]),
    "RB2": ("Amber", ["#FFCB41", "#CF650C"],
            ["#EDF1FE", "#BEDAFF", "#9EBCFA", "#6A9BF6", "#4873EA", "#285CDC", "#123EBA"]),
}


def seed(profile):
    roster = json.loads((ROOT / "data/roster.json").read_bytes())["characters"]
    entries = {e["mode"]: e for e in roster if not e.get("hidden") and e["mode"] in COLORS}
    assert entries["Mode 2"]["visualId"] == entries["RB2"]["visualId"]
    for mode, (name, body, fx) in COLORS.items():
        item = entries[mode]
        fid, visual = item["fighterId"], item["visualId"]
        raw = (ROOT / "data/palettes" / f"{visual}.json").read_bytes()
        banks = {b["id"]: b["groups"][0]["indices"] for b in json.loads(raw)["banks"]}
        changes = {"body": dict(zip(banks["body"], body, strict=True)),
                   "wave": dict(zip(banks["wave"][-len(fx):], fx, strict=True))}
        preset = dict(schemaVersion=1, fighterId=fid, visualId=visual, name=name,
                      resourceVersion=sha256(raw).hexdigest(), changes=changes)
        folder = profile / "Godot/app_userdata/NewKOF/palettes/v1" / sha256(fid.encode()).hexdigest()
        folder.mkdir(parents=True)
        (folder / "3.json").write_text(json.dumps(preset, indent=2), encoding="utf-8")
    return {mode: entries[mode]["fighterId"] for mode in COLORS}


def scenario(restart):
    # All inputs are render-frame edges, including paused navigation. F7/F8
    # records and then replays the dummy's own 236A while P1 stays neutral.
    taps = {12: "Enter", 24: "S", 33: "S", 42: "S", 51: "Enter", 76: "P", 88: "J",
            101: "P", 111: "J", 125: "Enter", 470: "F7", 550: "F7", 565: "F8",
            660: "Escape", 670: "Down", 680: "Enter", 705: "F4",
            1015: "Escape", 1025: "Down", 1035: "Down", 1045: "Enter",
            1095: "Escape", 1105: "Down", 1115: "Down", 1125: "Down", 1135: "Enter",
            1205: "Enter", 1640: "Escape", 1650: "Down", 1660: "Enter", 1670: "F4",
            1695: "Escape", 1710: "Escape", 1725: "Escape"}
    waves = [(338, 0), (480, 1), (1445, 0), (1545, 1)]
    shots = {105, 330, 690, 728, 1005, 1070, 1148, 1195, 1425, 1680, 1740}
    fx = {"player": (338, 0), "dummy": (480, 1), "playback": (575, 1),
          "newPlayer": (1445, 0), "newDummy": (1545, 1)}
    if restart:
        initial, second = ("Mode 2", "RB2"), ("Mode 2", "Default")
        taps.update({66: "D", 94: "D", 735: "Enter", 765: "F4",
                     937: "Escape", 962: "Escape", 975: "Escape",
                     1155: "J", 1165: "D", 1175: "P", 1190: "J"})
    else:
        initial, second = ("Default", "Mode 2"), ("RB2", "Mode 2")
        taps.update({720: "Right", 735: "F4", 820: "F5", 920: "Escape",
                     937: "Escape", 962: "Escape", 975: "Escape",
                     1160: "A", 1170: "P", 1180: "J", 1190: "J"})
        waves.append((840, 0))
        fx.update({"demo": (765, 0), "retry": (840, 0)})
        shots.update([750, 810, 835, 900])

    keys = [(frame, 1, name) for frame, name in taps.items()]
    for frame, seat in waves:
        down, forward, punch = ("S", "D", "J") if seat == 0 else ("Down", "Left", "Comma")
        keys.extend([(frame, 6, down), (frame + 3, 6, forward), (frame + 6, 3, punch)])
    args = []
    for frame, duration, key in sorted(keys):
        args.extend([f"--ui-key={frame}:down:{key}", f"--ui-key={frame + duration}:up:{key}"])
    # The energy wave is short-lived at point-blank distance in the lesson.
    ranges = {name: (seat, [frame + delta for delta in (21, 22, 23, 24, 26, 29, 33, 37)])
              for name, (frame, seat) in fx.items()}
    for _, frames in ranges.values():
        shots.update(frames)
    return initial, second, args, sorted(shots), ranges


def capture(engine, project, profile, folder, keys, shots):
    folder.mkdir(parents=True)
    env = dict(os.environ, APPDATA=str(profile), LOCALAPPDATA=str(profile / "local"),
               TMP=str(profile), TEMP=str(profile))
    cmd = [engine, *(["--path", ROOT] if project else []), "--minimized", "--rendering-method", "forward_plus",
           "--rendering-driver", "vulkan", "--audio-driver", "Dummy", "--fixed-fps", "60", "--disable-vsync",
           "--log-file", str(folder / "engine.log"), "--", "--ui-palette-audit", "--ui-flow-audit",
           "--frozen-default-bindings", "--training-stance=Manual", "--ui-initial-window=1280x720",
           f"--ui-shot-dir={folder}", "--ui-shot-frames=" + ",".join(map(str, shots)),
           "--ui-quit-frame=1775", *keys]
    with (folder / "console.log").open("wb") as stream:
        subprocess.run(cmd, cwd=ROOT if project else engine.parent, env=env, stdout=stream,
                       stderr=subprocess.STDOUT, timeout=240, check=True)


def check_flow(folder, ids, initial, second, restart):
    log = (folder / "engine.log").read_text(encoding="utf-8-sig")
    assert "Vulkan " in log and "Forward+" in log
    errors = [s for s in log.splitlines() if "ERROR:" in s or "Exception:" in s or "WARNING: [Palette]" in s]
    assert not errors, errors[:5]
    flow = {s["render"]: s for s in (json.loads(line.removeprefix("[FlowAudit] "))
            for line in log.splitlines() if line.startswith("[FlowAudit] "))}
    for frame, pair in [(360, initial), (990, initial), (1080, initial), (1440, second), (1740, second)]:
        state = flow[frame]
        assert state["mode"] == "Training" and state["screen"] == "Battle" and not state["paused"], state
        assert [state["p1"], state["p2"]] == [ids[m] for m in pair], state
        assert not state["lessons"] and state["meter"], state
    assert flow[690]["trainingMenu"] and flow[720]["lessons"]
    assert flow[960]["trainingMenu"] and flow[1080]["logic"] < 60 and not flow[1080]["intro"]
    assert flow[1140]["screen"] == "CharacterSelect" and flow[1680]["lessons"]
    assert flow[600]["playing"] and flow[600]["recordFrames"] == 80
    for frame in (990, 1080):
        assert flow[frame]["recordFrames"] == 80 and not flow[frame]["playing"], flow[frame]
    assert flow[1440]["recordFrames"] == 0, "clip leaked into next training session"
    picks = re.findall(r"\[PaletteSelect\] seat=(\d) member=0 fighter=(\S+) slot=(\d)", log)
    changed = 1 if restart else 0
    assert picks == [(str(i), ids[m], "3") for i, m in enumerate(initial)] + [
        (str(changed), ids[second[changed]], "3")], picks
    applied = re.findall(r"\[Palette\] P(\d) member=0 fighter=(\S+) slot=(\d)", log)
    # Initial match, lesson demo/retry/exit, pause reset, then the new match.
    bindings = [initial] * (2 if restart else 5) + [second]
    assert applied == [(str(i + 1), ids[m], "3") for pair in bindings for i, m in enumerate(pair)], applied
    if restart:
        assert "mode=Mode 2 count=0" in log and "[Lesson] begin" not in log
    else:
        assert "mode=Default count=3" in log and "mode=RB2 count=0" in log
        assert flow[750]["lessonRunning"] and flow[900]["lessonRunning"]
        completed = re.findall(r"\[Lesson\] step id=terry.wave demo=(\w+) .*result=Complete", log)
        assert completed == ["True", "False"], completed
    return {"initial": initial, "reselected": second, "selected": picks, "applied": applied,
            "recordedFrames": flow[600]["recordFrames"], "framesAfterReset": flow[1080]["recordFrames"],
            "framesAfterReselect": flow[1440]["recordFrames"]}


def counts(path, split):
    with Image.open(path) as image:
        assert image.size == (1280, 720), (path, image.size)
        rgb = image.convert("RGB")
        regions = [(0, 200, 640, 610), (640, 200, 1280, 610)] if split else [(0, 285, 1280, 610)]
        for box in regions:
            pixels = {c: n for n, c in rgb.crop(box).getcolors(1280 * 720)}
            yield {mode: [[pixels.get(ImageColor.getrgb(c), 0) for c in group] for group in (body, fx)]
                   for mode, (_, body, fx) in COLORS.items()}


def check_pixels(folder, initial, second, shots, ranges, restart):
    images = {int(p.name[3:8]): p for p in folder.glob("ui-*.png")}
    assert sorted(images) == shots, (folder, sorted(set(shots) - images.keys()))
    report = {}
    for frame in (105, 330, 1005, 1070, 1148, 1425, 1740):
        pair = initial if frame < 1200 else second
        matches = []
        for seat, banks in enumerate(counts(images[frame], True)):
            expected = pair[seat]
            assert not any(sum(v[1]) for v in banks.values()), (images[frame], "idle FX", banks)
            assert min(banks[expected][0]) > 50, (images[frame], seat, expected, banks)
            assert not any(sum(v[0]) for mode, v in banks.items() if mode != expected), (images[frame], seat, banks)
            matches.append({expected: banks[expected][0]})
        report[images[frame].name] = matches
    for name, (seat, frames) in ranges.items():
        pair = initial if frames[0] < 1200 else second
        expected = pair[seat]
        samples = {}
        for frame in frames:
            banks, = counts(images[frame], False)
            assert not any(sum(v[1]) for mode, v in banks.items() if mode != expected), (images[frame], expected, banks)
            samples[frame] = banks
        best = max(frames, key=lambda f: sum(samples[f][expected][1]))
        colors = samples[best][expected][1]
        assert sum(colors) > 500 and min(colors) > 0, (name, images[best], expected, colors)
        report[name] = {"file": images[best].name, "mode": expected, "wavePixels": colors}
    if not restart:
        for frame in (750, 835):
            banks, = counts(images[frame], False)
            assert all(min(banks[m][0]) > 50 for m in initial), (images[frame], banks)
            report[images[frame].name] = {m: banks[m][0] for m in initial}
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    command = parser.add_mutually_exclusive_group(required=True)
    command.add_argument("--godot", type=Path)
    command.add_argument("--exe", type=Path)
    parser.add_argument("--out", type=Path, required=True, help="new evidence directory")
    args = parser.parse_args()
    if os.name != "nt":
        parser.error("The preset fixture uses Windows Godot user data paths.")
    out = args.out.resolve()
    out.mkdir(parents=True)
    profile = out / "user"
    ids = seed(profile)

    def saved_presets():
        return {p: sha256(p.read_bytes()).hexdigest() for p in profile.rglob("palettes/v1/*/*.json")}

    presets = saved_presets()
    assert len(presets) == len(COLORS)
    report = {}
    for restart, name in [(False, "training"), (True, "restart")]:
        initial, second, keys, shots, ranges = scenario(restart)
        folder = out / name
        capture((args.godot or args.exe).resolve(), bool(args.godot), profile, folder, keys, shots)
        verified = check_flow(folder, ids, initial, second, restart)
        verified["pixels"] = check_pixels(folder, initial, second, shots, ranges, restart)
        assert saved_presets() == presets, "training changed a saved palette"
        report[name] = verified
        print(f"{name}: verified {len(shots)} captures, {len(ranges)} wave sequences", flush=True)
    (out / "summary.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
