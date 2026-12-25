"""Reopen completed audit NDJSONs and export only the root-player measurements and provenance."""
from __future__ import annotations

import argparse
import csv
import io
import json
from pathlib import Path

import native_compare as nc
from defence_evidence import DOCS, controllers, read_json, read_minus_two, require, static_table, verify_package
from defence_native import CHAR, ENTRY, OBSERVED, PINS, fixture, frame_rows, missing_coverage, trials


def select_run(directories, name):
    matches = []
    for root in directories:
        path = root / name / 'result.json'
        if path.is_file():
            result = read_json(path)
            if not result['missing']:
                matches.append((path.parent, result))
    require(len(matches) == 1, f'{name}: expected one complete run, got {len(matches)}')
    return matches[0]


def observations(folder, result, trial):
    spec = trial['scenario']
    name = spec['name']
    args = result['args']
    require(spec == result['scenario'], f'{name}: scenario mismatch')
    for seat in ('p1', 'p2'):
        expected = ENTRY if trial[seat] == CHAR else trial[seat]
        require(args[args.index('-' + seat) + 1] == expected, f'{name}: wrong {seat}')
    for player, power in trial['power'].items():
        require(args[args.index(f'-p{player}.power') + 1] == str(power), f'{name}: power mismatch')
    stage = fixture('empty_stage.def').replace(b'p2startx = -30', f"p2startx = {trial['p2X']}".encode())
    require(nc.sha256_bytes(stage) == result['stageSha256'], f'{name}: stage mismatch')
    rows, gate = nc.gate_trace(name, folder / f'{name}.ndjson', folder / f'{name}.stderr.log',
                               folder / f'{name}.scenario.json', spec, result['traceSha256'])
    require(not gate['errors'], f'{name}: {gate["errors"]}')
    start = next(r for r in rows if r['rec'] == 'start')
    require(start.get('observation') == 'cz-defence-airguard-v1', f'{name}: missing hooks')
    first = gate['done']['rs2FirstFrame']
    require(result['rs2'] == first, f'{name}: incorrect round start')
    frames = list(frame_rows(rows, first, spec, include_opening=name == 'hit_205'))
    missing = missing_coverage(name, frames)
    require(not missing, f'{name}: {missing}')
    opening = next(r for r in rows if r['rec'] == 'trace' and r['phase'] == 'before-command'
                   and r['frame'] == first)
    for actor in opening['actors']:
        if actor['role'] != 'root':
            continue
        seat = f"p{actor['p']}"
        require(actor['lf'] == spec[seat + 'Life'], f'{name}: {seat} initial life')
        if trial[seat] == CHAR:
            require(actor['mugenVer'] == [0, 5] and actor['ikemenVer'] == [0, 0, 0] and
                    actor['baseDef'] == 100, f'{name}: {seat} compatibility or defence mismatch')
    return frames


def summarize_edge(name, frames, model):
    life = int(name.split('_')[1])
    target = [r for r in frames if r['p'] == 2]
    observed = next(r for r in target if r['life'] == life and r['mt'] == 'H')
    rule = next((t for t in model[1:] if t['life'][0] <= life <= t['life'][1]), model[0])
    writes = '-2:1'
    if rule['life'] != 'always':
        writes += f"|-2:{float(rule['value']):g}"
    expected_damage = min(life, rule['damageBeforeLifeCap'][56]) if life else None
    hit = next((r for r in target if r['result'] == 1 and r['raw'] == 56), None)
    actual = hit['damage'] if hit else None
    paid = next((r['paid'] for r in target if hit and r['rel'] == hit['rel'] + 1), None)
    return {'life': life, 'frameInH': observed['rel'], 'writes': observed['defWrites'],
            'cd': observed['cd'], 'fd': observed['fd'], 'contact': hit['rel'] if hit else None,
            'damage': actual, 'paid': paid, 'staticDamage': expected_damage,
            'agrees': observed['defWrites'] == writes and observed['cd'] == rule['cd']
            and observed['onHit'] and observed['mulType'] == 0
            and observed['fd'] == rule['fdInH'] and actual == paid == expected_damage
            and (not hit or hit['fdAtContact'] == rule['fdInH'])}


def count_flags(totals, trial, row):
    """Count each measured Clone Zero root once. Frozen actors may also have hit pause or shake."""
    if row['rel'] < 0 or trial[f"p{row['p']}"] != CHAR:
        return
    kind = 'normal'
    if row['frozen']:
        kind = 'frozen'
    elif row['hp'] > 0:
        kind = 'hitPause'
    elif row['sh'] > 0:
        kind = 'hitShake'
    counts = totals.setdefault(kind, {'frames': 0, 'cleared': 0, 'airWrite': 0, 'defenceWrite': 0,
                                      'noAirGuard': 0, 'airborneGuard': 0})
    counts['frames'] += 1
    counts['cleared'] += row['resets'] > 0
    counts['airWrite'] += '-2:1' in row['airWrites'].split('|')
    counts['defenceWrite'] += row['defWrites'].startswith('-2:')
    counts['noAirGuard'] += row['nag']
    counts['airborneGuard'] += row['stt'] == 'A' and row['guardUpdated']


def export(directories, source, output):
    identity = read_json(directories[0] / 'identity.json')
    require(identity['assetless'] and identity['source'] == OBSERVED and
            identity['commit'] == PINS['upstream']['commit'], 'Expected the assetless observer build')
    for directory in directories[1:]:
        require(read_json(directory / 'identity.json') == identity, 'Cannot combine different builds or fixtures')
    for key, expected in verify_package(source).items():
        require(identity['character'][key] == expected, f'Original archive mismatch: {key}')
    for name, digest in identity['control'].items():
        require(nc.sha256_bytes(fixture(name)) == digest, f'Fixture mismatch: {name}')
    for key, name in (('fight', 'fight.def'), ('fx', 'empty_fx.def'), ('config', 'cz.ini')):
        require(nc.sha256_bytes(fixture(name)) == identity['character']['interface'][key], f'Fixture mismatch: {name}')

    rules = controllers(read_minus_two(source))
    model = list(static_table(rules))
    summary = {'identity': identity, 'cloneZeroFrames': {}, 'cases': [], 'edges': []}
    stream = io.StringIO(newline='')
    writer = None
    count = 0
    for trial in trials(rules):
        spec = trial['scenario']
        name = spec['name']
        folder, result = select_run(directories, name)
        frames = observations(folder, result, trial)
        if writer is None:
            writer = csv.DictWriter(stream, fieldnames=['case', *frames[0]], lineterminator='\n')
            writer.writeheader()
        for frame in frames:
            count_flags(summary['cloneZeroFrames'], trial, frame)
            record = {k: int(v) if isinstance(v, bool) else v for k, v in frame.items()}
            writer.writerow({'case': name, **record})
        summary['cases'].append({
            'name': name, 'lines': [count + 2, count + 1 + len(frames)], 'rs2': result['rs2'],
            'players': [ENTRY if trial[s] == CHAR else trial[s] for s in ('p1', 'p2')],
            'life': [spec['p1Life'], spec['p2Life']], 'powerOverrides': trial['power'],
            'p2X': trial['p2X'], 'stageSha256': result['stageSha256'],
            'scenarioSha256': nc.sha256_file(folder / f'{name}.scenario.json'),
            'traceSha256': result['traceSha256'],
        })
        count += len(frames)
        if name.startswith('edge_'):
            summary['edges'].append(summarize_edge(name, frames, model))
    data = stream.getvalue().encode('utf-8')
    summary['rows'] = count
    summary['csvSha256LF'] = nc.sha256_bytes(data)
    output.mkdir(exist_ok=True, parents=True)
    (output / 'defence-airguard-native.csv').write_bytes(data)
    (output / 'defence-airguard-manifest.json').write_text(
        json.dumps(summary, indent=2) + '\n', encoding='utf-8', newline='\n')
    print(f"{len(summary['cases'])} trials, {count} actor rows, {len(summary['edges'])} edges")
    for edge in summary['edges']:
        if not edge['agrees']:
            print('Measured/model discrepancy:', edge)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('directories', nargs='+', type=Path)
    parser.add_argument('--source', type=Path, required=True, help='the complete R17 archive')
    parser.add_argument('--output', type=Path, default=DOCS)
    options = parser.parse_args()
    export(options.directories, options.source, options.output)
