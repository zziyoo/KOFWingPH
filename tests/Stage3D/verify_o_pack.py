"""Check the standalone O test export against the checkout and MIT conversion manifest."""
import argparse
import hashlib
import json
import mmap
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from check_windows_super_sparks import read_directory


def digest(data):
    return hashlib.sha256(data).hexdigest()


def inspect(pack, conversion):
    entries = read_directory(pack)

    def read(key):
        pos, size, signature, flags = entries[key]
        data = pack[pos:pos + size]
        if flags or hashlib.md5(data, usedforsecurity=False).digest() != signature:
            raise ValueError(f"Invalid PCK payload {key}")
        return data

    # Godot stores one newline per compiled C# resource to preserve scene references.
    for path in entries:
        key = path.lower()
        if (key.startswith(("local-mugen/", "data/imported-characters/", "tools/", "docs/", "tests/", "core/"))
                or key.endswith((".sff", ".def", ".snd", ".zip", ".7z", ".rar", ".air", ".cns", ".cmd",
                                 ".csproj", "/ember.json", "/violet.json", "/source-previews.json"))
                or "wheel" in key
                or (key.endswith(".cs") and read(path) != b"\n")):
            raise ValueError(f"Unexpected resource {path}")
        read(path)
    third = "data/stages/stage3d-third-heights.json"
    checkout = {p.relative_to(ROOT).as_posix() for p in (ROOT / "data/stages").glob("*.json")}
    actual = {p for p in entries if p.startswith("data/stages/") and p.endswith(".json")}
    if actual != checkout | {third}:
        raise ValueError(f"Stage set changed: {actual ^ (checkout | {third})}")
    if conversion["localPreviewOnly"] or digest(read(third)) != conversion["outputSha256"]["descriptor"]:
        raise ValueError("Third Heights descriptor does not match reviewed export")
    review = json.loads((ROOT / "tools/Stage3D/ikemen/third-heights.json").read_bytes())
    if (review["license"] != "MIT" or
            any(conversion["inputSha256"][k] != v for k, v in review["sha256"].items())):
        raise ValueError("Wrong conversion input")
    roster = json.loads(read("data/roster.json"))["characters"]
    fighters = [row["fighterPath"].removeprefix("res://") for row in roster if not row["hidden"]]
    for path in sorted(checkout | set(fighters) | {"data/roster.json", "THIRD_PARTY_NOTICES.txt"}):
        if (ROOT / path).read_bytes() != read(path):
            raise ValueError(f"Changed data in export {path}")
    scenes = []
    for stage in sorted(actual):
        descriptor = json.loads(read(stage))
        if "stage3d" not in descriptor:
            continue
        for asset in (descriptor["stage3d"]["scene"], descriptor["thumbnail"]):
            metadata = read(asset.removeprefix("res://") + ".import").decode("utf-8")
            target, = [s.split('"')[1] for s in metadata.splitlines() if s.startswith('path="res://')]
            if not read(target.removeprefix("res://")):
                raise ValueError(f"Empty import {asset}")
        scenes.append(descriptor["stageId"])
    return dict(pckEntries=len(entries), allEntriesVerified=True, stageCount=len(actual),
                stages3D=scenes, rosterSha256=digest(read("data/roster.json")),
                visible=[row["fighterId"] for row in roster if not row["hidden"]],
                visibleFighterDataMatches=True, thirdHeightsDescriptorSha256=digest(read(third)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("conversion", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    with (args.folder / "NewKOF.pck").open("rb") as file, mmap.mmap(file.fileno(), 0, access=mmap.ACCESS_READ) as pack:
        report = inspect(pack, json.loads(args.conversion.read_bytes()))
    paths = ["NewKOF.exe", "NewKOF.pck", "THIRD_PARTY_NOTICES.txt",
             "data_NewKOF_windows_x86_64/NewKOF.dll", "data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll"]
    report["sha256"] = {p: digest((args.folder / p).read_bytes()) for p in paths}
    if report["sha256"]["THIRD_PARTY_NOTICES.txt"] != digest((ROOT / "THIRD_PARTY_NOTICES.txt").read_bytes()):
        raise ValueError("Different license notice next to the executable")
    args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
