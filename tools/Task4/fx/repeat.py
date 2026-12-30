"""Measure repeated OpenGL alley readbacks with the same control trajectory."""
import argparse
import csv
from pathlib import Path

from PIL import ImageChops

from verify import changed, check, digest, max_band, read, validate


def main(first, second, path):
    api, stage = "gl_compatibility", "stage3d-alley"
    dirs = [p / api / stage / "control" for p in (first, second)]
    a, b = (validate(folder, api, stage, "control") for folder in dirs)
    check(a[0] == b[0] and a[2]["traceSha256"] == b[2]["traceSha256"], "Different control inputs or poses")
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(["label", "round", "state", "changed", "maxChannel", "top136Changed",
                         "firstPngSHA256", "repeatPngSHA256"])
        for label, row in a[1].items():
            images = [d / f"{label}.png" for d in dirs]
            delta = max_band(ImageChops.difference(*(read(p) for p in images)))
            writer.writerow([label, row["round"], row["frame"], changed(delta), delta.getextrema()[1],
                             changed(delta.crop((0, 0, 1280, 136))),
                             *(digest(p.read_bytes()) for p in images)])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("first", type=Path)
    parser.add_argument("second", type=Path)
    parser.add_argument("csv", type=Path)
    args = parser.parse_args()
    main(args.first, args.second, args.csv)
