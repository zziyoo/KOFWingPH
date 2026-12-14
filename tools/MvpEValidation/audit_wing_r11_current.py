"""Read-only comparison of the active Wing projector against the pinned R11 SWF."""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import zlib

from audit_wing_r11 import SHA, tags

ROOT = Path(__file__).resolve().parents[2]


def actions(raw):
    assert raw[:3] == b"CWS"
    data = zlib.decompress(raw[8:])
    start = (5+4*(data[0] >> 3)+7)//8+4
    return [(payload[2:], hashlib.sha256(payload[2:]).hexdigest())
            for code, payload in tags(data, start) if code == 59]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--exe", type=Path, required=True)
    options = parser.parse_args()
    raw = (ROOT/"local-mugen/r11-wing.swf").read_bytes()
    assert hashlib.sha256(raw).hexdigest() == SHA
    old = actions(raw)
    with options.exe.open("rb") as stream:
        stream.seek(-8, 2)
        magic, length = struct.unpack("<II", stream.read())
        assert magic == 0xfa123456
        stream.seek(-8-length, 2)
        current = stream.read(length)
    current_hashes = {digest for _, digest in actions(current)}
    result = {"pinned_swf_sha256": SHA,
        "current_exe_sha256": hashlib.sha256(options.exe.read_bytes()).hexdigest(),
        "current_exe_embedded_swf_sha256": hashlib.sha256(current).hexdigest(),
        "scope": "Read-only current Wing executable. Exact DoInitAction bytecode excluding linkage sprite ID; no source/resource mutation. Whole Role differences do not identify a particular changed method.",
        "classes": {}}
    queries = (("KeyControl", (b"KeyControl\0", b"onKeyDown\0", b"onKeyUp\0")),
        ("Stage_control2", (b"Stage_control2\0", b"bgCheck\0")),
        ("Role", (b"Role\0", b"start_move_X1\0")),
        ("Terry_Player", (b"Terry_Player\0", b"skill_mapping\0")),
        ("Type2_Terry_Player", (b"Type2_Terry_Player\0", b"skill_mapping\0")))
    for name, tokens in queries:
        selected = [digest for data, digest in old if all(token in data for token in tokens)
            and not (name == "Terry_Player" and b"Type2_Terry_Player\0" in data)]
        assert len(selected) == 1, (name, len(selected))
        result["classes"][name] = {"pinned_matches": len(selected), "sha256": selected,
            "identical_in_current": [digest in current_hashes for digest in selected]}
    path = ROOT/"docs/mvp-e/e5/r11/wing-current-bytecode-audit.json"
    path.write_text(json.dumps(result, indent=2)+"\n", encoding="utf-8")
    print(json.dumps({name: value["identical_in_current"] for name,value in result["classes"].items()}))


if __name__ == "__main__": main()
