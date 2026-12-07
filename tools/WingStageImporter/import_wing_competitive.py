"""Convert KOF Wing competitive stage SWFs into NewKOF stage assets.

Read-only on the Wing package. Each competitive SWF contains one arena bitmap
(DefineBits JPEG) referenced by a shape fill; AS2 only scrolls/zooms it. The
importer extracts that bitmap, records hashes, writes a Godot stage JSON with a
world-fixed background layer, and renders a HUD-free thumbnail.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path

from PIL import Image

import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
from swf_timeline import Swf

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_SOURCE = Path('C:/Users/32360/Desktop/wingEX1.2前瞻版_拆分版/'
                      'WingEX1.2_Flash闭包版_多模式测试版/stage/competitive')
STAGES = {
    '双龙之塔.swf': ('twin-dragon-tower', '双龙之塔', 0.645),
    '寂静花园.swf': ('silent-garden', '寂静花园', 0.66),
    '终焉之间.swf': ('final-chamber', '终焉之间', 0.66),
    '冰墓.swf': ('ice-tomb', '冰墓', 0.655),
    '城门外.swf': ('castle-gate', '城门外', 0.65),
    '东方实验室.swf': ('east-lab', '东方实验室', 0.66),
}
WORLD_WIDTH = 900
PLAY_HALF = 220
LOCAL_COORD = [320, 240]
SCREEN_EDGE = 15
VIEW_WIDTH = 290 * 16 / 9


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def arena_image(swf: Swf) -> tuple[int, Image.Image]:
    if not swf.bitmap_images:
        raise ValueError('no bitmap characters')
    char = max(swf.bitmap_images, key=lambda c: swf.bitmap_images[c].width * swf.bitmap_images[c].height)
    return char, swf.bitmap_images[char]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, default=DEFAULT_SOURCE)
    parser.add_argument('--stages', type=Path, default=ROOT / 'data' / 'stages')
    parser.add_argument('--only', nargs='*', help='stage file names to import')
    args = parser.parse_args()
    names = args.only or list(STAGES)
    sizes = {}
    for name in names:
        if name not in STAGES:
            raise SystemExit(f'unknown sample stage: {name}')
        slug, display, floor = STAGES[name]
        source = args.source / name
        swf = Swf(source)
        char, image = arena_image(swf)
        if image.mode != 'RGB':
            image = image.convert('RGB')
        scale = WORLD_WIDTH / image.width
        world_height = max(1, round(image.height * scale))
        # StageVisualLayer draws textures 1:1 at worldScale; bake the world size here.
        image = image.resize((WORLD_WIDTH, world_height), Image.LANCZOS)
        floor_px = image.height * floor
        top = 155 - floor_px
        out = args.stages / 'assets' / f'wing-{slug}'
        out.mkdir(parents=True, exist_ok=True)
        bg = out / 'bg.png'
        image.save(bg, optimize=True)
        thumb_dir = args.stages / 'thumbs'
        thumb_dir.mkdir(parents=True, exist_ok=True)
        thumb = image.crop((0, int(image.height * 0.14), image.width, image.height))
        target_ratio = 16 / 9
        if thumb.width / thumb.height > target_ratio:
            width = int(thumb.height * target_ratio)
            left = (thumb.width - width) // 2
            thumb = thumb.crop((left, 0, left + width, thumb.height))
        else:
            height = int(thumb.width / target_ratio)
            top_crop = thumb.height - height
            thumb = thumb.crop((0, top_crop, thumb.width, thumb.height))
        thumb.thumbnail((640, 360), Image.LANCZOS)
        thumb_path = thumb_dir / f'wing-{slug}.png'
        thumb.save(thumb_path, optimize=True)
        bound = PLAY_HALF - (LOCAL_COORD[0] // 2 - SCREEN_EDGE)
        data = {
            'schemaVersion': 1,
            'stageId': f'wing-{slug}',
            'displayName': display,
            'name': display,
            'author': 'KOF Wing competitive stage (internal) / NewKOF',
            'source': f'local KOF Wing competitive SWF: {name}',
            'sourceSha256': sha256(source),
            'sffSha256': hashlib.sha256(bg.read_bytes()).hexdigest(),
            'localCoord': LOCAL_COORD,
            'worldScale': 1.0,
            'zOffset': 155,
            'startZoom': 1,
            'camera': {'startX': 0, 'startY': 0, 'boundLeft': -bound, 'boundRight': bound,
                       'boundHigh': -76, 'boundLow': 0, 'verticalFollow': 0.2,
                       'floorTension': 0, 'tension': 50},
            'player': {'p1StartX': -70, 'p1StartY': 0, 'p1Facing': 1,
                       'p2StartX': 70, 'p2StartY': 0, 'p2Facing': -1},
            'bounds': {'left': -1000, 'right': 1000, 'screenLeft': SCREEN_EDGE, 'screenRight': SCREEN_EDGE},
            'playBounds': {'left': -PLAY_HALF, 'right': PLAY_HALF},
            'layers': [{
                'name': 'BG', 'layer': 0,
                'start': [round(160 - WORLD_WIDTH / 2, 3), round(top, 3)],
                'delta': [1, 1], 'tile': [0, 0], 'tileSpacing': [0, 0],
                'trans': 'none', 'alpha': [256, 0], 'mask': 0, 'type': 'normal',
                'sprite': f'res://data/stages/assets/wing-{slug}/bg.png',
            }],
            'thumbnail': f'res://data/stages/thumbs/wing-{slug}.png',
            'unsupported': [
                'AS2 scroll zoom controllers are not executed; one bitmap is world-fixed.',
                'Compatibility: static composite (single original arena bitmap, no layered parallax).',
                'Baked HUD band is kept above the battle viewport, not cropped from the texture.',
            ],
            'importedBitmap': {'charId': char, 'width': image.width, 'height': image.height,
                               'floorFraction': floor, 'scale': round(scale, 6),
                               'worldHeight': world_height, 'worldTop': round(top, 3)},
        }
        path = args.stages / f'wing-{slug}.json'
        path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
        sizes[slug] = (image.size, bg.stat().st_size, thumb.size)
        print(f'{name} -> {path.name} bitmap {image.size} char {char} '
              f'floor {floor} top {top:.1f} png {bg.stat().st_size // 1024} KiB')
    print(json.dumps(sizes, ensure_ascii=False))


if __name__ == '__main__':
    main()
