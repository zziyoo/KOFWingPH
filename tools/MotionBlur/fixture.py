"""Make new test banks outside the checkout. Run from the source root."""
from pathlib import Path
import argparse
import json
import sys
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "FirstMove"))
from make_fixture import manifest


def sheet():
    # Synthetic RGBA test mask. Green guard band, transparent 24x36 cell,
    # half-opacity edge, palette key and two separated narrow columns.
    mask = Image.new("RGBA", (32, 44), "#00ff00ff")
    mask.paste((0, 0, 0, 0), (4, 4, 28, 40))
    mask.paste("#ffcb57ff", (10, 4, 22, 13))
    mask.paste("#262441ff", (10, 8, 22, 9))
    mask.paste("#fd484880", (6, 14, 7, 28))
    mask.paste("#fd4848ff", (7, 14, 25, 28))
    for x in (8, 19):
        mask.paste("#5248adff", (x, 28, x+6, 38))
        mask.paste("#fffaf0ff", (x, 38, x+6, 40))
    return mask


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    dst = parser.parse_args().output
    dst.mkdir(parents=True, exist_ok=False)
    for mode in ("default", "mode2"):
        path = Path("data/characters") / f"terry98-mvp-d-{mode}"
        bank = manifest(json.loads((path / "binding.json").read_bytes()))
        bank["sprites"][0].update(origin_x=12, origin_y=36, region=dict(page=0, x=4, y=4, w=24, h=36))
        (dst / path).mkdir(parents=True)
        (dst / path / "manifest.json").write_text(json.dumps(bank), encoding="utf8")
        sheet().save(dst / path / "atlas-000.png")
