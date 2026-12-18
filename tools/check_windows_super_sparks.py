"""Verify private KOF XI super spark textures in a Windows release PCK.

Before exporting from an isolated checkout, copy the approved local
blue-violet.png, red.png and gold.png to data/effects/kofxi-super-sparks/
in that checkout and run Godot's import step. Keep the PNGs and the import
cache out of Git. After exporting to staging, and BEFORE installing:

    python tools/check_windows_super_sparks.py path/to/staged/NewKOF.pck

A public, asset-free export can still use the game's built-in fallback,
but it must not pass this official-package check.
"""
import argparse
import hashlib
import mmap
from pathlib import Path
import re
import struct

SPARKS = "data/effects/kofxi-super-sparks"
COLORS = ("blue-violet", "red", "gold")
CTEX = re.compile(rb'(?m)^path="res://(\.godot/imported/[^"\r\n]+\.ctex)"\r?$')
HEADER = struct.Struct("<4s5I2Q")
ROW = struct.Struct("<QQ16sI")
UINT = struct.Struct("<I")


def read_directory(pack):
    magic, version, _major, _minor, _patch, flags, base, start = HEADER.unpack_from(pack)
    if (magic, version, flags) != (b"GDPC", 4, 2):
        raise ValueError("expected a standalone, unencrypted Godot v4 PCK")
    if not HEADER.size <= base <= start <= len(pack) - UINT.size:
        raise ValueError("invalid PCK directory offset")
    count, = UINT.unpack_from(pack, start)
    pos = start + UINT.size
    rows = {}
    for _ in range(count):
        size, = UINT.unpack_from(pack, pos)
        pos += UINT.size
        if pos + size + ROW.size > len(pack):
            raise ValueError("truncated PCK directory entry")
        name = pack[pos:pos + size].rstrip(b"\0").decode("utf-8")
        pos += size
        offset, length, digest, entry_flags = ROW.unpack_from(pack, pos)
        pos += ROW.size
        if name in rows or base + offset + length > start:
            raise ValueError(f"invalid PCK directory entry: {name}")
        rows[name] = (base + offset, length, digest, entry_flags)
    if pos != len(pack):
        raise ValueError("unexpected trailing data after PCK directory")
    return rows


def verify(pack):
    rows = read_directory(pack)

    def read(path):
        if path not in rows:
            raise ValueError(f"missing {path}")
        pos, length, digest, flags = rows[path]
        data = pack[pos:pos + length]
        if flags or not data or hashlib.md5(data, usedforsecurity=False).digest() != digest:
            raise ValueError(f"unreadable or corrupt {path}")
        return data

    errors = []
    for color in COLORS:
        try:
            remap = f"{SPARKS}/{color}.png.import"
            match = CTEX.search(read(remap))
            if match is None:
                raise ValueError(f"no imported texture target in {remap}")
            path = match[1].decode("utf-8")
            if not Path(path).name.startswith(f"{color}.png-"):
                raise ValueError(f"incorrect imported texture target for {remap}: {path}")
            if not read(path).startswith(b"GST2"):
                raise ValueError(f"invalid imported texture: {path}")
        except ValueError as error:
            errors.append(str(error))
    if errors:
        raise ValueError("; ".join(errors))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pack", type=Path, help="staged NewKOF.pck to inspect")
    args = parser.parse_args()
    try:
        with args.pack.open("rb") as stream, mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as pack:
            verify(pack)
    except (OSError, ValueError, struct.error) as error:
        parser.exit(1, f"Super spark check failed: {error}\n")
    print("Super spark check passed: blue-violet, red, gold.")


if __name__ == "__main__":
    main()
