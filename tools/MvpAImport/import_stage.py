"""Import simple MUGEN/IKEMEN stage DEF + SFFv2 + action layers into NewKOF JSON.

Supported scope (MVP-A4):
  - stage [Info], [Camera], [PlayerInfo], [Bound], [StageInfo]
  - BG layers type normal / parallax / anim (static frames, no BGCtrl)
  - sprite and action numbers, start, delta, layerno, tile, tilespacing,
    trans none/add/add1/addalpha/sub, mask, frames with x/y/time/flip/blend
  - SFFv2 sprites stored as PNG (format 10/11/12); other formats are reported

Unsupported advanced features are recorded in the output JSON, never silently ignored.
"""

from __future__ import annotations

import argparse
import hashlib
import io
import json
import struct
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def _relative_source(path: Path) -> str:
    try:
        return str(path.relative_to(ROOT)).replace('\\', '/')
    except ValueError:
        return str(path).replace('\\', '/')


def parse_sections(text: str):
    """Ordered INI sections; MUGEN allows repeated section names."""
    sections = []
    current = None
    for raw in text.splitlines():
        line = raw.split(';', 1)[0].strip()
        if not line:
            continue
        if line.startswith('[') and line.endswith(']'):
            current = (line[1:-1].strip(), [])
            sections.append(current)
        elif current is not None:
            current[1].append(line)
    return sections


def split_key(line: str):
    if '=' not in line:
        return None
    key, value = line.split('=', 1)
    return key.strip().lower(), value.strip()


def parse_csv_numbers(value: str):
    parts = [p.strip() for p in value.split(',') if p.strip() != '']
    return parts


def number(value, default=0):
    try:
        if isinstance(value, str):
            value = value.strip()
            if not value:
                return default
            return float(value) if any(c in value for c in '.eE') else int(value)
        return value
    except (TypeError, ValueError):
        return default


def numbers(value, count, default=0):
    parts = parse_csv_numbers(value) if isinstance(value, str) else []
    out = []
    for i in range(count):
        out.append(number(parts[i], default) if i < len(parts) else default)
    return out


class SffV2:
    def __init__(self, data: bytes):
        if len(data) < 64 or data[:12] != b'ElecbyteSpr\x00':
            raise ValueError('not an SFF file')
        self.data = data
        self.version = data[15]
        (self.first_sprite, self.num_sprites, self.first_palette, self.num_palettes,
         self.lofs, _dummy, self.tofs) = struct.unpack_from('<IIIIIII', data, 36)
        if self.version != 2:
            raise ValueError(f'unsupported SFF version {self.version}')
        self.palettes = []
        for index in range(self.num_palettes):
            off = self.first_palette + index * 16
            _g0, _g1, _g2, link, ofs, size = struct.unpack_from('<HHHHII', data, off)
            if size == 0:
                self.palettes.append(self.palettes[link])
                continue
            palette = []
            for i in range(256):
                r, g, b, a = struct.unpack_from('<4B', data, self.lofs + ofs + i * 4)
                if i == 0:
                    a = 0
                palette.append((r, g, b, a))
            self.palettes.append(palette)

    def headers(self):
        for index in range(self.num_sprites):
            off = self.first_sprite + index * 28
            group, image, w, h, ox, oy, link, fmt, depth, dataofs, datasize, pal, flags = \
                struct.unpack_from('<HHHHhhHBBIIHH', self.data, off)
            base = dataofs + (self.tofs if flags & 1 else self.lofs)
            yield index, group, image, w, h, ox, oy, link, fmt, depth, base, datasize, pal

    def sprite_png(self, group: int, image: int) -> Image.Image:
        for index, g, n, w, h, ox, oy, link, fmt, depth, base, datasize, pal in self.headers():
            if g != group or n != image:
                continue
            if datasize == 0:
                raise ValueError(f'sprite {group},{image} is linked')
            if fmt not in (10, 11, 12):
                raise ValueError(f'sprite {group},{image} format {fmt} is not PNG')
            png = self.data.find(b'\x89PNG', base, base + 16)
            if png < 0:
                raise ValueError(f'sprite {group},{image} PNG signature missing')
            end = min(len(self.data), base + datasize)
            decoded = Image.open(io.BytesIO(self.data[png:end]))
            decoded.load()
            if decoded.mode == 'P' and 0 <= pal < len(self.palettes):
                palette = self.palettes[pal]
                out = Image.new('RGBA', decoded.size)
                out.putdata([palette[p] for p in decoded.getdata()])
                return out
            return decoded.convert('RGBA')
        raise ValueError(f'sprite {group},{image} not found')


def parse_actions(sections):
    actions = {}
    for name, lines in sections:
        if not name.lower().startswith('begin action'):
            continue
        try:
            action = int(name.split()[-1])
        except ValueError:
            continue
        frames = []
        for line in lines:
            parts = [p.strip() for p in line.split(',')]
            if len(parts) < 5:
                continue
            frames.append({
                'group': int(number(parts[0])),
                'image': int(number(parts[1])),
                'x': int(number(parts[2])),
                'y': int(number(parts[3])),
                'time': int(number(parts[4])),
                'flip': int(number(parts[5])) if len(parts) > 5 else 0,
                'blend': int(number(parts[6])) if len(parts) > 6 else 0,
            })
        actions[action] = frames
    return actions


def clean(value):
    value = (value or '').strip()
    if len(value) >= 2 and value[0] == value[-1] and value[0] in ('"', "'"):
        value = value[1:-1]
    return value


def section_dict(lines):
    values = {}
    for line in lines:
        kv = split_key(line)
        if kv:
            values[kv[0]] = kv[1]
    return values


def import_stage(def_path: Path, out_dir: Path, stage_id: str, display_name: str | None,
                 overlay: dict | None = None):
    text = def_path.read_text(encoding='latin-1')
    sections = parse_sections(text)
    info = next((section_dict(lines) for name, lines in sections if name.lower() == 'info'), {})
    camera = next((section_dict(lines) for name, lines in sections if name.lower() == 'camera'), {})
    player = next((section_dict(lines) for name, lines in sections if name.lower() == 'playerinfo'), {})
    bound = next((section_dict(lines) for name, lines in sections if name.lower() == 'bound'), {})
    stage_info = next((section_dict(lines) for name, lines in sections if name.lower() == 'stageinfo'), {})
    bgdef = next((section_dict(lines) for name, lines in sections if name.lower() == 'bgdef'), {})
    actions = parse_actions(sections)

    localcoord = numbers(stage_info.get('localcoord', '320,240'), 2, 0)
    if 0 in localcoord:
        localcoord = [320, 240]
    world_scale = 320.0 / localcoord[0]
    sff_path = def_path.with_name(bgdef.get('spr', ''))
    if not sff_path.is_file():
        raise FileNotFoundError(f'stage SFF missing: {sff_path}')
    sff = SffV2(sff_path.read_bytes())
    assets_dir = out_dir / 'assets' / stage_id
    assets_dir.mkdir(parents=True, exist_ok=True)

    exported = {}

    def export(group: int, image: int) -> str:
        key = f'{group}_{image}'
        if key in exported:
            return exported[key]
        img = sff.sprite_png(group, image)
        name = f'{key}.png'
        img.save(assets_dir / name)
        exported[key] = f'res://{assets_dir.relative_to(ROOT).as_posix()}/{name}'
        return exported[key]

    layers = []
    unsupported = []
    for name, lines in sections:
        lower = name.lower()
        if lower == 'bgdef' or lower.startswith('bgctrl'):
            continue
        if not lower.startswith('bg'):
            continue
        values = section_dict(lines)
        if not values:
            continue
        kind = values.get('type', 'normal').strip().lower()
        layer_no = int(number(values.get('layerno', 0)))
        start = numbers(values.get('start', '0,0'), 2)
        delta = numbers(values.get('delta', '1,1'), 2)
        tile = numbers(values.get('tile', '0,0'), 2)
        spacing = numbers(values.get('tilespacing', '0,0'), 2)
        trans = values.get('trans', 'none').strip().lower()
        alpha = numbers(values.get('alpha', '256,0'), 2)
        mask = int(number(values.get('mask', 0)))
        common = {
            'name': name,
            'layer': layer_no,
            'start': start,
            'delta': delta,
            'tile': tile,
            'tileSpacing': spacing,
            'trans': trans,
            'alpha': alpha,
            'mask': mask,
        }
        if kind in ('normal', 'parallax'):
            if 'spriteno' not in values:
                unsupported.append(f'{name}: missing spriteno')
                continue
            group, image = (int(number(v)) for v in numbers(values['spriteno'], 2))
            common.update({'type': kind, 'sprite': export(group, image)})
            if kind == 'parallax' and any(abs(float(v)) > 1e-9 for v in numbers(values.get('width', '0,0'), 2)):
                unsupported.append(f'{name}: parallax width/xscale approximated by delta')
            layers.append(common)
        elif kind == 'anim':
            if 'actionno' not in values:
                unsupported.append(f'{name}: anim without actionno')
                continue
            action = int(number(values['actionno']))
            if action not in actions:
                unsupported.append(f'{name}: action {action} missing')
                continue
            frames = []
            for frame in actions[action]:
                frames.append({
                    'sprite': export(frame['group'], frame['image']),
                    'x': frame['x'],
                    'y': frame['y'],
                    'time': frame['time'],
                    'flip': frame['flip'],
                    'blend': frame['blend'],
                })
            common.update({'type': 'anim', 'action': action, 'frames': frames})
            layers.append(common)
        else:
            unsupported.append(f'{name}: unsupported type {kind}')

    if overlay:
        air_path = Path(overlay['air']).resolve()
        sff_path = Path(overlay['sff']).resolve()
        air_actions = parse_actions(parse_sections(air_path.read_text(encoding='latin-1')))
        action = int(overlay['action'])
        if action not in air_actions or not air_actions[action]:
            raise ValueError(f'overlay AIR action {action} missing or empty: {air_path}')
        overlay_sff = SffV2(sff_path.read_bytes())

        def export_overlay(group: int, image: int) -> str:
            key = f'ov_{group}_{image}'
            if key in exported:
                return exported[key]
            img = overlay_sff.sprite_png(group, image)
            name = f'{key}.png'
            img.save(assets_dir / name)
            exported[key] = f'res://{assets_dir.relative_to(ROOT).as_posix()}/{name}'
            return exported[key]

        frames = [{
            'sprite': export_overlay(frame['group'], frame['image']),
            'x': frame['x'] + int(overlay.get('x', 0)),
            'y': frame['y'] + int(overlay.get('y', 0)),
            'time': frame['time'],
            'flip': frame['flip'],
            'blend': frame['blend'],
        } for frame in air_actions[action]]
        layers.append({
            'name': overlay.get('name') or f'overlay action {action}',
            'layer': int(overlay.get('layer', 0)),
            'start': [0, 0],
            'delta': [1, 1],
            'tile': [0, 0],
            'tileSpacing': [0, 0],
            'trans': 'none',
            'alpha': [256, 0],
            'mask': 1,
            'type': 'anim',
            'action': action,
            'frames': frames,
            'overlaySource': _relative_source(air_path),
        })
        layers.sort(key=lambda item: (item['layer'], item['name']))

    if not layers:
        raise ValueError(f'no supported BG layers in {def_path}')

    camera_out = {
        'startX': number(camera.get('startx', 0)),
        'startY': number(camera.get('starty', 0)),
        'boundLeft': number(camera.get('boundleft', -25)),
        'boundRight': number(camera.get('boundright', 25)),
        'boundHigh': number(camera.get('boundhigh', -25)),
        'boundLow': number(camera.get('boundlow', 0)),
        'verticalFollow': number(camera.get('verticalfollow', 0.2)),
        'floorTension': number(camera.get('floortension', 0)),
        'tension': number(camera.get('tension', 50)),
    }
    player_out = {
        'p1StartX': number(player.get('p1startx', -70)),
        'p1StartY': number(player.get('p1starty', 0)),
        'p1Facing': number(player.get('p1facing', 1)),
        'p2StartX': number(player.get('p2startx', 70)),
        'p2StartY': number(player.get('p2starty', 0)),
        'p2Facing': number(player.get('p2facing', -1)),
    }
    # MVP playfield: keep both fighters inside the camera view instead of the original
    # +-1000 walking bound. The original bound is retained below for reference.
    camera_extent = max(abs(camera_out['boundLeft']), abs(camera_out['boundRight']))
    local_half = localcoord[0] / 2.0
    play_extent = max(camera_extent, local_half) * world_scale
    play_bounds = {
        'left': -int(round(play_extent - int(number(bound.get('screenleft', 15))) * world_scale)),
        'right': int(round(play_extent - int(number(bound.get('screenright', 15))) * world_scale)),
    }
    document = {
        'schemaVersion': 1,
        'stageId': stage_id,
        'displayName': display_name or clean(info.get('displayname')) or clean(info.get('name')) or stage_id,
        'name': clean(info.get('name')) or stage_id,
        'author': clean(info.get('author')),
        'source': str(def_path.relative_to(ROOT)).replace('\\', '/'),
        'sourceSha256': sha256(def_path),
        'sffSha256': sha256(sff_path),
        'localCoord': localcoord,
        'worldScale': world_scale,
        'zOffset': int(number(stage_info.get('zoffset', 190))),
        'startZoom': number(camera.get('startzoom', 1)),
        'camera': camera_out,
        'player': player_out,
        'bounds': {
            'left': int(number(bound.get('leftbound', -1000))),
            'right': int(number(bound.get('rightbound', 1000))),
            'screenLeft': int(number(bound.get('screenleft', 15))),
            'screenRight': int(number(bound.get('screenright', 15))),
        },
        'playBounds': play_bounds,
        'layers': layers,
        'unsupported': unsupported,
        'bgm': '',
        'thumbnail': '',
    }
    out_dir.mkdir(parents=True, exist_ok=True)
    stage_json = out_dir / f'{stage_id}.json'
    stage_json.write_text(json.dumps(document, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')

    thumb = (out_dir / 'thumbs' / f'{stage_id}.png')
    thumb.parent.mkdir(parents=True, exist_ok=True)
    render_thumbnail(document, thumb)
    document['thumbnail'] = f'res://{thumb.relative_to(ROOT).as_posix()}'
    stage_json.write_text(json.dumps(document, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    return document, unsupported


def render_thumbnail(document, path: Path):
    """Composite the stage at camera 0 into a 320x180 thumbnail."""
    scale = float(document['worldScale'])
    z = int(document['zOffset'])
    ground = 155.0
    y_shift = ground - z * scale
    canvas = Image.new('RGBA', (320, 180), (0, 0, 0, 255))
    cache = {}
    for layer in document['layers']:
        if layer['layer'] != 0:
            continue
        frames = layer.get('frames') or [{'sprite': layer['sprite'], 'x': 0, 'y': 0, 'flip': 0}]
        frame = frames[0]
        sprite_path = ROOT / frame['sprite'].replace('res://', '')
        img = cache.get(sprite_path)
        if img is None:
            img = Image.open(sprite_path).convert('RGBA')
            cache[sprite_path] = img
        if frame.get('flip'):
            img = img.transpose(Image.FLIP_LEFT_RIGHT)
        w = max(1, int(round(img.width * scale)))
        h = max(1, int(round(img.height * scale)))
        resized = img if (w, h) == img.size else img.resize((w, h), Image.NEAREST)
        base_x = layer['start'][0] * scale + frame.get('x', 0) * scale
        base_y = layer['start'][1] * scale + frame.get('y', 0) * scale + y_shift
        if layer['tile'][0] > 0:
            start_x = int(base_x) % max(1, w)
            while start_x > 0:
                start_x -= w
            x = start_x
            while x < 320:
                canvas.alpha_composite(resized, (int(x), int(base_y)))
                x += w + int(layer['tileSpacing'][0] * scale)
        else:
            canvas.alpha_composite(resized, (int(base_x), int(base_y)))
    canvas.convert('RGB').save(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--def', dest='def_path', type=Path, required=True)
    parser.add_argument('--out', type=Path, default=ROOT / 'data' / 'stages')
    parser.add_argument('--id', required=True)
    parser.add_argument('--display-name')
    parser.add_argument('--overlay-air', type=Path)
    parser.add_argument('--overlay-sff', type=Path)
    parser.add_argument('--overlay-action', type=int)
    parser.add_argument('--overlay-x', type=int, default=0)
    parser.add_argument('--overlay-y', type=int, default=0)
    parser.add_argument('--overlay-layer', type=int, default=0)
    parser.add_argument('--overlay-name')
    args = parser.parse_args()
    overlay = None
    if args.overlay_air or args.overlay_sff or args.overlay_action is not None:
        if not (args.overlay_air and args.overlay_sff and args.overlay_action is not None):
            parser.error('--overlay-air, --overlay-sff and --overlay-action are required together')
        overlay = {
            'air': str(args.overlay_air),
            'sff': str(args.overlay_sff),
            'action': args.overlay_action,
            'x': args.overlay_x,
            'y': args.overlay_y,
            'layer': args.overlay_layer,
            'name': args.overlay_name,
        }
    document, unsupported = import_stage(args.def_path.resolve(), args.out.resolve(), args.id,
                                         args.display_name, overlay)
    print(json.dumps({'stage': document['stageId'], 'layers': len(document['layers']),
                      'unsupported': unsupported}, indent=2, ensure_ascii=False))


if __name__ == '__main__':
    main()
