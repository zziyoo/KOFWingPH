"""Build the two Wing-style static stages from the committed UI backgrounds.

Inputs: data/ui/wing/title-galaxy.png and menu-gears.png (SWF bitmap extracts).
Outputs: data/stages/wing-galaxy.json / wing-gears.json, stage assets and thumbs.
The result is presentation-only; it does not claim to be an original multi-layer BG.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def wide(src: Image.Image, w: int = 1200, h: int = 680) -> Image.Image:
    scale = max(w / src.width, h / src.height)
    im = src.resize((int(src.width * scale) + 1, int(src.height * scale) + 1), Image.LANCZOS)
    left = (im.width - w) // 2
    top = (im.height - h) // 2
    return im.crop((left, top, left + w, top + h))


def floor_strip(w: int = 1200, h: int = 70) -> Image.Image:
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)
    for y in range(h):
        alpha = int(230 * (1 - y / h) ** 1.4)
        shade = int(18 + 28 * (1 - y / h))
        draw.line([(0, y), (w, y)], fill=(shade, shade + 4, shade + 10, alpha))
    draw.line([(0, 2), (w, 2)], fill=(255, 214, 120, 150), width=2)
    draw.line([(0, 8), (w, 8)], fill=(120, 90, 50, 90), width=1)
    return im


def make_stage(stage_id: str, title: str, source: Path, camera_bound: int, bgm: str):
    out = ROOT / "data" / "stages" / "assets" / stage_id
    out.mkdir(parents=True, exist_ok=True)
    bg = wide(Image.open(source).convert("RGB"))
    bg.save(out / "bg.png")
    floor_strip().save(out / "floor.png")
    thumb = ROOT / "data" / "stages" / "thumbs"
    thumb.mkdir(parents=True, exist_ok=True)
    bg.resize((300, 169), Image.LANCZOS).save(thumb / f"{stage_id}.png")
    doc = {
        "schemaVersion": 1,
        "stageId": stage_id,
        "displayName": title,
        "name": title,
        "author": "KOF Wing asset (internal) / NewKOF",
        "source": "local KOF Wing UI background (internal test)",
        "sourceSha256": sha256(out / "bg.png"),
        "sffSha256": sha256(out / "bg.png"),
        "localCoord": [320, 240],
        "worldScale": 1.0,
        "zOffset": 204,
        "startZoom": 1,
        "camera": {
            "startX": 0, "startY": 0,
            "boundLeft": -camera_bound, "boundRight": camera_bound,
            "boundHigh": -76, "boundLow": 0,
            "verticalFollow": 0.2, "floorTension": 0, "tension": 50,
        },
        "player": {
            "p1StartX": -70, "p1StartY": 0, "p1Facing": 1,
            "p2StartX": 70, "p2StartY": 0, "p2Facing": -1,
        },
        "bounds": {"left": -1000, "right": 1000, "screenLeft": 15, "screenRight": 15},
        "playBounds": {"left": -camera_bound - 145, "right": camera_bound + 145},
        "layers": [
            {
                "name": "BG", "layer": 0, "start": [-600, -120], "delta": [0.92, 0.92],
                "tile": [0, 0], "tileSpacing": [0, 0], "trans": "none",
                "alpha": [256, 0], "mask": 0, "type": "normal",
                "sprite": f"res://data/stages/assets/{stage_id}/bg.png",
            },
            {
                "name": "Floor", "layer": 1, "start": [-600, 204], "delta": [1, 1],
                "tile": [0, 0], "tileSpacing": [0, 0], "trans": "none",
                "alpha": [256, 0], "mask": 0, "type": "normal",
                "sprite": f"res://data/stages/assets/{stage_id}/floor.png",
            },
        ],
        "thumbnail": f"res://data/stages/thumbs/{stage_id}.png",
        "bgm": bgm,
        "unsupported": [],
    }
    file_name = "00-wing-galaxy.json" if stage_id == "wing-galaxy" else "01-wing-gears.json"
    (ROOT / "data" / "stages" / file_name).write_text(
        json.dumps(doc, indent=2) + "\n", encoding="utf-8")
    print(stage_id, doc["sourceSha256"][:16])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--galaxy", type=Path, default=ROOT / "data/ui/wing/title-galaxy.png")
    parser.add_argument("--gears", type=Path, default=ROOT / "data/ui/wing/menu-gears.png")
    args = parser.parse_args()
    make_stage("wing-galaxy", "Stellar Arena", args.galaxy, 220,
               "res://data/audio/bgm/wing-galaxy.mp3")
    make_stage("wing-gears", "Violet Gear City", args.gears, 180,
               "res://data/audio/bgm/wing-gears.mp3")


if __name__ == "__main__":
    main()
