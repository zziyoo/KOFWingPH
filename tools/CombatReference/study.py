"""Render two original PalFX studies on geometric swatches. No fighter assets.

Pass a directory *outside the repository* for all local artifacts.
"""
from __future__ import annotations

import argparse
import csv
import math
from dataclasses import dataclass
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


RGB = tuple[int, int, int]
SWATCHES = ("171721", "38314b", "615375", "9787af", "ccbcdc", "f7eee7")


@dataclass(frozen=True)
class Study:
    name: str
    duration: int
    add: RGB
    mul: RGB
    sinadd: tuple[int, int, int, int]
    color: int
    invert: bool
    accent: str


ORIGINALS = (
    Study("EMBER", 24, (26, 5, 0), (332, 182, 74), (22, 12, 5, 12), 42, False, "ffb453"),
    Study("VIOLET", 18, (18, 1, 36), (196, 108, 337), (14, 8, 28, 9), 32, False, "c598ff"),
)


def sample(study: Study, rgb: RGB, age: int) -> RGB:
    """Bounded projection of the static parameter sets used by these studies."""
    if age < 0 or age >= study.duration:
        return rgb
    if study.invert:
        rgb = tuple(255 - n for n in rgb)
    gray = sum(rgb) / 3
    period = study.sinadd[3]
    assert period > 2
    wave = math.sin(2 * math.pi * (age % period) / period)
    result = []
    for channel, bias, gain, amp in zip(rgb, study.add, study.mul, study.sinadd[:3]):
        n = gray + (channel - gray) * study.color / 256
        n = (n + bias + int(wave * amp)) * gain / 256
        result.append(min(255, max(0, round(n))))
    return tuple(result)


def write_study(out: Path, name: str, studies: tuple[Study, ...]) -> None:
    """Draw every tick independently. The GIF holds ticks for inspection."""
    out.mkdir(exist_ok=True, parents=True)
    frames = []
    label = ImageFont.load_default(size=17)
    small = ImageFont.load_default(size=13)
    total = max(s.duration for s in studies)
    with (out / f"{name}.csv").open("w", encoding="utf8", newline="") as handle:
        writer = csv.writer(handle)
        writer.writerow(("study", "age", "enabled", *SWATCHES))
        for age in range(-1, total + 1):
            im = Image.new("RGB", (676, 338), "#0c101c")
            draw = ImageDraw.Draw(im)
            draw.text((24, 19), "PALFX    /    BODY ONLY", "#eadfd5", label)
            draw.text((648, 19), f"TICK    {age:03d}", "#e4e7fb", label, anchor="ra")
            for row, fx in enumerate(studies):
                y = 62 + row * 128
                draw.text((24, y), fx.name, "#" + fx.accent, label)
                active = 0 <= age < fx.duration
                status = f"ACTIVE   {age + 1} / {fx.duration}" if active else "ORIGINAL"
                draw.text((650, y), status, "#a3acbd", small, anchor="ra")
                colors = []
                for i, swatch in enumerate(SWATCHES):
                    before = bytes.fromhex(swatch)
                    after = sample(fx, tuple(before), age)
                    x = 24 + i * 105
                    draw.rectangle((x, y + 26, x + 100, y + 76), fill=after)
                    draw.rectangle((x, y + 78, x + 100, y + 84), fill=tuple(before))
                    color = bytes(after).hex().upper()
                    draw.text((x, y + 91), "#" + color, "#d2d7e1", small)
                    colors.append(color)
                writer.writerow((fx.name, age, int(active), *colors))
            frames.append(im)
    frames[0].save(out / f"{name}.gif", save_all=True, append_images=frames[1:], loop=0,
                   duration=[520, *([100] * total), 720], optimize=False)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    write_study(parser.parse_args().out, "original", ORIGINALS)
