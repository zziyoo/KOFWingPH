"""Run the real menu, editor and same-fighter duels with private Windows Godot user data."""
import argparse
import json
import os
from pathlib import Path
import subprocess
from PIL import Image, ImageChops, ImageColor

ROOT = Path(__file__).resolve().parents[2]
TIMES = "2,10,15,20,25,29,33,37,40,43,46,49,53,56,60,64,68,72,75,80,85,90,95,100,110,128,150,175,185,197"
KEYS = """10:down:S 13:down:D 16:up:S 17:down:J 21:up:D 21:up:J
          84:down:D 115:up:D 116:down:K 120:up:K 158:down:S 161:down:D
          164:up:S 165:down:J 169:up:D 169:up:J""".split()


def run(engine, project, folder, name, appdata, args, editor=False):
    folder.mkdir(parents=True, exist_ok=True)
    appdata.mkdir(parents=True, exist_ok=True)
    env = dict(os.environ, APPDATA=str(appdata), NEWKOF_PALETTE_EVIDENCE=folder.as_posix())
    command = [engine, "--path", str(project), "--fixed-fps", "60", "--audio-driver", "Dummy",
               "--log-file", str(folder / (name + "-engine.log")), "--position", "50,60"]
    if editor:
        command.extend(["--quit-after", "450", "--script", "res://tests/GodotPaletteAcceptance/editor.gd"])
    log = folder / (name + ".log")
    with log.open("wb") as stream:
        subprocess.run(command + ["--", "--ui-initial-window=1280x720", *args],
                       stdout=stream, stderr=subprocess.STDOUT, check=True, env=env, timeout=180)
    text = log.read_text(encoding="utf-8", errors="replace")
    assert "SCRIPT ERROR" not in text and "SHADER ERROR" not in text, log
    print("captured", log, flush=True)
    return text


def duel(engine, project, out, case, data):
    folder = out / case
    args = ["--ui-auto-start=duel", "--ui-p2-default", "--ui-logic", "--ui-quit-frame=540",
            "--ui-shot-dir=" + folder.as_posix(), "--ui-shot-frames=62,85,165,260",
            "--ui-shot-logic=" + TIMES, *("--ui-logic-key=" + key for key in KEYS)]
    if case in ("body", "fx", "mirror", "p1"):
        args.extend(["--ui-key=57:down:P", "--ui-key=58:up:P"])
    if case in ("mirror", "p2fx"):
        args.extend(["--ui-key=59:down:L", "--ui-key=60:up:L"])
    text = run(engine, project, folder, "output", data, args)
    assert "[MvpScreen] Battle" in text
    if case != "reference":
        assert text.count("[Palette] P") == {"original": 0, "mirror": 2}.get(case, 1), case


def load(path):
    with Image.open(path) as image:
        return image.convert("RGB")


def verify(out):
    ui = out / "ui"
    preset = json.loads((ui / "lagoon.json").read_bytes())
    meta = json.loads((ROOT / "data/palettes" / (preset["visualId"] + ".json")).read_bytes())
    for label in ("undo", "redo", "restart", "reset", "undo-reset", "import", "rejected",
                  "reset-group", "deleted", "original-slot"):
        reference = "before" if label in ("undo", "reset", "reset-group", "deleted", "original-slot") else "after"
        stage = (36, 191, 484, 528)
        assert load(ui / (label + ".png")).crop(stage).tobytes() == load(ui / (reference + ".png")).crop(stage).tobytes(), label
    assert load(ui / "before.png").tobytes() != load(ui / "after.png").tobytes()
    for label, rgb in (("single-rgb", "#7E0808"), ("single-hsv", "#08397E")):
        image = load(ui / (label + ".png"))
        assert image.getpixel((740, 207)) == ImageColor.getrgb(rgb), label
        assert image.getpixel((805, 207)) == load(ui / "before.png").getpixel((805, 207)), label
    assert not list((ui / "user").rglob("3.json"))
    print("Editor single RGB/HSV, undo, redo, reload, defaults, exchange and deletion passed")
    def frames(case):
        return {p.stem.split("-state-")[1]: p for p in (out / case).glob("*-state-*.png")}
    base = frames("reference")
    assert len(base) == 30, base.keys()
    pair = lambda s: ImageColor.getrgb(s)
    allowed = {b["id"]: {(pair(b["colors"][i]), pair(v)) for i, v in preset["changes"][b["id"]].items()}
               for b in meta["banks"] if b["id"] in preset["changes"]}
    for case in ("original", "body", "fx", "p1", "mirror", "p2fx"):
        actual = frames(case)
        assert actual.keys() == base.keys(), case
        changed = 0
        colors = set()
        for frame, path in sorted(base.items()):
            a, b = load(path), load(actual[frame])
            box = ImageChops.difference(a, b).getbbox()
            if not box:
                continue
            changed += 1
            assert box[1] > 170, (case, frame, "HUD", box)
            if case == "mirror":
                continue
            assert case in ("body", "fx", "p1"), (case, frame, box)
            for y in range(box[1], box[3]):
                for x in range(box[0], box[2]):
                    src, dst = a.getpixel((x, y)), b.getpixel((x, y))
                    if src != dst:
                        colors.add((src, dst))
        expected = {"body": allowed["body"], "fx": allowed["wave"],
                    "p1": allowed["body"] | allowed["wave"]}.get(case, set())
        assert colors == expected, (case, colors ^ expected)
        assert (changed > 0) == (case not in ("original", "p2fx")), case
        if case == "mirror":
            second = json.loads(next((ui / "user").rglob("2.json")).read_bytes())
            palettes = [set(map(pair, item["changes"]["body"].values())) for item in (preset, second)]
            for frame in ("00012", "00037", "00064"):
                shot = load(actual[frame])
                for seat in (0, 1):
                    half = shot.crop((640 * seat, 180, 640 * (seat+1), 710))
                    pixels = {c for _, c in half.getcolors(half.width * half.height)}
                    assert palettes[seat] <= pixels and not palettes[1-seat] & pixels, (case, seat, frame)
            print("mirror: both seat palettes verified at frames 12, 37, 64")
        else:
            print(f"{case}: {changed}/30 changed frames, {len(colors)} verified color pairs")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", required=True)
    parser.add_argument("--baseline", type=Path, required=True, help="built and imported clean checkout")
    parser.add_argument("--out", type=Path, required=True, help="new evidence directory")
    parser.add_argument("--verify-only", action="store_true")
    args = parser.parse_args()
    out = args.out.resolve()
    if not args.verify_only:
        out.mkdir(parents=True)
        ui = out / "ui"
        data = ui / "user"
        for action in ("edit", "reload", "exchange"):
            run(args.godot, ROOT, ui, action, data, ["--" + action], editor=True)
        first = next(data.rglob("1.json"))
        assert {p.name for p in first.parent.glob("*.json")} == {"1.json", "2.json"}
        for case in ("reference", "original", "body", "fx", "p1", "mirror", "p2fx"):
            project = args.baseline if case == "reference" else ROOT
            user = data
            if case in ("body", "fx", "p2fx"):
                user = out / case / "user"
                slot = user / first.relative_to(data)
                slot.parent.mkdir(parents=True)
                preset = json.loads(first.read_bytes())
                bank = "body" if case == "body" else "wave"
                preset["changes"] = {bank: preset["changes"][bank]}
                slot.write_text(json.dumps(preset), encoding="utf-8")
            duel(args.godot, project, out, case, user)
    verify(out)


if __name__ == "__main__":
    main()
