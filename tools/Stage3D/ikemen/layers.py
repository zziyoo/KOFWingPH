"""Inspect SFFv2 metadata and convert a small, deterministic subset of IKEMEN BGs.

Coordinates in returned layers are source-local pixels. BG start is relative to
the top centre of the source viewport. Sprite axes and frame offsets are in
unscaled pixels. Emit the top left of the first frame and integer displacements
from it, leaving zoffset and conversion to NewKOF world units to the renderer.
"""

from __future__ import annotations

import io
import math
import struct
import sys
from pathlib import Path
from typing import NamedTuple

from PIL import Image

# Share the existing SFF reader and action grammar, also when invoked directly.
sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
try:
    from MvpAImport.import_stage import SffV2, parse_actions, section_dict
finally:
    sys.path.pop(0)


class _StageSff(SffV2):
    """Reuse the 2D sprite reader, with IKEMEN GO v1.0.0 image.go ReadPalette rules."""

    def __init__(self, data):
        if len(data) < 64 or data[:12] != b'ElecbyteSpr\0' or data[15] != 2:
            raise ValueError('expected SFFv2')
        self.data, self.version = data, data[15]
        (self.first_sprite, self.num_sprites, self.first_palette, self.num_palettes,
         self.lofs, lsize, self.tofs) = struct.unpack_from('<7I', data, 36)
        self.palettes = []
        by_key = {}
        for index in range(self.num_palettes):
            group, number, _, link, offset, size = struct.unpack_from(
                '<4H2I', data, self.first_palette + index * 16)
            key = group, number
            if key in by_key:
                colors = by_key[key]
            elif not size:
                colors = self.palettes[link]
            else:
                start = self.lofs + offset
                if size % 4 or size > 1024 or offset + size > lsize or start + size > len(data):
                    raise ValueError('invalid SFF palette range')
                count = size // 4
                depth = max(16, 1 << (count - 1).bit_length())
                colors = list(struct.iter_unpack('4B', data[start:start + size]))
                colors.extend([(0, 0, 0, 0)] * (depth - count))
                # Version bytes are stored in reverse order. In 2.0.0.0 the
                # fourth colour byte is reserved, even for nonzero indices.
                if data[13] == 0:
                    colors = [(r, g, b, 255 if i else 0)
                              for i, (r, g, b, _) in enumerate(colors)]
            self.palettes.append(colors)
            by_key[key] = colors

    def decode(self, sprite):
        if sprite.fmt != 10:
            return self.sprite_png(*sprite.key)
        if sprite.palette >= len(self.palettes):
            raise ValueError(f'spriteno {sprite.key} references a missing palette')
        colors = self.palettes[sprite.palette]
        # Format 10 carries a four-byte size followed by indexed PNG data.
        # Only the indices come from the PNG. Replace PLTE and discard tRNS.
        raw = self.data[sprite.base + 4:sprite.base + sprite.length]
        with Image.open(io.BytesIO(raw), formats=['PNG']) as image:
            if image.mode != 'P' or image.getextrema()[1] >= len(colors):
                raise ValueError(f'spriteno {sprite.key} has invalid palette indices')
            image.info.pop('transparency', None)
            image.putpalette(bytes(channel for color in colors for channel in color), 'RGBA')
            return image.convert('RGBA')


def _texture_name(key, layer):
    # A normal BG and an AIR action can reference the same sprite with
    # different alpha rules. Keep each baked variant independent.
    suffix = '-masked' if layer['mask'] else ''
    return f'sff-{key[0]}-{key[1]}{suffix}.png'


class _Sprite(NamedTuple):
    index: int
    group: int
    number: int
    width: int
    height: int
    ox: int
    oy: int
    link: int
    fmt: int
    depth: int
    base: int
    length: int
    palette: int

    @property
    def key(self):
        return self.group, self.number

    def info(self):
        return dict(spriteno=list(self.key), size=[self.width, self.height],
                    origin=[self.ox, self.oy], format=self.fmt, depth=self.depth,
                    linked=self.length == 0)


def _pair(value, field, parse=float):
    try:
        pair = [parse(part.strip()) for part in value.split(',')]
        if len(pair) == 2 and all(math.isfinite(x) and abs(x) <= 3.4e38 for x in pair):
            return pair
    except (ValueError, OverflowError):
        pass
    raise ValueError(f'invalid {field} pair')


def _action(sections, number):
    matches = [(name, rows) for name, rows in sections
               if name.lower().split() == ['begin', 'action', str(number)]]
    if len(matches) != 1 or not matches[0][1]:
        raise ValueError(f'action {number} missing, duplicate or empty')
    # parse_actions treats unknown AIR text as zero. Reject extended syntax
    # explicitly instead of silently losing flips, blends or loop directives.
    rows = matches[0][1]
    for row in rows:
        fields = [part.strip() for part in row.split(',')]
        if not 5 <= len(fields) <= 7 or any(f not in ('', '0') for f in fields[5:]):
            raise ValueError(f'action {number} has unsupported AIR controls, flip or blend')
        try:
            _, _, _, _, ticks = map(int, fields[:5])
        except ValueError:
            raise ValueError(f'action {number} has invalid AIR numbers') from None
        if not (0 < ticks <= 2**31 - 1 or (ticks == -1 and len(rows) == 1)):
            raise ValueError(f'action {number} has unsupported frame duration')
    frames = parse_actions([('Begin Action ' + str(number), rows)])[number]
    if sum(frame['time'] for frame in frames) > 2**31 - 1:
        raise ValueError(f'action {number} too long')
    return frames


def _make_layer(name, fields, sections, sprites, portraits, width, resource_dir):
    kind = fields.get('type', 'normal').lower()
    if kind not in ('normal', 'anim'):
        raise ValueError(f'unsupported BG type {kind}')
    allowed = {'type', 'id', 'layerno', 'start', 'delta', 'scalestart', 'scale', 'mask',
               'tile', 'tilespacing', 'trans', 'alpha', 'spriteno', 'actionno'}
    if fields.keys() - allowed:
        raise ValueError('unsupported BG keys: ' + ', '.join(sorted(fields.keys() - allowed)))
    layer = int(fields.get('layerno', '0'))
    if layer not in (-1, 0, 1):
        raise ValueError('unsupported layerno')
    start = _pair(fields.get('start', '0,0'), 'start')
    delta = _pair(fields.get('delta', '1,1'), 'delta')
    scale = _pair(fields.get('scalestart', fields.get('scale', '1,1')), 'scale')
    if min(scale) <= 0 or ('scale' in fields and 'scalestart' in fields):
        raise ValueError('invalid or conflicting scale')
    if _pair(fields.get('tile', '0,0'), 'tile', int) != [0, 0]:
        raise ValueError('tiling is not supported')
    if fields.get('trans', 'none').lower() != 'none':
        raise ValueError('trans blending is not supported')
    # ReadAnimation enables masking. For normal BGs the sprite shader forces
    # opaque alpha unless the DEF explicitly enables the mask.
    masked = kind == 'anim' or int(fields.get('mask', '0')) != 0
    result = dict(name=name, type=kind, layer=layer, delta=delta, scale=scale,
                  tile=[0, 0], tileSpacing=[0, 0], mask=int(masked),
                  trans='none', alpha=[256, 0])
    if kind == 'anim':
        result['action'] = int(fields['actionno'])
        if not 0 <= result['action'] <= 2**31 - 1:
            raise ValueError('invalid actionno')
        frames = _action(sections, result['action'])
        result['frames'] = []
    else:
        group, number = _pair(fields['spriteno'], 'spriteno', int)
        frames = [dict(group=group, image=number, x=0, y=0)]

    used = []
    for frame in frames:
        key = frame['group'], frame['image']
        if key in portraits:
            raise ValueError(f'portrait {key} is not a stage layer')
        sprite = sprites.get(key)
        if sprite is None:
            raise ValueError(f'spriteno {key} missing')
        if not sprite.length:
            raise ValueError(f'linked spriteno {key} is not supported')
        if sprite.fmt not in (10, 11, 12):
            raise ValueError(f'spriteno {key} has unsupported SFF format {sprite.fmt}')
        xy = [(frame['x'] - sprite.ox) * scale[0], (frame['y'] - sprite.oy) * scale[1]]
        if not used:
            first = xy
            result['start'] = [width / 2 + start[0] + first[0], start[1] + first[1]]
            if not all(math.isfinite(v) and abs(v) <= 3.4e38 for v in result['start']):
                raise ValueError('start outside renderer range')
        used.append(key)
        path = f'{resource_dir}/{_texture_name(key, result)}'
        if kind == 'normal':
            result['sprite'] = path
        else:
            x, y = xy[0] - first[0], xy[1] - first[1]
            if any(not math.isclose(v, round(v), rel_tol=0, abs_tol=1e-6)
                   or abs(v) > 2**31 - 1 for v in (x, y)):
                raise ValueError('frame displacement cannot be represented in source pixels')
            result['frames'].append(dict(sprite=path, x=round(x), y=round(y),
                                         time=frame['time'], flip=0, blend=0))
    return result, used


def convert_layers(sections, sff_path, folder, resource_dir, localcoord, zoffset):
    """Return (StageCatalog layers, path-free SFF report, diagnostic strings).

    Only referenced, convertible BG sprites are written. Portraits (sprite
    group 9000 or frames in action 9000) remain metadata, never stage artwork.
    """
    layers, unsupported = [], []
    report = dict(version=None, spriteCount=0, sprites=[], portraits=[],
                  localCoord=list(localcoord), zOffset=zoffset, layers=[],
                  backgroundCount=0, foregroundCount=0)
    sections = list(sections)
    bgs = []
    for name, rows in sections:
        tag = name.lower()
        if tag.startswith('bgctrl'):
            unsupported.append('BGCtrl: dynamic controls are not applied')
        elif tag.startswith('bg') and tag != 'bgdef':
            bgs.append((name, section_dict(rows)))
    if sff_path is None:
        if bgs or any(tag.lower() == 'bgdef' and section_dict(rows).get('spr') for tag, rows in sections):
            unsupported.append('BG layers or declared sprites require an SFF')
        return layers, report, unsupported
    try:
        sff = _StageSff(Path(sff_path).read_bytes())
        headers = [_Sprite(*row) for row in sff.headers()]
        if any(s.length and s.base + s.length > len(sff.data) for s in headers):
            raise ValueError('truncated SFF sprite')
    except OSError:
        return layers, report, unsupported + ['SFF file missing or unreadable']
    except (ValueError, IndexError, struct.error):
        return layers, report, unsupported + ['Invalid or unsupported SFFv2 header or table']
    sprites = {s.key: s for s in headers}
    portraits = {s.key for s in headers if s.group == 9000}
    for name, rows in sections:
        if name.lower().split() == ['begin', 'action', '9000']:
            for row in rows:
                try:
                    group, number, *_ = row.split(',')
                    portraits.add((int(group), int(number)))
                except ValueError:
                    continue
    report.update(version=sff.version, spriteCount=len(headers),
                  sprites=[s.info() for s in headers],
                  portraits=[s.info() for s in headers if s.key in portraits])
    if len(sprites) != len(headers):
        return layers, report, unsupported + ['Duplicate SFF spriteno, skipped ambiguous BGs']

    exported = set()
    for index, (name, fields) in enumerate(bgs):
        try:
            layer, used = _make_layer(name, fields, sections, sprites, portraits,
                                      localcoord[0], resource_dir.rstrip('/'))
            # Validate every frame before producing any files for this layer.
            decoded = {}
            for key in dict.fromkeys(used):
                filename = _texture_name(key, layer)
                if filename not in exported:
                    image = sff.decode(sprites[key])
                    if image.size != (sprites[key].width, sprites[key].height):
                        raise ValueError(f'spriteno {key} PNG dimensions disagree with SFF')
                    if not layer['mask']:
                        image.putalpha(255)
                    decoded[filename] = image
        except KeyError as exc:
            unsupported.append(f'BG {index}: missing {exc.args[0]}')
            continue
        except (ValueError, OverflowError) as exc:
            unsupported.append(f'BG {index}: {exc}')
            continue
        except (IndexError, OSError, struct.error, Image.DecompressionBombError):
            unsupported.append(f'BG {index}: unreadable SFF sprite data')
            continue
        for filename, image in decoded.items():
            image.save(Path(folder) / filename)
            exported.add(filename)
        layers.append(layer)
        placement = 'foreground' if layer['layer'] > 0 else 'background'
        report[placement + 'Count'] += 1
        report['layers'].append(dict(index=index, type=layer['type'], layer=layer['layer'],
                                     placement=placement, spritenos=[list(k) for k in used]))
    return layers, report, unsupported
