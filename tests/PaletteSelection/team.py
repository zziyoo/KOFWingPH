"""Windows Godot .NET integration probe. Run after import and build.

python tests/PaletteSelection/team.py --godot <console.exe> --output <evidence-dir>
Pass --practice to test two forms sharing an atlas in the practice menu.
Pass --mixed to rotate through all three forms with six distinct palettes.
Pass --headless to check events only. Graphical runs also inspect PNGs with Pillow.
Uses temporary app data, a local roster and its verified sidecars. No save is replaced.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
COLORS = {2: ("Jade", "#35EBC9", "#006F67"), 8: ("Orchid", "#EA81FF", "#802D96")}
MIXED = {**COLORS, 12: ("Amber", "#FAA113", "#BA4F02"), 18: ("Azure", "#137DEC", "#1755A3"),
         22: ("Lime", "#B1E539", "#5C8321"), 28: ("Rose", "#FC335C", "#971937")}


def fixture(data, entry, slots):
    fighter = entry["fighterId"]
    visual = entry["visualId"]
    raw = (ROOT / "data/palettes" / f"{visual}.json").read_bytes()
    bank = next(b for b in json.loads(raw)["banks"] if not b["effect"])
    indices = bank["groups"][0]["indices"][:2]
    folder = data / "palettes/v1" / hashlib.sha256(fighter.encode()).hexdigest()
    folder.mkdir(parents=True)
    for slot, (name, *ramp) in slots.items():
        preset = dict(schemaVersion=1, fighterId=fighter, visualId=visual, name=name,
                      resourceVersion=hashlib.sha256(raw).hexdigest(),
                      changes={bank["id"]: dict(zip(indices, ramp, strict=True))})
        (folder / f"{slot}.json").write_text(json.dumps(preset), encoding="utf-8")
    return tuple(bank["colors"][str(i)] for i in indices)


def controls(practice, mixed=False):
    # In practice the first seat's inputs switch to the dummy after confirmation.
    # For teams, combine keyboard and pad inputs, revisit row 1's form and the stage menu.
    taps = {
        12: "Enter", 24: "S", 33: "S", 42: "S", 51: "Enter", 66: "A",
        76: "P", 88: "J", 98: "P", 111: "J", 125: "Enter",
    } if practice else {
        12: "Enter", 24: "S", 36: "S", 48: "Enter", 60: "Left",
        66: "O P", 72: "P L", 78: "A", 81: "P", 84: "D",
        90: "S Down", 96: "A",
        108: "S Down", 114: "Left", 120: "P L", 126: "O Apostrophe",
        140: "J Comma", 150: "Escape", 162: "J Comma", 174: "Enter",
    }
    if mixed:
        # Start [0,1,0] vs [1,0,1]. End [0,1,2] vs [1,2,0].
        taps = {12: "Enter", 24: "S", 36: "S", 48: "Enter", 72: "P L",
                90: "S Down", 96: "Left", 108: "S Down", 114: "A Left", 120: "P L",
                140: "J Comma", 150: "Escape", 162: "J Comma", 174: "Enter"}
    for frame, buttons in taps.items():
        for button in buttons.split():
            yield f"--ui-key={frame}:down:{button}"
            yield f"--ui-key={frame + 1}:up:{button}"
    if practice:
        return
    shoulders = ("LeftShoulder", "RightShoulder")
    for pad, button in enumerate(reversed(shoulders) if mixed else shoulders):
        yield f"--ui-pad=102:down:{button}:{pad}"
        yield f"--ui-pad=103:up:{button}:{pad}"


def check_pixels(work, frames, originals=None, colors=COLORS):
    from PIL import Image
    for frame, slots in frames:
        path, = work.glob(f"ui-{frame:05d}-state-*.png")
        with Image.open(path) as image:
            rgb = image.convert("RGB")
            for seat, expected in enumerate(slots):
                # Exclude the HUD and sample each seat's half independently.
                region = rgb.crop((640 * seat, 240, 640 * (seat + 1), 700))
                counts = {c: n for n, c in region.getcolors(640 * 460)}
                shades = []
                for slot, (_, *ramp) in colors.items():
                    for color in ramp:
                        pixels = counts.get(tuple(bytes.fromhex(color[1:])), 0)
                        assert (pixels > 100 if slot == expected else pixels == 0), (
                            path.name, seat, slot, expected, color, pixels)
                        if slot == expected:
                            shades.append(pixels)
                if expected == 0:
                    # Stock P2 has always used a blue seat tint. It must return
                    # even on consecutive bouts with exactly the same fighter ID.
                    tint = (1, 1, 1) if seat == 0 else (0.74, 0.84, 1)
                    for color in originals:
                        target = tuple(round(v * k) for v, k in zip(bytes.fromhex(color[1:]), tint))
                        pixels = counts.get(target, 0)
                        assert pixels > 100, (path.name, seat, target, pixels)
                        shades.append(pixels)
                label = colors[expected][0] if expected else "Original"
                print(f"{path.name}: P{seat+1} {label} {shades} OK")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--headless", action="store_true")
    variant = parser.add_mutually_exclusive_group()
    variant.add_argument("--practice", action="store_true")
    variant.add_argument("--mixed", action="store_true")
    args = parser.parse_args()
    if os.name != "nt":
        parser.error("This fixture uses the Windows Godot user directory layout.")
    args.output.mkdir(exist_ok=True, parents=True)
    work = Path(tempfile.mkdtemp(prefix="practice-" if args.practice else "team-", dir=args.output.resolve()))
    print(work, flush=True)
    roster = json.loads((ROOT / "data/roster.json").read_bytes())
    entries = [e for e in roster["characters"] if not e.get("hidden")]
    data = work / "Godot/app_userdata/NewKOF"
    if args.practice:
        assert entries[2]["visualId"] == entries[1]["visualId"]
        fighters = [e["fighterId"] for e in (entries[2], entries[1])]
        for i in (2, 1):
            fixture(data, entries[i], {3: COLORS[2 if i == 2 else 8]})
        (data / "settings.json").write_text('{"language":"en"}', encoding="utf-8")
        frames = "80,105,142,355"
        config = ["--ui-quit-frame=395"]
    else:
        fighter = entries[0]["fighterId"]
        if args.mixed:
            for i, entry in enumerate(entries):
                fixture(data, entry, {slot: MIXED[10*i + slot] for slot in COLORS})
        else:
            originals = fixture(data, entries[0], COLORS)
        frames = "82,133,156,240,380,695,1010"
        config = ["--sim-pad", "--sim-pad-p1", "--sim-pad-p2",
                  "--ui-round-time=1", "--ui-quit-frame=1250"]
    env = dict(os.environ, APPDATA=str(work), LOCALAPPDATA=str(work),
               TEMP=str(work), TMP=str(work))
    display = ["--headless"] if args.headless else ["--disable-vsync"]
    shots = [] if args.headless else [
        f"--ui-shot-dir={work}", f"--ui-shot-frames={frames}"]
    command = [
        str(args.godot.resolve()), "--path", str(ROOT), *display, "--audio-driver", "Dummy",
        "--fixed-fps", "60", "--log-file", str(work / "engine.log"), "--",
        "--ui-palette-audit", "--ui-initial-window=1280x720", *config, *shots, *controls(args.practice, args.mixed),
    ]
    output = work / "output.log"
    with output.open("wb") as stream:
        subprocess.run(command, env=env, cwd=ROOT, check=True, timeout=180,
                       stdout=stream, stderr=subprocess.STDOUT)
    log = output.read_text(encoding="utf-8", errors="replace")
    assert "ERROR:" not in log and "Exception:" not in log, output
    screens = re.findall(r"\[MvpScreen\] (\w+)", log)
    picks = re.findall(r"\[PaletteSelect\] seat=(\d) member=(\d) fighter=(\S+) slot=(\d)", log)
    bouts = re.findall(r"\[Palette\] P(\d) member=(\d) fighter=(\S+) slot=(\d)", log)
    if args.practice:
        assert screens == ["Title", "MainMenu", "CharacterSelect", "StageSelect", "Versus", "Battle"], screens
        assert picks == [(str(i), "0", f, "3") for i, f in enumerate(fighters)], picks
        assert bouts == [(str(i + 1), "0", f, "3") for i, f in enumerate(fighters)], bouts
        if not args.headless:
            check_pixels(work, [(355, (2, 8))])
        print("PASS: player and dummy use independent colors in slot 3 on the same atlas")
        return
    assert screens == ["Title", "MainMenu", "TeamSelect", "StageSelect",
                       "TeamSelect", "StageSelect", "Versus", "Battle", "Results"], screens
    if args.mixed:
        expected = [(s, m, entries[(s+m) % 3]["fighterId"], (2, 8)[s])
                    for m in range(3) for s in range(2)]
        assert picks == [(str(s), str(m), f, str(slot)) for s, m, f, slot in expected], picks
        assert bouts == [(str(s+1), str(m), f, str(slot)) for s, m, f, slot in expected], bouts
        if not args.headless:
            check_pixels(work, [(380, (2, 18)), (695, (12, 28)), (1010, (22, 8))], colors=MIXED)
        print("PASS: mixed team handoff with shared atlas and independent form colors")
        return
    expected = [(0, 0, 2), (1, 0, 8), (0, 1, 8), (1, 1, 2),
                (0, 2, 2), (1, 2, 8), (0, 2, 0), (1, 2, 0)]
    assert picks == [(str(s), str(m), fighter, str(slot)) for s, m, slot in expected], picks
    assert bouts == [(str(s + 1), str(m), fighter, str(slot))
                     for s, m, slot in expected[:4] + expected[-2:]], bouts
    if not args.headless:
        check_pixels(work, [(380, (2, 8)), (695, (8, 2)), (1010, (0, 0))], originals)
    print("PASS: six independent team members, form, stage return, two timeouts and original colors")


if __name__ == "__main__":
    main()
