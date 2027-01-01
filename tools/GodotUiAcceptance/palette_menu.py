"""Visit Color Edit and Practice via real keys and exercise controller routing in the source project or export."""
import argparse
import json
import os
from pathlib import Path
import struct
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tests/PaletteSelection"))
from team import COLORS, fixture

SIZES = ("1280x720", "1920x1080", "960x540")
SHOTS = {30: "quit", 60: "palette-entry", 78: "editor", 93: "effects", 150: "returned",
         184: "settings", 240: "team", 300: "practice", 330: "select", 360: "p1-ready",
         390: "dummy", 420: "stage", 450: "reselect", 495: "menu"}


def run(engine, project, out, size, lang):
    path = out / (lang + "-" + size)
    path.mkdir(parents=True, exist_ok=False)
    profile = path / "Godot/app_userdata/NewKOF"
    for entry in json.loads((ROOT / "data/roster.json").read_bytes())["characters"]:
        if not entry.get("hidden"):
            fixture(profile, entry, COLORS)
    (profile / "settings.json").write_text(json.dumps({"language": lang}), encoding="utf8")
    cmd = [engine, *(["--path", ROOT] if project else []), "--minimized", "--fixed-fps", "60",
           "--disable-vsync", "--audio-driver", "Dummy", "--log-file", path / "godot.log", "--",
           "--frozen-default-bindings", "--ui-flow-audit", "--ui-menu-audit", "--sim-pad", "--sim-pad-p1",
           "--sim-pad-p2", "--ui-quit-frame=510", f"--ui-initial-window={size}", f"--ui-shot-dir={path}",
           "--ui-shot-frames=" + ",".join(map(str, SHOTS))]
    # Enter the editor by wrapping through Quit and Network. Keep a direction held across
    # Esc, and press Tab and F10 there to catch leaked editor or training keys.
    keys = {12: "Enter", 24: "Up", 40: "Up", 50: "Up", 68: "Enter", 82: "Tab", 86: "F10",
            98: "Tab", 104: "Down", 112: "Escape", 165: "Up", 175: "Enter", 196: "Escape",
            205: "S", 212: "S", 219: "Enter", 228: "P", 250: "Escape",
            260: "S", 268: "S", 276: "S", 310: "Enter", 322: "P", 430: "Escape"}
    for f, key in keys.items():
        end = 156 if f == 104 else f + 1
        cmd += [f"--ui-key={f}:down:{key}", f"--ui-key={end}:up:{key}"]
    for f, button in [(343, "A"), (365, "LeftShoulder"), (365, "RightShoulder"),
                      (378, "RightShoulder"), (397, "A"), (465, "B")]:
        cmd += [f"--ui-pad={f}:down:{button}:0", f"--ui-pad={f+1}:up:{button}:0"]
    env = dict(os.environ, APPDATA=str(path), LOCALAPPDATA=str(path), XDG_DATA_HOME=str(path))
    with (path / "console.log").open("wb") as log:
        proc = subprocess.run(cmd, cwd=ROOT if project else engine.parent, env=env, timeout=200,
                              stdout=log, stderr=subprocess.STDOUT)
    text = (path / "godot.log").read_text(encoding="utf-8-sig")
    errors = [s for s in text.splitlines() if s.startswith(("ERROR:", "SCRIPT ERROR:", "Unhandled exception"))]
    assert proc.returncode == 0 and not errors, (path, proc.returncode, errors[:5])

    def events(prefix):
        return [json.loads(line[len(prefix):]) for line in text.splitlines() if line.startswith(prefix)]

    flow = {s["render"]: s for s in events("[FlowAudit] ")}
    expected = {30: "menu.quit", 60: "palette.title", 120: "palette.title", 150: "palette.title",
                300: "menu.practice", 480: "menu.pvp"}
    assert all(flow[t]["mainId"] == name for t, name in expected.items()), [(t, flow[t]["mainId"]) for t in expected]
    screens = {90: "PaletteEditor", 180: "Settings", 240: "TeamSelect", 330: "CharacterSelect",
               360: "CharacterSelect", 390: "CharacterSelect", 420: "StageSelect", 450: "CharacterSelect"}
    assert all(flow[t]["screen"] == name for t, name in screens.items()), [(t, flow[t]["screen"]) for t in screens]
    assert flow[360]["ready1"] and not flow[360]["ready2"] and not flow[390]["ready2"]
    assert not flow[450]["ready1"] and not flow[450]["ready2"]
    assert text.count("[MvpSelect] confirm") == 2
    picks = [line for line in text.splitlines() if line.startswith("[PaletteSelect] ")]
    assert len(picks) == 3 and "seat=1" in picks[-1] and all("slot=2" in s for s in picks), picks
    labels = [l for group in events("[MenuAudit] ") for l in group["labels"] if l["text"]]
    assert labels
    for label in labels:
        assert label["neededWidth"] <= label["width"] + 1 and label["neededHeight"] <= label["height"] + 1, label
        assert 0 <= label["x"] <= 1281 - label["width"] and 0 <= label["y"] <= 721 - label["height"], label
    for tick in SHOTS:
        file, = path.glob(f"ui-{tick:05}*.png")
        assert struct.unpack(">II", file.read_bytes()[16:24]) == tuple(map(int, size.split("x"))), file
    return dict(language=lang, size=size, labels=len(labels), screens=screens, main=expected, picks=picks, shots=SHOTS)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    command = parser.add_mutually_exclusive_group(required=True)
    command.add_argument("--godot", type=Path)
    command.add_argument("--exe", type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--sizes", choices=SIZES, nargs="+", default=SIZES)
    parser.add_argument("--language", default="zh_CN", choices=["zh_CN", "en"])
    args = parser.parse_args()
    summaries = []
    for size in args.sizes:
        result = run((args.godot or args.exe).resolve(), bool(args.godot), args.out.resolve(), size, args.language)
        summaries.append(result)
        print(result["size"], result["labels"], "menu label measurements passed", flush=True)
    (args.out / "summary.json").write_text(json.dumps(summaries, indent=2), encoding="utf8")


if __name__ == "__main__":
    main()
