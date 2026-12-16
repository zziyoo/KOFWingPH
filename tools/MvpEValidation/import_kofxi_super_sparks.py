
"""Build internal-only NewKOF atlases from the user's 18-frame KOF XI palette sets."""
import argparse
from pathlib import Path
from PIL import Image

COLORS = {"Super Sparks": "blue-violet", "Super Sparks Red": "red", "Super Sparks Gold": "gold"}
COUNT, COLUMNS, WIDTH, HEIGHT = 18, 6, 288, 144


def indexed_frames(folder):
    frames = {}
    for path in folder.glob("*.png"):
        index = int(path.stem.rsplit("_", 1)[-1])
        if index in frames:
            raise ValueError(f"{folder}: duplicate frame {index}")
        with Image.open(path) as source:
            frames[index] = source.convert("RGBA")
    if sorted(frames) != list(range(COUNT)):
        raise ValueError(f"{folder}: expected frames 0 through 17")
    for frame in frames.values():
        if frame.width > WIDTH or frame.height > HEIGHT:
            raise ValueError(f"{folder}: frame exceeds atlas cell")
    return frames


def build(source, destination):
    variants = {c: indexed_frames(source / d) for d, c in COLORS.items()}
    original = variants["blue-violet"]
    for color, frames in variants.items():
        if any(im.size != original[i].size or im.getchannel("A").tobytes() !=
               original[i].getchannel("A").tobytes() for i, im in frames.items()):
            raise ValueError(f"{color}: source size/alpha differs from the original")
    destination.mkdir(parents=True, exist_ok=True)
    for color, frames in variants.items():
        sheet = Image.new("RGBA", (COLUMNS * WIDTH, (COUNT // COLUMNS) * HEIGHT))
        for i, frame in frames.items():
            x = i % COLUMNS * WIDTH + (WIDTH - frame.width) // 2
            y = i // COLUMNS * HEIGHT + (HEIGHT - frame.height) // 2
            # No mask: keep the supplied transparency and RGB exactly, without compositing.
            sheet.paste(frame, (x, y))
        path = destination / (color + ".png")
        sheet.save(path, optimize=True)
        with Image.open(path) as readback:
            for i, frame in frames.items():
                x = i % COLUMNS * WIDTH + (WIDTH - frame.width) // 2
                y = i // COLUMNS * HEIGHT + (HEIGHT - frame.height) // 2
                assert readback.crop((x, y, x + frame.width, y + frame.height)).tobytes() == frame.tobytes()
        print(f"{path.name}: {COUNT} unchanged RGBA frames verified")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("--out", type=Path, default=Path(__file__).resolve().parents[2] /
                        "data/effects/kofxi-super-sparks")
    args = parser.parse_args()
    build(args.source, args.out)

