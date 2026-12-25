"""Read the pinned R19T summary or an authorized State -2 script, without running the game."""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
import math
import re
import struct
import zipfile
from pathlib import Path, PureWindowsPath

import native_compare as nc


DOCS = nc.ROOT / 'docs/clone-zero-import'
SOURCE = nc.ROOT / 'docs/r17/sources/clone-zero-2000.json'
PROBE = Path(__file__).resolve().parent / 'probe'
BASELINE_SHA = '571503f8d0b0e4d9b8b3394a1b62e6a258d5dc639b338230e1d768ffd6bf6f24'
CNS = 'Zero2k0_-2.cns'
# Last relative frame of interest, inclusive. State runs also cover gaps in samples.
WINDOWS = {
    'hit_205': 21, 'defense_5a_chain': 30, 'counter_5c_near': 77, 'counter_2c': 82,
    'block_205': 19, 'block_215': 60, 'special265_from_5c_block': 84,
    'high_jump': 48, 'hit_600': 39, 'air_normal_cancel_gate': 16,
    'special260_air_hit': 42, 'special260_ko': 42,
}


def read_json(path: Path):
    return json.loads(path.read_text(encoding='utf-8'))


def require(ok: bool, message: str):
    if not ok:
        raise ValueError(message)


def buttons(inputs, seat, frame):
    pressed = {button for window in inputs if window['seat'] == seat
               and window['startRS2'] <= frame < window['startRS2'] + window['lenRS2']
               for button in window['buttons']}
    order = 'up down left right a b c x y z s d w m'.split()
    return [button for button in order if button in pressed]


def export_baseline(output: Path):
    data = (DOCS / 'native-probe.json').read_bytes().replace(b'\r\n', b'\n')
    require(hashlib.sha256(data).hexdigest() == BASELINE_SHA, 'Expected the 1ad2c26 native-probe.json')
    report = json.loads(data)
    pins = read_json(PROBE / 'pinned-source.json')
    require(report['gate']['engineHash'] == pins['runtimeEngineSha256'] and
            report['gate']['probeSourceHash'] == pins['probeSourceSha256'], 'R19T provenance mismatch')
    cases = {item['case']: item for item in report['cases']}
    definitions = {item['name']: item for item in nc.build_cases()}
    frames = []
    for name, last in WINDOWS.items():
        case = cases[name]
        spec = definitions[name]
        require(case['scenario'] == nc.scenario_payload(spec) and
                all(spec[key] == val for key, val in case['stage'].items()), f'{name}: scenario/stage')
        errors = nc.validate(spec, case)
        require(not errors, f'{name}: {errors}')
        frames.extend(baseline_rows(case, last))
    output.parent.mkdir(parents=True, exist_ok=True)
    with output.open('w', encoding='utf-8', newline='') as handle:
        writer = csv.DictWriter(handle, fieldnames=list(frames[0]), lineterminator='\n')
        writer.writeheader()
        writer.writerows(frames)
    print(f'{len(WINDOWS)} archived cases, {len(frames)} rows, '
          f'{sum("S" in r["sources"] for r in frames)} samples')


def baseline_rows(case, last):
    def index(field):
        return {row['f']: row for row in case.get(field, [])}

    samples = index('samples')
    detailed = index('perFrame')
    first = index('p1States')
    second = index('p2States')
    drops = index('lifeChanges')
    guards = index('guardEvents')
    inputs = case['scenario']['inputs']
    for f in range(last + 1):
        a = samples.get(f, {}).get('p1', first.get(f, {}))
        b = samples.get(f, {}).get('p2', second.get(f, {}))
        detail = detailed.get(f, {})
        # Only the state number can be expanded from an interval. Never interpolate timers or cd/fd.
        p1 = next(run['st'] for run in case['p1Runs'] if run['first'] <= f <= run['last'])
        p2 = next(run['st'] for run in case['p2Runs'] if run['first'] <= f <= run['last'])
        sources = [('S', samples), ('P', detailed), ('1', first), ('2', second),
                   ('D', drops), ('G', guards)]
        yield {
            'case': case['case'], 'rel': f, 'frame': case['rs2Frame'] + f,
            'sources': 'R' + ''.join(key for key, table in sources if f in table),
            'p1Plan': '+'.join(buttons(inputs, 0, f)) or '-',
            'p2Plan': '+'.join(buttons(inputs, 1, f)) or '-',
            'p1st': p1, 'p1tm': a.get('tm'), 'p1y': a.get('y'), 'p1hp': a.get('hp'),
            'p1ctrl': a.get('ctrl'), 'p1hd': a.get('hd'), 'p2st': p2, 'p2tm': b.get('tm'), 'p2y': b.get('y'),
            'p2mt': b.get('mt'), 'p2stt': detail.get('p2stt'), 'p2ctrl': detail.get('p2ctrl'),
            'p2hp': b.get('hp'), 'p2sh': detail.get('p2sh'), 'p2lf': b.get('lf'),
            'p2cd': second.get(f, {}).get('cd'), 'p2fd': b.get('fd'),
            'damage': drops.get(f, {}).get('damage'), 'sourceFrame': drops.get(f, {}).get('sourceFrame'),
            'guardEntry': guards.get(f, {}).get('state'),
        }


def verify_package(path: Path):
    """Cross-check the supplied full archive against both R17 and the Windows R19T gate in memory."""
    manifest = read_json(SOURCE)
    digest = nc.sha256_file(path)
    require(digest == manifest['archiveSha256'], 'Expected the complete R17 archive')
    entries = sorted(manifest['files'], key=lambda f: PureWindowsPath(f['path']))
    parts = []
    with zipfile.ZipFile(path, metadata_encoding='gb18030') as archive:
        for entry in entries:
            data = archive.read(entry['path'])
            actual = nc.sha256_bytes(data)
            require(len(data) == entry['bytes'] and actual == entry['sha256'], entry['path'])
            parts.append(f"{entry['path']}:{len(data)}:{actual}")
    # Same relative path order and record format as native_compare.raw_source_hash on Win64.
    raw = nc.sha256_bytes('\n'.join(parts).encode('utf-8'))
    require(raw == read_json(DOCS / 'native-probe.json')['gate']['rawSourceHash'], 'R19T raw source mismatch')
    return {'archiveSha256': digest, 'members': len(parts), 'rawSourceHash': raw}


def read_minus_two(path: Path):
    """Accept the original ZIP or a repack of the seven scripts. Never extract any asset."""
    manifest = read_json(SOURCE)
    expected = {Path(entry['path']).name: entry for entry in manifest['files']}
    if path.suffix.lower() == '.zip':
        with zipfile.ZipFile(path) as archive:
            verified = {}
            for member in archive.infolist():
                name = Path(member.filename).name
                if name not in nc.RUNTIME_SCRIPTS:
                    continue
                info = expected[name]
                require(name not in verified and member.file_size == info['bytes'], f'Bad ZIP member: {name}')
                data = archive.read(member)
                require(hashlib.sha256(data).hexdigest() == info['sha256'], f'{name}: unexpected SHA-256')
                verified[name] = data
            require(set(verified) == set(nc.RUNTIME_SCRIPTS), 'ZIP is missing R17 scripts')
            return verified[CNS]
    data = (path / CNS if path.is_dir() else path).read_bytes()
    require(hashlib.sha256(data).hexdigest() == expected[CNS]['sha256'], f'{CNS}: unexpected SHA-256')
    return data


def controllers(data: bytes):
    # Ikemen compiler.go:7190-7255 uses Statedef, not the label following "State ".
    # Keep repeated triggers and their physical line numbers, skip comments and non-rule text.
    sections = []
    active = False
    current = None
    for number, raw in enumerate(data.splitlines(), 1):
        line = raw.partition(b';')[0].strip()
        if line.startswith(b'[') and line.endswith(b']'):
            header = line[1:-1].lower()
            current = None
            if not header.startswith(b'state '):
                active = re.fullmatch(rb'statedef\s+-2\s*', header) is not None
            elif active:
                current = {'line': number, 'fields': []}
                sections.append(current)
        elif current is not None and b'=' in line:
            key, value = line.split(b'=', 1)
            key = key.strip().lower().decode('ascii', errors='replace')
            if key.startswith(('trigger', 'flag')) or key in (
                    'type', 'value', 'ignorehitpause', 'onhit', 'multype', 'persistent', 'enabled', 'redirectid'):
                current['fields'].append([number, key, value.strip().decode('ascii', errors='replace')])
    rules = []
    for section in sections:
        fields = {key: value.lower() for _, key, value in section['fields']}
        if fields.get('type') == 'defencemulset' or (
                fields.get('type') == 'assertspecial' and
                any(k.startswith('flag') and v == 'noairguard' for k, v in fields.items())):
            rules.append(section)
    require(rules, f'No matching State -2 controllers in {CNS}')
    return rules


def tiers(rules):
    """Preserve the unconditional write and the following Life overrides in source order."""
    for rule in rules:
        fields = {key: val for _, key, val in rule['fields']}
        if fields['type'].lower() != 'defencemulset':
            continue
        trigger = fields['trigger1']
        if trigger == '1':
            yield rule['line'], None, None, fields['value']
        else:
            match = re.fullmatch(r'Life\s*=\s*\[(\d+),\s*(\d+)\]', trigger, re.I)
            require(match is not None, f'Unsupported Life expression: {trigger}')
            yield rule['line'], int(match[1]), int(match[2]), fields['value']


def float32(value):
    return struct.unpack('f', struct.pack('f', value))[0]


def static_table(rules):
    # MUGEN defaults, MT_H, defenceBase=100, attack=1, fall=super=1.
    # Use the pinned engine's float32 intermediates. Do not feed rounded R19T fd back in.
    for line, low, high, value in tiers(rules):
        custom = float32(1 / float32(float(value)))
        final = float32(float32(100 * custom) / 100)
        damage = {}
        for raw in (1, 13, 56, 125):
            scaled = max(1, raw * (1 / final))
            damage[raw] = math.floor(scaled + 0.5)
        yield {'line': line, 'life': [low, high] if low is not None else 'always',
               'value': value, 'cd': custom, 'fdInH': final, 'damageBeforeLifeCap': damage}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group(required=True)
    modes.add_argument('--baseline', type=Path, metavar='CSV', help='export existing observations')
    modes.add_argument('--source', type=Path, metavar='CNS_OR_ZIP', help='print verified rule fields locally')
    modes.add_argument('--package', type=Path, metavar='R17_ZIP', help='verify the complete original archive in memory')
    args = parser.parse_args()
    if args.baseline:
        export_baseline(args.baseline)
    elif args.package:
        print(json.dumps(verify_package(args.package), indent=2))
    else:
        rules = controllers(read_minus_two(args.source))
        print(json.dumps({'controllers': rules, 'staticOnly': list(static_table(rules))}, indent=2))


if __name__ == '__main__':
    main()
