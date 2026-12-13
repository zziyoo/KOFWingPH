"""Repair the verified Training HD sprite-axis omission without rescaling artwork."""
import argparse
import hashlib
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/MvpAImport"))
from import_stage import SffV2, parse_sections, section_dict, numbers


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    options = parser.parse_args()
    path = ROOT / "data/stages/training-hd.json"
    stage = json.loads(path.read_text(encoding="utf-8-sig"))
    source = ROOT / stage["source"]
    assert hashlib.sha256(source.read_bytes()).hexdigest() == stage["sourceSha256"]
    sections = parse_sections(source.read_text(encoding="latin-1"))
    bgdef = next(section_dict(lines) for name, lines in sections if name.lower() == "bgdef")
    sff_path = source.parent / bgdef["spr"]
    assert hashlib.sha256(sff_path.read_bytes()).hexdigest() == stage["sffSha256"]
    axes = {(h[1], h[2]): (h[5], h[6]) for h in SffV2(sff_path.read_bytes()).headers()}
    definitions = {name: section_dict(lines) for name, lines in sections}
    changes = []
    for layer in stage["layers"]:
        definition = definitions[layer["name"]]
        group, image = map(int, numbers(definition["spriteno"], 2))
        ox, oy = axes[(group, image)]
        x, y = numbers(definition.get("start", "0,0"), 2)
        desired = [x + stage["localCoord"][0]/2 - ox, y-oy]
        if layer["start"] != desired:
            changes.append(f"{layer['name']}: {layer['start']} -> {desired}")
            layer["start"] = desired
    if options.write and changes:
        path.write_text(json.dumps(stage, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print("\n".join(changes) if changes else "0 changes")


if __name__ == "__main__":
    main()
