"""Crop select/HUD portraits and a full-body standee from the imported Terry atlas.

The imported character atlas is third-party material generated locally under
data/imported-characters (git ignored). These crops are internal-test assets and are
recorded in docs/MVP_A_REFERENCE.md; they are not a public redistribution grant.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]


def find(manifest, group, image):
    for sprite in manifest['sprites']:
        if sprite['group'] == group and sprite['image'] == image:
            return sprite
    raise KeyError(f'{group},{image} missing')


def crop(source_dir: Path, sprite, out: Path, pad: int = 0):
    page = spr_region = sprite['region']
    atlas = Image.open(source_dir / f"atlas-{page['page']:03d}.png").convert('RGBA')
    box = (spr_region['x'], spr_region['y'], spr_region['x'] + spr_region['w'], spr_region['y'] + spr_region['h'])
    image = atlas.crop(box)
    bbox = image.getbbox()
    if bbox is not None:
        image = image.crop(bbox)
    if pad:
        image = ImageOps_expand(image, pad)
    out.parent.mkdir(parents=True, exist_ok=True)
    image.save(out)
    return image.size


def ImageOps_expand(image, pad):
    from PIL import ImageOps
    return ImageOps.expand(image, border=pad, fill=(0, 0, 0, 0))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path,
                        default=ROOT / 'data' / 'imported-characters' / 'terry98-stage33-mode2')
    parser.add_argument('--out', type=Path, default=ROOT / 'data' / 'ui')
    parser.add_argument('--prefix', default='terry')
    args = parser.parse_args()
    manifest = json.loads((args.source / 'manifest.json').read_text(encoding='utf-8'))
    portrait = find(manifest, 9000, 1)
    full = find(manifest, 1, 0)
    sizes = {
        'portrait': crop(args.source, portrait, args.out / f'{args.prefix}-portrait.png'),
        'full': crop(args.source, full, args.out / f'{args.prefix}-full.png'),
    }
    print(json.dumps(sizes, indent=2))


if __name__ == '__main__':
    main()
