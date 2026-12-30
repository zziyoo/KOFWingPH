"""Create a separate headless project with the repository's tiny test texture.

Use after dotnet build NewKOF.csproj. Supply a new destination outside the
checkout. This tests palette selection/binding, not Terry artwork or pixels.
"""
import argparse
from hashlib import sha256
import json
from pathlib import Path
from shutil import copy2, copytree
import subprocess

from PIL import Image


def build(source, target, godot):
    if target == source or source in target.parents:
        raise ValueError("Choose a new directory outside the source project")
    target.mkdir(parents=True)
    for item in ("project.godot", "icon.svg", "icon.svg.import"):
        copy2(source / item, target / item)
    for item in ("data", "scenes", "scripts", "tools/GodotUiAcceptance", ".godot/mono/temp/bin/Debug"):
        copytree(source / item, target / item)
    for item in ("tests/GodotTrainingAcceptance", "tests/GodotPaletteAcceptance"):
        copytree(source / item, target / item)
    if (source / ".godot/imported").is_dir():
        copytree(source / ".godot/imported", target / ".godot/imported")

    geom = source / "tests/fixtures/mugen/fixture"
    with Image.open(geom / "atlas-000.png") as image:
        raw = image.convert("RGBA").tobytes()
    rgba = b"".join(raw[i:i+4] if raw[i+3] else bytes(4) for i in range(0, len(raw), 4))
    visible = {rgba[i:i+3] for i in range(0, len(rgba), 4) if rgba[i+3]}
    assert visible == {bytes.fromhex("e6281e")}
    atlas_hash = sha256(rgba).hexdigest()
    sprite = json.loads((geom / "manifest.json").read_bytes())["sprites"][0]
    roster = json.loads((source / "data/roster.json").read_bytes())["characters"]
    for visual in sorted({x["visualId"] for x in roster if not x["hidden"]}):
        directory = target / "data/characters" / visual
        binding = (directory / "binding.json").read_bytes().replace(b"\r\n", b"\n")
        clips = json.loads(binding)["clips"]
        frame = dict(group=1, image=1, sprite_index=0, x=0, y=0, time=1, flip="")
        counts = {}
        for clip in clips.values():
            action = clip["action"]
            last = max(clip.get("firstFrame", 0), *clip.get("frameSchedule", [0]))
            counts[action] = max(counts.get(action, 1), last + 1)
        # Keep the stock no-art recovery timing. The optional "launch_AirTech"
        # pose is read by the game when constructing the combat roster.
        counts.pop(clips["launch_AirTech"]["action"], None)
        actions = [dict(action=action, loop_start=0, frames=[frame] * n)
                   for action, n in sorted(counts.items())]
        manifest = dict(format=1, localcoord=320, sprites=[sprite], actions=actions)
        raw_manifest = json.dumps(manifest, separators=(",", ":")).encode()
        (directory / "manifest.json").write_bytes(raw_manifest)
        copy2(geom / "atlas-000.png", directory / "atlas-000.png")
        bank = dict(id="body", effect=False, clip="idle", sprites=[0], colors={"1": "#E6281E"},
                    groups=[dict(label="Test", labelZh="测试", indices=[1])])
        asset = dict(schemaVersion=1, visualId=visual, manifestSha256=sha256(raw_manifest).hexdigest(),
                     bindingSha256=sha256(binding).hexdigest(), atlasSha256={"0": atlas_hash}, banks=[bank])
        (target / "data/palettes" / f"{visual}.json").write_bytes(json.dumps(asset).encode())
    subprocess.run([str(godot), "--headless", "--import", "--path", str(target)], check=True, timeout=240)


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--source", type=Path, default=Path(__file__).resolve().parents[2])
    p.add_argument("--project", type=Path, required=True)
    p.add_argument("--godot", type=Path, required=True)
    a = p.parse_args()
    build(a.source.resolve(), a.project.resolve(), a.godot.resolve())
