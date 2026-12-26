"""Validate and assemble same-input Godot frame captures. Keep output private."""
import argparse
import csv
import re
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFont

NAMES = ("ordinary", "body-final", "ember-final", "violet-final")
STATES = range(40, 82)


def read_case(folder):
    lines = (folder / "output.log").read_text("utf-8").splitlines()
    history = [s for s in lines if s.startswith("[VisualAudit]")]
    assert history and not any("ERROR:" in s or "sidecar ignored" in s for s in lines), folder
    clocks = {}
    for s in lines:
        if s.startswith("[CombatVisual]") and " seat=1 " in s:
            fields = dict(re.findall(r"(\w+)=(\S+)", s))
            clocks[int(fields["state"])] = fields
    return history, clocks


def font(size):
    for face in ("C:/Windows/Fonts/consola.ttf", "DejaVuSansMono.ttf"):
        try:
            return ImageFont.truetype(face, size)
        except OSError:
            pass
    return ImageFont.load_default(size=size)


def main(root, out):
    out.mkdir(parents=True, exist_ok=True)
    histories, clocks = zip(*(read_case(root / name) for name in NAMES))
    assert all(h == histories[0] for h in histories), "input or state divergence"
    assert any("frame=43 " in h and "Type = ProjectileHit" in h for h in histories[0])
    frames, rows = [], []
    for n in STATES:
        pics = []
        for name in NAMES:
            paths = list((root / name).glob(f"ui-*-state-{n:05}.png"))
            assert len(paths) == 1, (name, n)
            with Image.open(paths[0]) as pic:
                assert pic.size == (1280, 720)
                pics.append(pic.convert("RGB"))
        for i, restored in enumerate((75, 75, 66), start=1):
            diff = ImageChops.difference(pics[0], pics[i])
            assert not diff.crop((0, 0, 1280, 136)).getbbox(), ("HUD", n, i)
            if n >= restored:
                assert not diff.getbbox(), ("restore", n, i)
            if i == 1:
                assert not diff.crop((0, 0, 640, 720)).getbbox(), ("seat", n)
            c = clocks[i][n]
            rows.append([NAMES[i], n, c["tick"], c["hitpause"], c["system"], c["age"], c["hp"],
                         str(diff.getbbox() or "")])
        assert clocks[1][n] == clocks[2][n]
        # Full-resolution crops of world composites. No masking, rescaling or
        # sampled colors from a GIF. PNG and the separate readbacks are primary.
        tile = Image.new("RGB", (1360, 544), "#0e141d")
        draw = ImageDraw.Draw(tile)
        for i, (label, accent) in enumerate((("NORMAL", "#c6d5e7"), ("BODY / PALETTE", "#ffca85"),
                                              ("EMBER", "#ff904a"), ("VIOLET", "#c298ff"))):
            x = 8 + i * 338
            draw.rectangle((x, 8, x + 329, 10), fill=accent)
            draw.text((x + 5, 23), label, font=font(21), fill=accent)
            age = int(clocks[i][n]["age"]) if i else -1
            if i:
                draw.text((x + 322, 23), "OFF" if age < 0 else f"t {age:02}", anchor="ra",
                          font=font(21), fill="#f1f6fe")
            # Keep the same field of view for all four columns.
            tile.paste(pics[i].crop((790, 243, 1120, 671)), (x, 57))
        c = clocks[2][n]
        pause = "SYSTEM PAUSE" if c["system"] == "True" else ("HIT PAUSE " + c["hitpause"] if int(c["hitpause"]) else "STEP")
        draw.text((15, 502), f"STATE {n:03}   TICK {c['tick']}   /   {pause}   /   P2 HP {c['hp']}",
                  fill="#cad8e9", font=font(19))
        draw.text((1342, 502), "GODOT 4.7.2   +   VULKAN   /   120 ms per frame", anchor="ra",
                  fill="#8fa7bd", font=font(18))
        if n in (45, 48, 54, 63, 75):
            tile.save(out / f"compare-{n:02}.png")
        frames.append(tile.quantize(colors=256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE))
    frames[0].save(out / "impact.gif", save_all=True, append_images=frames[1:], duration=120,
                   loop=0, disposal=2, optimize=False)
    with Image.open(out / "impact.gif") as gif:
        assert gif.n_frames == len(STATES)
    with (out / "clock.csv").open("w", newline="", encoding="utf-8-sig") as f:
        writer = csv.writer(f)
        writer.writerow(("variant", "state", "tick", "hitpause", "system", "age", "hp", "difference_bbox"))
        writer.writerows(rows)
    print(f"{len(histories[0])} identical events/state log lines, {len(frames)} frames, {len(rows)} checks passed")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("captures", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    main(args.captures, args.output)
