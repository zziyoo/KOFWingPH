"""Read the pinned Wing snapshot and relate Terry command names to real sprite timelines."""
import hashlib
import json
from pathlib import Path
import re
import struct
import zlib

ROOT = Path(__file__).resolve().parents[2]
SHA = "ab0065a591d90d5a47fb5c2dd02865cda3fde8e8a078a6f2dc7cecb8d307827d"


def tags(data, start=0):
    while start+2 <= len(data):
        header = struct.unpack_from("<H", data, start)[0]
        start += 2
        code, length = header >> 6, header & 63
        if length == 63:
            length = struct.unpack_from("<I", data, start)[0]
            start += 4
        assert start+length <= len(data)
        yield code, data[start:start+length]
        start += length


def main():
    source = ROOT / "local-mugen/r11-wing.swf"
    raw = source.read_bytes()
    assert hashlib.sha256(raw).hexdigest() == SHA
    assert raw[:3] == b"CWS"
    data = zlib.decompress(raw[8:])
    rect_bytes = (5+4*(data[0] >> 3)+7)//8
    frame_rate = struct.unpack_from("<H", data, rect_bytes)[0]/256
    records = {}
    for code, payload in tags(data, rect_bytes+4):
        if code != 39: continue
        sprite_id, frames = struct.unpack_from("<HH", payload)
        if sprite_id not in (62523, 62025, 62026, 62077, 62078): continue
        frame, events = 1, []
        for child_code, child in tags(payload, 4):
            if child_code == 1: frame += 1
            elif child_code == 43:
                label = child.rstrip(b"\0").decode("utf-8")
                if label.startswith("dfdf_k"):
                    events.append({"frame": frame, "label": label})
            elif child_code == 26:
                flags, depth = child[0], struct.unpack_from("<H", child, 1)[0]
                placed = struct.unpack_from("<H", child, 3)[0] if flags & 2 else None
                if placed in (62025, 62026, 62077, 62078) or (sprite_id in (62077, 62078) and depth == 10):
                    events.append({"frame": frame, "place": placed, "depth": depth})
            elif child_code == 28 and sprite_id in (62077, 62078):
                depth = struct.unpack_from("<H", child)[0]
                if depth == 10: events.append({"frame": frame, "remove_depth": depth})
        records[str(sprite_id)] = {"frames": frames, "events": events}
    assert {"frame": 241, "place": 62025, "depth": 1} in records["62523"]["events"]
    assert {"frame": 256, "place": 62077, "depth": 1} in records["62523"]["events"]
    assert {"frame": 15, "remove_depth": 10} in records["62077"]["events"]
    scripts = ROOT / "local-mugen/r11-wing/scripts"
    paths = [scripts / "__Packages" / name for name in
             ("role_corn/KeyControl.as", "role_corn/Role.as", "Stage_control2.as", "HitCheck.as",
              "Terry_Player.as", "Terry_role.as", "Type2_Terry_Player.as", "Type2_Terry_role.as")]
    for sprite in (62025, 62026, 62077, 62078):
        paths += list((scripts / f"DefineSprite_{sprite}").rglob("*.as"))
    paths += list((scripts / "DefineSprite_17396").rglob("*.as"))
    files = {str(path.relative_to(ROOT)): hashlib.sha256(path.read_bytes()).hexdigest() for path in sorted(paths)}
    for sprite, frame, expected in ((62077, 7, 40), (62078, 7, 58), (62078, 15, 12)):
        constructors = list((scripts / f"DefineSprite_{sprite}/frame_{frame}/PlaceObject2_17396_10").glob("*.as"))
        assert len(constructors) == 1
        value = re.search(r"\bVx\s*=\s*([\d.]+)", constructors[0].read_text(encoding="utf-8-sig"))
        assert value and float(value[1]) == expected
    assert files[str((scripts / "__Packages/role_corn/KeyControl.as").relative_to(ROOT))] == "650aaf859741e98529b8b84e2d8eefde38a1b653741a38c94dcd6c98916829aa"
    result = {"snapshot_sha256": SHA, "swf_header_fps": frame_rate, "sprite_timeline": records,
              "source_sha256": files, "scope": "static SWF tag/source audit; not a live Wing motion recording",
              "motion": {"normal": {"component": 17396, "velocity_parameter": 40, "placed": 7, "removed": 15},
                         "max": {"velocity_parameters": [58, 12], "placed": [7, 15], "removed": [15, 18]},
                         "callback": "Role.start_move_X1 calls do_move with constant velocity until component disappears; pause/freeze and callback ordering affect actual distance"}}
    out = ROOT / "docs/mvp-e/e5/r11/wing-source-audit.json"
    out.write_text(json.dumps(result, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print(f"Verified pinned Wing commands/timelines, header{frame_rate:g}fps; {len(files)} source hashes")


if __name__ == "__main__":
    main()
