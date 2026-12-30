"""Generate a synthetic sprite overlay for an isolated first-move test copy.

From the source root run python -B make_fixture.py <new-overlay-directory>.
Only copy its data/ tree into a disposable, art-free checkout before Godot
import. The 4x4 atlas and synthetic AIR are path coverage, never visual evidence.
"""
import argparse
import json
import shutil
from pathlib import Path


def manifest(binding):
    clips = binding["clips"]
    counts = {}
    for clip in clips.values():
        action = clip["action"]
        last = max(clip.get("firstFrame", 0), clip.get("lastFrame", 0),
                   *clip.get("frameSchedule", []))
        counts[action] = max(counts.get(action, 8), last + 1)
    # This AIR duration is read by managed recovery. Keep the exact no-art
    # fallback of PlayerHitRecovery (28 ticks), including the firstFrame offset.
    roll = clips["launch_AirTech"]
    counts[roll["action"]] = roll["firstFrame"] + 14
    frame = dict(group=1, image=1, sprite_index=0, time=2, y=0)
    actions = [
        dict(action=action, loop_start=0, frames=[
            dict(frame, x=i % 2, flip="H" if i % 2 else "") for i in range(count)
        ]) for action, count in sorted(counts.items())
    ]
    sprite = dict(origin_x=2, origin_y=4, region=dict(page=0, x=0, y=0, w=4, h=4))
    return dict(format=1, localcoord=320, sprites=[sprite], actions=actions)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("overlay", type=Path)
    parser.add_argument("--source", type=Path, default=Path.cwd())
    args = parser.parse_args()
    atlas = args.source / "tests/fixtures/mugen/fixture/atlas-000.png"
    args.overlay.mkdir(parents=True, exist_ok=False)
    for mode in ("default", "mode2"):
        visual = f"terry98-mvp-d-{mode}"
        relative = Path("data/characters") / visual
        binding = json.loads((args.source / relative / "binding.json").read_text(encoding="utf-8"))
        result = manifest(binding)
        folder = args.overlay / relative
        folder.mkdir(parents=True)
        (folder / "manifest.json").write_text(
            json.dumps(result, separators=(",", ":")) + "\n", encoding="utf-8")
        shutil.copyfile(atlas, folder / "atlas-000.png")
        print(f"{visual}: {len(binding['clips'])} clips, {len(result['actions'])} synthetic actions")


if __name__ == "__main__":
    main()
