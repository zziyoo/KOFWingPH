"""Measure full GIF composites and project two SHA-pinned R17 HitDefs on swatches.

Only CNS and AIR text metadata is read from the local archives.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
from pathlib import Path
import re
from statistics import median
from zipfile import ZipFile

from PIL import Image, ImageDraw, ImageSequence

from study import Study, write_study


REFERENCE = "b0c38525ec192008de5e91135bfa5f17c6eaa6068ad1af1824ec3c089bcf8f8f"
R17 = Path(__file__).resolve().parents[2] / "docs/r17/sources"


def measure(reference: Path, out: Path) -> None:
    """Boxes are tied to one particular GIF. Never infer a palette from them."""
    if hashlib.sha256(reference.read_bytes()).hexdigest() != REFERENCE:
        raise ValueError("These measurement windows belong to a different GIF.")
    out.mkdir(parents=True, exist_ok=True)
    with Image.open(reference) as gif, (out / "reference.csv").open(
            "w", encoding="utf8", newline="") as handle:
        w, h = gif.size
        sheet = Image.new("RGB", (5 * w, 5 * (h + 16)))
        writer = csv.writer(handle)
        writer.writerow(("frame", "start_ms", "duration_ms", "dx", "front_rgb",
                         "head_rgb", "torso_rgb", "leg_rgb", "front_y50", "head_y50",
                         "torso_y50", "leg_y50", "ribbon_count"))
        start = 0
        for i, frame in enumerate(ImageSequence.Iterator(gif)):
            duration = frame.info["duration"]
            image = frame.convert("RGB")
            x, y = (i % 5) * w, (i // 5) * (h + 16)
            sheet.paste(image, (x, y))
            ImageDraw.Draw(sheet).text((x + 4, y + h), f"{i}  |  {start}  + {duration} ms")
            dx = 16 if i < 3 else 0

            def sample(x, y):
                return bytes(image.getpixel((x + dx, y))).hex().upper()

            def levels(x, y, width, height):
                for v in range(y, y + height):
                    for u in range(x + dx, x + dx + width):
                        r, g, b = image.getpixel((u, v))
                        yield (299 * r + 587 * g + 114 * b) / 1000

            writer.writerow((i, start, duration, dx, sample(275, 170), sample(305, 105),
                             sample(312, 125), sample(315, 193),
                             int(median(levels(271, 158, 10, 14))),
                             int(median(levels(303, 103, 7, 8))),
                             int(median(levels(306, 123, 8, 16))),
                             int(median(levels(314, 193, 5, 9))),
                             sum(v > 110 for v in levels(287, 82, 14, 16))))
            start += duration
        sheet.save(out / "sheet.png")


def read_lines(archives: Path, fighter: str, filename: str) -> list[str]:
    info = json.loads((R17 / f"{fighter}.json").read_text(encoding="utf8"))
    path = archives / info["archive"]
    with path.open("rb") as file:
        if hashlib.file_digest(file, "sha256").hexdigest() != info["archiveSha256"]:
            raise ValueError(f"Expected the R17 source for {fighter}.")
        with ZipFile(file) as archive:
            member, = (m for m in archive.namelist() if m.split("/")[-1] == filename)
            return [line.decode("latin1") for line in archive.read(member).splitlines()]


def write_timings(archives: Path, out: Path) -> None:
    """Read durations only. An AIR pass need not equal an object's lifetime."""
    sites = (("kyo-orochi", "Kyo-98.air", {1105, 1110, 1115, 4020, 4120}),
             ("krizalid", "krizalid_N.air", {3510, 7015, 7025, 7300, 7305, 7310}))
    with (out / "timings.csv").open("w", encoding="utf8", newline="") as handle:
        writer = csv.writer(handle)
        writer.writerow(("file", "action", "element", "source_line", "start", "duration"))
        for fighter, filename, actions in sites:
            lines = read_lines(archives, fighter, filename)
            action = None
            for i, line in enumerate(lines, 1):
                line = line.split(";", 1)[0].strip().lower()
                match = re.match(r"\[\s*begin\s+action\s+(-?\d+)", line)
                if match:
                    action = int(match[1])
                    tick, element = 0, 0
                elif action in actions and re.match(r"^-?\d+\s*,\s*-?\d+", line):
                    duration = int(line.split(",")[4])
                    element += 1
                    writer.writerow((filename, action, element, i, tick, duration))
                    if duration < 0:
                        action = None
                    else:
                        tick += duration


def read_site(archives: Path, fighter: str, filename: str, first: int, last: int,
              label: str, accent: str) -> Study:
    """Check only the two documented HitDef sites. No general CNS parsing."""
    lines = read_lines(archives, fighter, filename)
    site = [line.split(";", 1)[0].strip().lower() for line in lines[first-1:last]]
    if not any(re.fullmatch(r"type\s*=\s*hitdef", line) for line in site):
        raise ValueError("No HitDef at the pinned location")
    params = {}
    for line in site:
        if line.startswith("palfx."):
            key, value = line.split("=", 1)
            key = key.strip().removeprefix("palfx.")
            if key in params:
                raise ValueError(f"Repeated field at site {first}")
            params[key] = tuple(int(x) for x in value.split(","))
    return Study(label, params["time"][0], params["add"], params["mul"], params["sinadd"],
                 params.get("color", (256,))[0], bool(params["invertall"][0]), accent)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("--gif", type=Path)
    parser.add_argument("--archives", type=Path)
    options = parser.parse_args()
    if options.gif:
        measure(options.gif, options.out)
    if options.archives:
        kyo = read_site(options.archives, "kyo-orochi", "Kyo-98-S.cns", 276, 306,
                        "R17   /   1105", "ffb453")
        kriz = read_site(options.archives, "krizalid", "krizalid_N3.cns", 1834, 1866,
                         "R17   /   3510", "ffb453")
        write_study(options.out, "r17", (kyo, kriz))
        write_timings(options.archives, options.out)
