"""Parse KOF Wing competitive SWFs into a layer/timeline manifest.

Read-only: the source SWF is never modified. Only bitmap characters, sprite
timelines, matrices and color transforms are interpreted; ActionScript and
vector shapes are recorded as unsupported.
"""
from __future__ import annotations

import argparse
import io
import json
import math
import struct
import sys
import zlib
from dataclasses import dataclass, field
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'wing_extract'))
from extract_swf_bitmaps import _lossless, _jpeg  # noqa: E402


def read_swf(path: Path) -> bytes:
    raw = path.read_bytes()
    if raw[:3] == b'FWS':
        return raw
    if raw[:3] != b'CWS':
        raise ValueError(f'not a SWF: {path}')
    body = zlib.decompress(raw[8:])
    return b'FWS' + raw[3:4] + struct.pack('<I', len(body) + 8) + body


class Bits:
    def __init__(self, data: bytes):
        self.data = data
        self.bit = 0

    def read(self, count: int) -> int:
        value = 0
        for _ in range(count):
            byte = self.data[self.bit >> 3]
            value = (value << 1) | ((byte >> (7 - (self.bit & 7))) & 1)
            self.bit += 1
        return value

    def signed(self, count: int) -> int:
        value = self.read(count)
        if count and value & (1 << (count - 1)):
            value -= 1 << count
        return value

    def u16(self) -> int:
        return self.read(8) | (self.read(8) << 8)

    def u32(self) -> int:
        return self.read(8) | (self.read(8) << 8) | (self.read(8) << 16) | (self.read(8) << 24)

    def align(self):
        self.bit = (self.bit + 7) & ~7

    def bytes(self) -> int:
        return self.bit >> 3


@dataclass
class Matrix:
    a: float = 1.0
    b: float = 0.0
    c: float = 0.0
    d: float = 1.0
    tx: float = 0.0
    ty: float = 0.0

    def compose(self, other: 'Matrix') -> 'Matrix':
        return Matrix(
            self.a * other.a + self.c * other.b,
            self.b * other.a + self.d * other.b,
            self.a * other.c + self.c * other.d,
            self.b * other.c + self.d * other.d,
            self.a * other.tx + self.c * other.ty + self.tx,
            self.b * other.tx + self.d * other.ty + self.ty)

    def as_json(self):
        return [round(v, 5) for v in (self.a, self.b, self.c, self.d, self.tx / 20, self.ty / 20)]


@dataclass
class Color:
    mult: tuple = (1.0, 1.0, 1.0, 1.0)
    add: tuple = (0.0, 0.0, 0.0, 0.0)

    def as_json(self):
        if self.mult == (1.0, 1.0, 1.0, 1.0) and self.add == (0.0, 0.0, 0.0, 0.0):
            return None
        return {'mult': [round(v, 4) for v in self.mult], 'add': [round(v, 1) for v in self.add]}


@dataclass
class Placement:
    depth: int
    char: int | None = None
    matrix: Matrix = field(default_factory=Matrix)
    color: Color = field(default_factory=Color)
    ratio: float = 0.0
    name: str = ''
    clip_depth: int | None = None
    blend: int = 0
    visible: bool = True
    move: bool = False


def _fixed16(bits: Bits, count: int) -> float:
    return bits.signed(count) / 65536.0


def read_matrix(bits: Bits) -> Matrix:
    matrix = Matrix()
    if bits.read(1):
        n = bits.read(5)
        matrix.a = _fixed16(bits, n)
        matrix.d = _fixed16(bits, n)
    if bits.read(1):
        n = bits.read(5)
        matrix.b = _fixed16(bits, n)
        matrix.c = _fixed16(bits, n)
    n = bits.read(5)
    matrix.tx = _fixed16(bits, n)
    matrix.ty = _fixed16(bits, n)
    return matrix


def read_color(bits: Bits) -> Color:
    color = Color()
    if bits.read(1):
        n = bits.read(4)
        color.mult = tuple(v / 256.0 for v in (bits.signed(n), bits.signed(n), bits.signed(n), bits.signed(n)))
    if bits.read(1):
        n = bits.read(4)
        color.add = tuple(float(v) for v in (bits.signed(n), bits.signed(n), bits.signed(n), bits.signed(n)))
    return color


def iter_tags(data: bytes, pos: int, end: int):
    while pos + 2 <= end:
        code_len = struct.unpack_from('<H', data, pos)[0]
        pos += 2
        code = code_len >> 6
        length = code_len & 0x3F
        if length == 0x3F:
            length = struct.unpack_from('<I', data, pos)[0]
            pos += 4
        body = data[pos:pos + length]
        pos += length
        if code == 0:
            return
        yield code, body, pos
        if not body and length:
            return


class Sprite:
    def __init__(self, sprite_id: int, frame_count: int):
        self.id = sprite_id
        self.frame_count = frame_count
        self.frames: list[dict[int, Placement]] = []
        self.actions = 0
        self.shapes = 0
        self.bitmaps = 0
        self.sprites = 0


class Swf:
    def __init__(self, path: Path):
        self.path = path
        self.data = read_swf(path)
        self.version = self.data[3]
        bits = Bits(self.data[8:])
        nbits = bits.read(5)
        self.xmin = bits.signed(nbits)
        self.xmax = bits.signed(nbits)
        self.ymin = bits.signed(nbits)
        self.ymax = bits.signed(nbits)
        bits.align()
        pos = 8 + bits.bytes()
        self.fps = struct.unpack_from('<H', self.data, pos)[0] / 256.0
        self.frame_count = struct.unpack_from('<H', self.data, pos + 2)[0]
        self.width = (self.xmax - self.xmin) / 20.0
        self.height = (self.ymax - self.ymin) / 20.0
        self.background = None
        self.bitmaps: dict[int, dict] = {}
        self.bitmap_images: dict[int, Image.Image] = {}
        self.jpeg_tables = b''
        self.shapes: dict[int, dict] = {}
        self.sprites: dict[int, Sprite] = {}
        self.main_frames: list[dict[int, Placement]] = []
        self.main_actions = 0
        self.main_frame_labels: list[str] = []
        self.texts = 0
        self.sounds = 0
        self.filters = 0
        self.blends = 0
        self.clip_depths = 0
        self._parse(pos + 4)
        self._decode_bitmaps()

    def _parse(self, pos: int):
        display: dict[int, Placement] = {}
        pending_actions = 0
        for code, body, _ in iter_tags(self.data, pos, len(self.data)):
            if code == 8:
                self.jpeg_tables = body
            elif code in (6, 20, 21, 35, 36, 90):
                self._bitmap_body(code, body)
            elif code in (2, 22, 32, 83):
                if len(body) >= 2:
                    self.shapes[struct.unpack_from('<H', body)[0]] = {'tag': code, 'bytes': len(body)}
            elif code == 39:
                self._sprite(body)
            elif code == 26:
                self._place2(body, display)
            elif code == 4:
                self._place1(body, display)
            elif code == 70:
                self._place3(body, display)
            elif code == 28 and len(body) >= 2:
                display.pop(struct.unpack_from('<H', body)[0], None)
            elif code == 12:
                pending_actions += 1
            elif code == 9 and len(body) >= 3:
                self.background = list(body[:3])
            elif code == 43 and len(body) >= 3:
                length = struct.unpack_from('<H', body)[0]
                self.main_frame_labels.append(body[2:2 + length].split(b'\0')[0].decode('latin1', 'replace'))
            elif code == 37 and len(body) >= 2:
                self.texts += 1
            elif code in (14, 15):
                self.sounds += 1
            elif code == 1:
                self.main_frames.append({d: _copy_placement(p) for d, p in display.items()})
                self.main_actions += pending_actions
                pending_actions = 0
        if not self.main_frames:
            self.main_frames.append({d: _copy_placement(p) for d, p in display.items()})

    def _bitmap_body(self, code: int, body: bytes):
        if len(body) < 2:
            return
        char = struct.unpack_from('<H', body)[0]
        image = None
        if code == 6:
            data = body[2:]
            if self.jpeg_tables.endswith(b'\xff\xd9'):
                data = self.jpeg_tables[:-2] + data
            try:
                image = Image.open(io.BytesIO(data))
                image.load()
                image = image.convert('RGB')
            except Exception:
                image = None
        elif code == 20:
            image = _lossless(body, 1)
        elif code == 36:
            image = _lossless(body, 2)
        elif code == 21:
            image = _jpeg(body, 2)
        elif code == 35:
            image = _jpeg(body, 3)
        elif code == 90:
            image = _jpeg(body, 4)
        if image is None:
            return
        self.bitmaps[char] = {'tag': code, 'width': image.width, 'height': image.height}
        self.bitmap_images[char] = image

    def _sprite(self, body: bytes):
        if len(body) < 4:
            return
        sprite_id, frame_count = struct.unpack_from('<HH', body)
        sprite = Sprite(sprite_id, frame_count)
        display: dict[int, Placement] = {}
        pending = 0
        for code, sub, _ in iter_tags(body, 4, len(body)):
            if code == 26:
                self._place2(sub, display)
            elif code == 4:
                self._place1(sub, display)
            elif code == 70:
                self._place3(sub, display)
            elif code == 28 and len(sub) >= 2:
                display.pop(struct.unpack_from('<H', sub)[0], None)
            elif code == 12:
                pending += 1
            elif code in (2, 22, 32, 83):
                sprite.shapes += 1
            elif code in (20, 21, 35, 36, 90):
                sprite.bitmaps += 1
            elif code == 39:
                sprite.sprites += 1
            elif code == 1:
                sprite.frames.append({d: _copy_placement(p) for d, p in display.items()})
                sprite.actions += pending
                pending = 0
        if not sprite.frames:
            sprite.frames.append({d: _copy_placement(p) for d, p in display.items()})
        self.sprites[sprite_id] = sprite

    def _place1(self, body: bytes, display: dict[int, Placement]):
        if len(body) < 4:
            return
        char, depth = struct.unpack_from('<HH', body)
        matrix = read_matrix(Bits(body[4:]))
        display[depth] = Placement(depth=depth, char=char, matrix=matrix)

    def _place2(self, body: bytes, display: dict[int, Placement]):
        if not body:
            return
        bits = Bits(body)
        flags = bits.read(8)
        depth = bits.u16()
        place = display.get(depth, Placement(depth=depth)) if flags & 1 else Placement(depth=depth)
        place.move = bool(flags & 1)
        if flags & 2:
            place.char = bits.u16()
        if flags & 4:
            place.matrix = read_matrix(bits)
        if flags & 8:
            place.color = read_color(bits)
        if flags & 16:
            place.ratio = bits.u16() / 65535.0
        if flags & 32:
            length = bits.read(8)
            place.name = body[bits.bytes():bits.bytes() + length].decode('latin1', 'replace')
            bits.bit += length * 8
        if flags & 64:
            place.clip_depth = bits.u16()
            self.clip_depths += 1
        display[depth] = place

    def _place3(self, body: bytes, display: dict[int, Placement]):
        if len(body) < 2:
            return
        bits = Bits(body)
        flags1 = bits.read(8)
        flags2 = bits.read(8)
        depth = bits.u16()
        place = display.get(depth, Placement(depth=depth)) if flags1 & 1 else Placement(depth=depth)
        place.move = bool(flags1 & 1)
        if flags1 & 2:
            place.char = bits.u16()
        if flags1 & 4:
            place.matrix = read_matrix(bits)
        if flags1 & 8:
            place.color = read_color(bits)
        if flags1 & 16:
            place.ratio = bits.u16() / 65535.0
        if flags1 & 32:
            length = bits.read(8)
            place.name = body[bits.bytes():bits.bytes() + length].decode('latin1', 'replace')
            bits.bit += length * 8
        if flags1 & 64:
            place.clip_depth = bits.u16()
            self.clip_depths += 1
        if flags2 & 0x80:
            self.filters += 1
        if flags2 & 0x40:
            place.blend = bits.read(8)
            self.blends += 1
        if flags2 & 0x20:
            bits.read(1)
        if flags2 & 0x10:
            length = bits.read(8)
            bits.bit += length * 8
        if flags2 & 0x04:
            bits.read(1)
        if flags2 & 0x01:
            bits.read(1)
        display[depth] = place

    def _decode_bitmaps(self):
        pass

    def manifest(self) -> dict:
        mains = []
        for frame in self.main_frames:
            mains.append([_placement_json(p) for p in sorted(frame.values(), key=lambda q: q.depth)])
        sprites = {}
        for sprite_id, sprite in self.sprites.items():
            sprites[str(sprite_id)] = {
                'frames': [[_placement_json(p) for p in sorted(frame.values(), key=lambda q: q.depth)]
                           for frame in sprite.frames],
                'actions': sprite.actions, 'shapes': sprite.shapes,
                'bitmaps': sprite.bitmaps, 'sprites': sprite.sprites,
            }
        return {
            'file': self.path.name,
            'swfVersion': self.version,
            'sizeBytes': self.path.stat().st_size,
            'stageWidth': self.width, 'stageHeight': self.height,
            'fps': self.fps, 'frames': self.frame_count,
            'background': self.background,
            'bitmaps': {str(k): v for k, v in sorted(self.bitmaps.items())},
            'shapes': {str(k): v for k, v in sorted(self.shapes.items())},
            'sprites': sprites,
            'main': mains,
            'mainActions': self.main_actions,
            'labels': self.main_frame_labels,
            'texts': self.texts, 'sounds': self.sounds,
            'filters': self.filters, 'blends': self.blends, 'clipDepths': self.clip_depths,
        }


def _copy_placement(p: Placement) -> Placement:
    return Placement(p.depth, p.char, Matrix(p.matrix.a, p.matrix.b, p.matrix.c, p.matrix.d,
                                              p.matrix.tx, p.matrix.ty),
                     Color(p.color.mult, p.color.add), p.ratio, p.name, p.clip_depth,
                     p.blend, p.visible, p.move)


def _placement_json(p: Placement) -> dict:
    return {'depth': p.depth, 'char': p.char, 'matrix': p.matrix.as_json(),
            'color': p.color.as_json(), 'ratio': round(p.ratio, 3),
            'name': p.name or None, 'clipDepth': p.clip_depth,
            'blend': p.blend or None, 'move': p.move or None}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('swf', type=Path)
    parser.add_argument('--json', type=Path)
    parser.add_argument('--summary', action='store_true')
    args = parser.parse_args()
    swf = Swf(args.swf)
    manifest = swf.manifest()
    if args.json:
        args.json.write_text(json.dumps(manifest, ensure_ascii=False, indent=1), encoding='utf-8')
    if args.summary:
        print(json.dumps({k: v for k, v in manifest.items()
                          if k not in ('main', 'sprites', 'bitmaps', 'shapes')}, ensure_ascii=False))
        print('main depths', [len(f) for f in manifest['main']][:8])
        print('sprites', len(manifest['sprites']), 'bitmaps', len(manifest['bitmaps']),
              'shapes', len(manifest['shapes']))


if __name__ == '__main__':
    main()
