"""Extract bitmap tags (JPEG/Lossless) from a Flash SWF into PNG files.

Only used to inspect and reuse locally available KOF Wing artwork; the source
SWF is never modified. Vector shapes and sprite timelines are not converted.
"""
from __future__ import annotations

import argparse
import io
import struct
import zlib
from pathlib import Path

from PIL import Image


def _read_swf(path: Path) -> bytes:
    raw = path.read_bytes()
    if raw[:3] not in (b'FWS', b'CWS'):
        raise ValueError(f'not a SWF: {path}')
    if raw[:3] == b'CWS':
        obj = zlib.decompressobj()
        body = obj.decompress(raw[8:]) + obj.flush()
        header = b'FWS' + raw[3:8] + struct.pack('<I', len(body) + 8)
        return header + body
    return raw


def _lossless(tag: bytes, version: int) -> Image.Image | None:
    if len(tag) < 7:
        return None
    char_id, fmt, width, height = struct.unpack('<HBHH', tag[:7])
    offset = 7
    palette = None
    if fmt == 3:
        count = tag[offset] + 1
        offset += 1
        palette = tag[offset:offset + count * 4]
        offset += count * 4
    try:
        body = zlib.decompress(tag[offset:])
    except zlib.error:
        return None
    if fmt == 3:
        stride = (width + 3) // 4 * 4
        if len(body) < stride * height:
            return None
        raw = bytearray()
        for y in range(height):
            raw += body[y * stride:y * stride + width]
        image = Image.frombytes('P', (width, height), bytes(raw))
        pal = []
        for i in range(count):
            a, r, g, b = palette[i * 4:i * 4 + 4]
            pal += [r, g, b]
        image.putpalette(pal + [0] * (768 - len(pal)))
        return image
    if fmt == 4:
        stride = (width + 1) // 2 * 4
        if len(body) < stride * height:
            return None
        rows = []
        for y in range(height):
            row = body[y * stride:y * stride + width * 2]
            out = bytearray(width * 4)
            for x in range(width):
                v = struct.unpack_from('<H', row, x * 2)[0]
                r = (v >> 10) & 0x1F
                g = (v >> 5) & 0x1F
                b = v & 0x1F
                out[x * 4:x * 4 + 4] = bytes((r << 3 | r >> 2, g << 3 | g >> 2, b << 3 | b >> 2, 255))
            rows.append(bytes(out))
        return Image.frombytes('RGBA', (width, height), b''.join(rows))
    if fmt == 5:
        if len(body) < width * height * 4:
            return None
        out = bytearray(width * height * 4)
        for i in range(width * height):
            a, r, g, b = body[i * 4:i * 4 + 4]
            if a and a != 255:
                r = min(255, r * 255 // a)
                g = min(255, g * 255 // a)
                b = min(255, b * 255 // a)
            out[i * 4:i * 4 + 4] = bytes((r, g, b, a))
        return Image.frombytes('RGBA', (width, height), bytes(out))
    return None


def _jpeg(tag: bytes, version: int) -> Image.Image | None:
    if len(tag) < 6:
        return None
    char_id = struct.unpack('<H', tag[:2])[0]
    if version in (3,):
        offset = struct.unpack('<I', tag[2:6])[0]
        body = tag[6:6 + offset]
    else:
        body = tag[2:]
    try:
        image = Image.open(io.BytesIO(body))
        image.load()
    except Exception:
        return None
    if version in (3, 4):
        return image.convert('RGBA')
    return image.convert('RGB')


def extract(swf: Path, out: Path) -> int:
    data = _read_swf(swf)
    version = data[3]
    pos = 8
    nbits = data[pos] >> 3
    pos += (5 + 4 * nbits + 7) // 8 + 4  # RECT + frame rate/count
    count = 0
    out.mkdir(parents=True, exist_ok=True)
    while pos + 2 <= len(data):
        code_len = struct.unpack_from('<H', data, pos)[0]
        pos += 2
        code = code_len >> 6
        length = code_len & 0x3F
        if length == 0x3F:
            length = struct.unpack_from('<I', data, pos)[0]
            pos += 4
        if code == 0:
            break
        body = data[pos:pos + length]
        pos += length
        image = None
        tag = 'none'
        if code == 20:
            tag = 'lossless1'
            image = _lossless(body, 1)
        elif code == 36:
            tag = 'lossless2'
            image = _lossless(body, 2)
        elif code == 21:
            tag = 'jpeg2'
            image = _jpeg(body, 2)
        elif code == 35:
            tag = 'jpeg3'
            image = _jpeg(body, 3)
        elif code == 90:
            tag = 'jpeg4'
            image = _jpeg(body, 4)
        if image is None:
            continue
        char_id = struct.unpack_from('<H', body, 0)[0] if len(body) >= 2 else 0
        count += 1
        name = f'{count:04d}_{tag}_{char_id:05d}_{image.width}x{image.height}.png'
        image.save(out / name)
    return count


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument('swf', type=Path)
    parser.add_argument('out', type=Path)
    args = parser.parse_args()
    print(extract(args.swf, args.out))


if __name__ == '__main__':
    main()
