"""Verify N2 captures from integration.py. No fighter images are written into the repository."""
from pathlib import Path
import argparse
import csv
import re

from PIL import Image, ImageChops


def load(folder):
    log = (folder / "output.log").read_text(encoding="utf8")
    assert not re.search("ERROR:|Exception:|sidecar ignored", log), folder
    return log.splitlines()


def rows(lines, kind):
    return [line for line in lines if line.startswith("[" + kind + "]")]


def clocks(lines, seat):
    for line in rows(lines, "CombatVisual"):
        info = dict(re.findall(r"(\w+)=(\S*)", line))
        if int(info["seat"]) == seat:
            yield info


def screenshots(folder):
    return {int(f.name[3:8]): f for f in folder.glob("ui-*.png")}


def frame(path):
    return int(path.stem.split("-")[-1]) if "state-" in path.stem else -1


def exact(f, g):
    assert f.read_bytes() == g.read_bytes(), (f, g)


def png(f):
    with Image.open(f) as image:
        assert image.size == (1280, 720)
        return image.convert("RGB")


def pair(root, a, b):
    left, right = load(root / a), load(root / b)
    for group in ("VisualAudit", "TrainingStep", "Palette", "MvpStage"):
        assert rows(left, group) == rows(right, group), (a, b, group)
    assert rows(left, "VisualAudit") and not list(clocks(left, 0))
    assert len(list(clocks(right, 1))) == len(rows(right, "VisualAudit"))
    before, after = screenshots(root / a), screenshots(root / b)
    common = sorted(before.keys() & after.keys())
    assert common and len(common) == min(len(before), len(after)), (a, b)
    print(a, b, "frames", len(rows(left, "VisualAudit")), "screens", len(common))
    for i in common:
        assert before[i].name == after[i].name
        assert ImageChops.difference(png(before[i]).crop((0, 0, 1280, 136)),
                                     png(after[i]).crop((0, 0, 1280, 136))).getbbox() is None, (b, i, "HUD")
    return right, before, after


def main(root):
    points = []
    for stage, first, restored, time in (("alley", 37, 67, 24), ("forest", 45, 66, 18)):
        lines, before, after = pair(root, stage + "-off", stage + "-on")
        assert all(int(c["age"]) == -1 for c in clocks(lines, 0))
        palette = {int(c["state"]): c for c in clocks(lines, 1)}
        active = [k for k, c in palette.items() if c["move"] != "-"]
        assert active == list(range(first, restored))
        assert {int(palette[k]["age"]) for k in active} == set(range(time))
        assert all(int(palette[k]["hp"]) == 908 for k in active)
        assert palette[first]["hitpause"] == "13"
        for k in active[1:]:
            age = int(palette[k-1]["age"]) + int(palette[k]["system"] != "True")
            assert int(palette[k]["age"]) == age
        available = set()
        for i in sorted(before.keys() & after.keys()):
            state = frame(before[i])
            available.add(state)
            if state >= restored:
                exact(before[i], after[i])
            x, y = png(before[i]), png(after[i])
            # Sample only exhibited I2 shades. White hit flashes can cover the
            # entire input shade, so a zero count is not a black pixel.
            # A bounding box on exact RGB avoids treating a moving character as a fixed swatch.
            key = (128, 45, 150)
            equal = [band.point([255 if value == component else 0 for value in range(256)])
                     for band, component in zip(x.split(), key)]
            mask = ImageChops.darker(ImageChops.darker(equal[0], equal[1]), equal[2])
            n = mask.histogram()[255]
            rgb = ""
            if n:
                low = Image.composite(y, Image.new("RGB", y.size, "white"), mask).getextrema()
                high = Image.composite(y, Image.new("RGB", y.size, "black"), mask).getextrema()
                if all(lo[0] == hi[1] for lo, hi in zip(low, high)):
                    rgb = "#%02X%02X%02X" % tuple(lo[0] for lo in low)
                if state >= restored:
                    assert rgb == "#802D96"
            c = palette[state]
            points.append([stage, state, c["tick"], c["hp"], c["hitpause"], c["system"], c["age"], n, rgb])
        assert set(range(40,82)) <= available
    with (root / "clock.csv").open("w", newline="") as f:
        out = csv.writer(f)
        out.writerow(["stage", "state", "committed_tick", "hp", "hitpause", "scripted", "age", "orchid_pixels", "single_RGB"])
        out.writerows(points)

    lines, before, after = pair(root, "switch-off", "switch-on")
    assert [s.split("id=")[1].split()[0] for s in rows(lines, "MvpStage")] == ["stage3d-alley", "stage3d-forest"]
    steps = [int(s.split()[1][6:]) for s in rows(lines, "TrainingStep") if "single=True" in s]
    assert steps == [44, 45]
    for shots in before, after:
        exact(shots[372], shots[381])
        exact(shots[390], shots[391])
    for i in after:
        if i >= 458:
            exact(before[i], after[i])
    lines, before, after = pair(root, "team-off", "team-on")
    assert [int(s.split("slot=")[-1]) for s in rows(lines, "Palette")] == [2,8,8,2,0,0]
    for i in before:
        exact(before[i], after[i])
    for i, slots in [(390, (2,8)), (702, (8,2)), (1055, (0,0))]:
        image = png(after[i])
        for seat in (0,1):
            region = image.crop((640*seat,240,640*(seat+1),690))
            count = {c:n for n,c in region.getcolors(region.width*region.height)}
            for slot, color in [(2,(53,235,201)), (8,(234,129,255))]:
                assert (count.get(color,0) > 100) == (slots[seat] == slot), (i,seat,color)
    lines, before, after = pair(root, "ko-off", "ko-on")
    for scope in ("1","2"):
        poses = [c for c in clocks(lines,1) if c["scope"] == scope]
        assert poses[0]["age"] == poses[-1]["age"] == "-1"
        assert max(int(c["state"]) - int(c["pose"]) for c in poses if c["pose"]) == 6
        assert all(c["ko"] == "True" for c in poses if c["pose"] and c["pose"] != c["state"])
    for i in (440,521,596,645,756):
        exact(before[i], after[i])
    lines, before, after = pair(root, "jump-off", "jump-on")
    assert max(int(c["ghosts"]) for c in clocks(lines, 0)) == 3
    for i in before:
        state = frame(before[i])
        if state >= 67:
            exact(before[i], after[i])
        elif 37 <= state < 67:
            # Body-only. No independent blend or light should affect the
            # opposite player on this specific I2 training input tape.
            assert not ImageChops.difference(png(before[i]), png(after[i])).crop((0,0,480,720)).getbbox()
    print("PASS")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("evidence", type=Path)
    main(parser.parse_args().evidence)
