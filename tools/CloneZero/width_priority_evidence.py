"""Export frame tables from gated NDJSON or verify the published numeric evidence offline."""
from __future__ import annotations

import argparse
import csv
import json
from collections import defaultdict
from pathlib import Path

import duel_control
import native_compare as nc
import width_priority as wp
from defence_evidence import DOCS, buttons, read_json, require


PUBLISHED = DOCS / 'width-priority'
TRADE = ['Hit', 'Miss', 'Dodge']


def group(case):
    state = case['state']
    if case['scenario']['name'].startswith('p'):
        return f'priority-{state}.csv'
    return 'width-specials.csv' if state >= 1000 else 'width-core.csv'


def pack(*values):
    return '/'.join(str(int(v)) if isinstance(v, bool) else str(v) for v in values)


def positions(event, zero):
    own = pack(event['from'], event['actor']['x'])
    other = pack(event['otherFrom'], event['otherTo'])
    if event['actor']['p'] == zero:
        return pack(own, other, event['overlap'])
    return pack(other, own, event['overlap'])


def width_row(events, phases, tick, zero, pair):
    z = pair[zero]
    o = pair[3 - zero]
    before = phases['before-command', zero]
    opponent = phases['before-command', 3 - zero]
    end = phases['end', zero]
    writes = events['wp_width', zero]
    track = events['wp_track', zero]
    turns = sorted(events['wp_auto', zero] + events['wp_turn', zero], key=lambda e: e['seq'])
    pushes = sorted(events['wp_push', zero] + events['wp_push', 3 - zero], key=lambda e: e['seq'])
    flow = sorted(writes + events['state_change', zero] + events['state_change', 3 - zero],
                  key=lambda e: e['seq'])
    return {
        'pause': tick['pausetime'], 'super': tick['supertime'], 'frozen': int(z['pz']),
        'hpBefore': before['hp'], 'shZ': z['sh'], 'Ztype': z['stt'], 'Otype': o['stt'],
        'Otype0': opponent['stt'], 'otherB0': opponent['body'][1],
        'flow': '|'.join('W' + str(e['actor']['edge'][0]) if e['kind'] == 'wp_width'
                         else ('Z' if e['actor']['p'] == zero else 'O') + str(e['actor']['st'])
                         for e in flow),
        'face0': before['f'], 'face': z['f'], 'faceO': o['f'],
        'turn': '|'.join(pack(e['kind'][3:], e['actor']['st'], e['actor']['tm'],
                              e['actor']['f']) for e in turns),
        'x0': before['x'], 'yZ': z['y'], 'edge0': before['edge'][0],
        'reset': len(events['wp_reset', zero]), 'prepared': phases['after-prepare', zero]['edge'][0],
        'writes': '|'.join(pack(e['caller'], e['actor']['st'], e['actor']['tm'], e['actor']['ae'],
                                e['before'][0], *e['actor']['edge']) for e in writes),
        'front': z['edge'][0], 'back': z['edge'][1], 'edgeEnd': end['edge'][0],
        'bodyF': z['body'][0], 'bodyB': z['body'][1], 'otherB': o['body'][1],
        'player': pack(*z['player']), 'size': pack(z['size'][0], z['size'][2]),
        'pushZ': int(z['push']), 'pushO': int(o['push']),
        'push': '|'.join(positions(e, zero) for e in pushes),
        'setVX': '|'.join(pack(e['caller'], e['actor']['st'], e['actor']['vx'])
                          for e in events['wp_vel', zero]),
        'vx': z['vx'],
        'add': '|'.join(pack(e['before'], e['amount'], e['actor']['x']) for e in events['wp_add', zero]),
        'bound': '|'.join(pack(e['before'], e['screen'], e['after']) for e in events['wp_bound', zero]),
        'screenOn': int(z['screenBound']), 'stageOn': int(z['stageBound']),
        'screen': pack(*z['screen']), 'stage': pack(*z['stage']),
        'track': '|'.join(pack(e['left'], e['right']) for e in track),
        'cam': z['cam'], 'camEnd': end['cam'], 'screenEnd': pack(*end['screen']),
    }


def priority_side(events, phases, actor, label):
    p = actor['p']
    col = phases['after-collision', p]
    end = phases['end', p]
    gates = events['wp_gate', p]
    require(len(gates) <= 1, 'Multiple gates for one root, inspect raw events')
    gate = gates[0] if gates else {}
    fields = {
        'type': actor['stt'] + actor['mt'], 'y': actor['y'], 'ctrl': int(actor['ctrl']), 'guard': int(actor['guard']),
        'immune': '|'.join(pack(h['flag'], h['time']) for h in actor['hitby'] if h['not']),
        'atk': actor['atk'], 'attr': actor['ha'], 'id': actor['hdid'], 'once': actor['once'],
        'set': '|'.join(pack(e['actor']['tm'], e['actor']['hdid'], e['actor']['hd'])
                        for e in events['wp_hitdef', p]),
        'priority': pack(actor['pri'], TRADE[actor['trade']]) if actor['ha'] > 0 else '',
        'check': actor['check'] if actor['ha'] > 0 else '', 'guardFlag': actor['gf'] if actor['ha'] > 0 else '',
        'route': gate.get('route', ''),
        'reverse': '' if gate.get('reverse') is None else int(gate['reverse']),
        'pass': int(gate['pass']) if gate else '', 'overlap': len(events['wp_overlap', p]),
        'hp': col['hp'], 'shake': col['sh'], 'ht': col['ht'], 'ct': col['ct'],
        'slide': col['slide'], 'hpEnd': end['hp'], 'ctrlEnd': int(end['ctrl']),
    }
    return {label + key[0].upper() + key[1:]: value for key, value in fields.items()}


def frame_rows(rows, case, first):
    spec = case['scenario']
    name = spec['name']
    zero = case['zero']
    other = 3 - zero
    by_frame = defaultdict(list)
    for row in rows:
        if row['frame'] >= first and row['rec'] in ('trace', 'event'):
            by_frame[row['frame']].append(row)
    for frame in range(first, spec['maxFrames']):
        t = frame - first
        events = defaultdict(list)
        phases = {}
        ticks = {}
        for r in by_frame[frame]:
            if r['rec'] == 'trace':
                ticks[r['phase']] = r
                for a in r['actors']:
                    if a['role'] == 'root':
                        phases[r['phase'], a['p']] = a
            elif r.get('actor', {}).get('role') == 'root':
                events[r['kind'], r['actor']['p']].append(r)
        geometry, = events['wp_pair', 1]
        pair = {1: geometry['actor'], 2: geometry['other']}
        z = pair[zero]
        o = pair[other]
        geo_z = geometry['p1p2' if zero == 1 else 'p2p1']
        geo_o = geometry['p2p1' if zero == 1 else 'p1p2']
        data = {'case': name, 't': t, 'frame': frame, 'zero': zero}
        for label, p in [('Z', zero), ('O', other)]:
            sample, = events['cz_input', p]
            expected = ''.join(buttons(spec['inputs'], p - 1, t))
            require(sample['buttons'] == expected, f'{name} t{t} P{p}: input mismatch')
            data['in' + label] = sample['buttons'] or '-'
        data.update({
            'stZ': z['st'], 'tmZ': z['tm'], 'aeZ': z['ae'], 'stO': o['st'], 'tmO': o['tm'],
            'endZ': phases['end', zero]['st'], 'endO': phases['end', other]['st'],
            'xZ': z['x'], 'xO': o['x'], 'endXZ': phases['end', zero]['x'], 'endXO': phases['end', other]['x'],
            'z12': int(geo_z), 'o12': int(geo_o), 'clsn11': int(geometry['tips']),
        })
        for label, p in [('Z', zero), ('O', other)]:
            contacts = events['cz_contact', p]
            require(all(e['attacker'] == 3 - p for e in contacts), 'Unexpected friendly contact')
            data['to' + label] = '|'.join(pack(e['attackState'], e['result'], e['delta']) for e in contacts)
            data['paid' + label] = sum(e['before'] - e['after'] for e in events['cz_life', p])
            data['life' + label] = phases['end', p]['lf']
        if name.startswith('p'):
            data.update({'v5': z['v5'], 'v9': z['v9'], 'fv1': z['fv1']})
            data['order'] = ''.join('Z' if e['actor']['p'] == zero else 'O' for e in
                                    sorted(events['wp_gate', zero] + events['wp_gate', other], key=lambda e: e['seq']))
            data.update(priority_side(events, phases, z, 'z'))
            data.update(priority_side(events, phases, o, 'o'))
        else:
            data.update(width_row(events, phases, ticks['before-command'], zero, pair))
        yield data


def fixture_hashes(case):
    hashes = {'stage': nc.sha256_bytes(wp.stage_data(case))}
    if case['control'] is not None:
        hashes.update({key: nc.sha256_bytes(value) for key, value in duel_control.files(case['control']).items()})
    return hashes


def source_rows(root, case):
    spec = case['scenario']
    name = spec['name']
    base = root / name
    result = read_json(base / 'result.json')
    require(result['case'] == case and result['hashes'] == fixture_hashes(case), f'{name}: setup mismatch')
    rows, gate = nc.gate_trace(name, base / f'{name}.ndjson', base / f'{name}.stderr.log',
                               base / f'{name}.scenario.json', spec, result['trace'])
    require(not gate['errors'], f'{name}: {gate["errors"]}')
    start, = [r for r in rows if r['rec'] == 'start']
    require(start['observation'] == 'cz-width-priority-v1', f'{name}: wrong observer')
    require(result['rs2'] == gate['done']['rs2FirstFrame'], f'{name}: wrong RS2')
    opening = next(r for r in rows if r['rec'] == 'trace' and r['phase'] == 'before-command'
                   and r['frame'] == result['rs2'])
    result['versions'] = {str(a['p']): [a['mugenVer'], a['ikemenVer']]
                          for a in opening['actors'] if a['role'] == 'root'}
    return result, list(frame_rows(rows, case, result['rs2']))


def write_csv(path, rows):
    with path.open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]), lineterminator='\n')
        writer.writeheader()
        writer.writerows(rows)


def index_row(case, rows, start):
    spec = case['scenario']
    name = spec['name']
    summary = {'case': name, 'table': group(case), 'line': start, 'lastLine': start + len(rows) - 1,
               'zero': case['zero'], 'entry': case['state'], 't0': rows[0]['frame']}
    for side in ('Z', 'O'):
        summary['contactsTo' + side] = '|'.join(pack(r['t'], r['to' + side]) for r in rows if r['to' + side])
        summary['loss' + side] = 1500 - int(rows[-1]['life' + side])
    if name.startswith('p'):
        mark = 24 if case['state'] == 260 else 32
        row = rows[mark]
        summary['focus'] = mark
        summary['geometry'] = pack(row['z12'], row['o12'], row['clsn11'])
        for side in ('z', 'o'):
            summary[side + 'Priority'] = row[side + 'Priority']
            summary[side + 'Gate'] = pack(row[side + 'Route'], row[side + 'Reverse'], row[side + 'Pass'])
            summary[side + 'Stop'] = pack(row[side + 'Hp'], row[side + 'Shake'], row[side + 'Ht'],
                                         row[side + 'Ct'], row[side + 'HpEnd'])
            summary[side + 'Ctrl'] = next((r['t'] for r in rows[mark:] if int(r[side + 'CtrlEnd'])), '')
    return summary


def export(roots, out):
    identity = read_json(roots[0] / 'identity.json')
    for root in roots[1:]:
        require(identity == read_json(root / 'identity.json'), 'Cannot pool distinct runtime identities')
    manifest = {'runtime': identity, 'trials': {}, 'tables': {}}
    tables = defaultdict(list)
    index = []
    for case in wp.trials():
        name = case['scenario']['name']
        matches = [root for root in roots if (root / name / 'result.json').is_file()
                   and read_json(root / name / 'result.json')['case'] == case]
        require(len(matches) == 1, f'{name}: expected one matching measurement, found {len(matches)}')
        result, rows = source_rows(matches[0], case)
        manifest['trials'][name] = result
        table = tables[group(case)]
        index.append(index_row(case, rows, len(table) + 2))
        table.extend(rows)
        print(f'{name}: {len(rows)} frames', flush=True)
    out.mkdir(parents=True, exist_ok=False)
    tables['index.csv'] = index
    for filename, data in tables.items():
        write_csv(out / filename, data)
        manifest['tables'][filename] = {'sha256': nc.sha256_file(out / filename), 'rows': len(data)}
    (out / 'manifest.json').write_bytes((json.dumps(manifest, indent=2) + '\n').encode('utf-8'))


def verify_priority(name, state, rows):
    t = 24 if state == 260 else 32
    pri = 6 if state == 260 else 5
    damage = 125 if state == 260 else 90
    tag = name.split('_', 1)[1]
    r = rows[t]
    if state == 265:
        require(rows[8]['toO'] == '400/1/56' and rows[9]['paidO'] == '56', f'{name}: opener')
    if tag != 'early':
        require(r['stZ'] == str(state) and r['zPriority'] == f'{pri}/Hit' and r['aeZ'] == '8'
                and r['zCheck'] == '2', f'{name}: no focal HitDef')
    if tag.startswith(('low', 'tie', 'high', 'apart')):
        geometry = r['z12'] + r['o12'] + r['clsn11']
        require(geometry == ('110' if tag.startswith('apart') else '111'), f'{name}: geometry')
        other = pri - int(tag.startswith('low')) + int('high' in tag)
        require(r['oPriority'] == f'{other}/Hit', f'{name}: wrong reference priority')
        require(r['toZ'] == ('200/1/37' if other >= pri else '') and
                r['toO'] == (f'{state}/1/{damage}' if other <= pri else ''), f'{name}: contact')
        if other != pri:
            lower = 'z' if pri < other else 'o'
            require(r[lower + 'Reverse'] == '1' and r[lower + 'Pass'] == '0', f'{name}: reverse check')
        else:
            require(r['endZ'] == r['endO'] == '5000' and r['zHpEnd'] == r['oHpEnd'] == '0',
                    f'{name}: trade state')
    if tag == 'tips':
        require((r['z12'], r['o12'], r['clsn11']) == ('0', '0', '1') and not r['toZ'] and not r['toO'],
                f'{name}: Clsn1 alone')
    if tag in ('short', 'long', 'veil'):
        lower = 'z' if tag == 'short' else 'o'
        require(r[lower + 'Reverse'] == '0' and r[lower + 'Pass'] == '1', f'{name}: reverse miss')
    if tag in ('veil', 'immune'):
        require(r['oImmune'] and r['zRoute'] == 'attr' and not r['toO'], f'{name}: NotHitBy')
    if tag in ('stand', 'crouch'):
        expected = '1/125' if tag == 'crouch' and state == 260 else '2/0'
        require(r['oGuard'] == '1' and r['toO'] == f'{state}/{expected}', f'{name}: guard')
    if tag in ('double', 'cut', 'extend'):
        payments = [int(x['paidZ']) for x in rows if int(x['paidZ'])]
        require(payments == {'double': [37, 19], 'cut': [], 'extend': [19]}[tag], f'{name}: pulses')
    if tag.startswith('return'):
        offset = int(tag[-1])
        contact = rows[t + offset]
        require(not contact['zSet'] and contact['zPriority'] == f'{pri}/Hit', f'{name}: retained HitDef')
        require(contact['oReverse'] == str(int(offset < 3)) and
                contact['toZ'] == ('200/1/37' if offset == 3 else '') and
                contact['toO'] == (f'{state}/1/{damage}' if offset < 3 else ''), f'{name}: active window')


def verify_width(data):
    for state, times in [(260, [8, 9, 10, 11]), (265, [22, 23])]:
        for label in ('hit', 'whiff', 'wall_r', 'wall_l', 'tight_r', 'tight_l'):
            name = f'w{state}_{label}'
            rows = data[name]
            active = [int(r['t']) for r in rows if r['front'] == '20']
            require(active == times and all(rows[i]['aeZ'] == '3' for i in active), f'{name}: window')
            require(rows[times[-1] + 1]['prepared'] == '0', f'{name}: reset')
            for i in active:
                require(rows[i]['player'] == '0/0' and rows[i]['size'] == '-16/15', f'{name}: size')
        for label, sign in [('r', 1), ('l', -1)]:
            r = data[f'w{state}_tight_{label}'][times[0]]
            require(r['bound'] == pack(130 * sign, 125 * sign, 125 * sign), f'{state}: front clamp')
    require(data['w_map'][8]['xZ'] == '93' and data['w_map'][21]['bound'] == '101/101/100', 'Map limit')
    require(data['w_map100'][8]['bound'] == '103.5/103.5/100' and data['w_map1000'][8]['xZ'] == '103.5',
            'Map clamp during active Width')
    require(data['w_push'][9]['push'] == data['w_push_idle'][9]['push'] == '0/-8.5/10/18.5/17' and
            not data['w_overlap'][9]['push'], 'Push isolation')
    require(data['w_interrupt'][9]['edgeEnd'] == '20' and data['w_interrupt'][10]['front'] == '0',
            'Interrupted Width')
    for side, sign in [('', 1), ('_l', -1)]:
        require(float(data['w260_move' + side][12]['cam']) == 6.5 * sign and
                float(data['w265_move' + side][24]['cam']) == 3.75 * sign and
                data['w0_move' + side][12]['cam'] == '0', 'Camera')
    for state, time in [(260, 10), (265, 19)]:
        require(data[f'w{state}_turn'][time]['turn'] == f'turn/{state}/0/-1', 'Scripted turn')
    for name, time, value in [('w1000_near', 16, 0), ('w1300_far', 74, 30),
                              ('w1400_far', 100, 0), ('w1400_mid', 74, 50)]:
        require(data[name][time - 1]['front'] == '20' and data[name][time]['front'] == str(value),
                f'{name}: Width exit')
    for name in ('w_pause', 'w_super'):
        hold = [r for r in data[name] if r['frozen'] == '1']
        require(len(hold) == 5 and all(r['front'] == '20' and not r['writes'] and r['reset'] == '0'
                                       for r in hold), f'{name}: frozen width')


def verify(folder):
    manifest = read_json(folder / 'manifest.json')
    identity = manifest['runtime']
    require(identity['commit'] == wp.dn.PINS['upstream']['commit'] and identity['observed'] == wp.OBSERVED
            and identity['patch'] == wp.PATCH_HASH and identity['assetless'], 'Unexpected runtime lineage')
    require(identity['character']['archiveSha256'] == read_json(wp.dn.SOURCE)['archiveSha256'], 'Wrong package')
    cases = list(wp.trials())
    expected = [case['scenario']['name'] for case in cases]
    require(list(manifest['trials']) == expected, 'Incomplete or reordered case matrix')
    data = defaultdict(list)
    index = {}
    tables = {group(case) for case in cases} | {'index.csv'}
    for filename in sorted(tables):
        path = folder / filename
        raw = path.read_bytes().replace(b'\r\n', b'\n')
        rows = list(csv.DictReader(raw.decode('utf-8').splitlines()))
        require(manifest['tables'][filename] == {'sha256': nc.sha256_bytes(raw), 'rows': len(rows)},
                f'{filename}: wrong table checksum or length')
        if filename == 'index.csv':
            require([r['case'] for r in rows] == expected, 'Index mismatch')
            index = {r['case']: r for r in rows}
            continue
        for line, r in enumerate(rows, 2):
            entry = index[r['case']]
            require(entry['table'] == filename and int(entry['line']) + int(r['t']) == line,
                    f'{filename}: row outside indexed interval')
            data[r['case']].append(r)
    for case in cases:
        spec = case['scenario']
        name = spec['name']
        result = manifest['trials'][name]
        require(result['case'] == case and result['hashes'] == fixture_hashes(case), f'{name}: fixtures')
        rows = data[name]
        first = result['rs2']
        require(len(rows) == spec['maxFrames'] - first, f'{name}: incomplete window')
        summary = index_row(case, rows, int(index[name]['line']))
        require(all(index[name][key] == str(value) for key, value in summary.items()), f'{name}: bad summary')
        for t, r in enumerate(rows):
            require((r['t'], r['frame'], r['zero']) == (str(t), str(first + t), str(case['zero'])),
                    f'{name}: discontinuity at {t}')
            for label, seat in [('Z', case['zero'] - 1), ('O', 2 - case['zero'])]:
                held = ''.join(buttons(spec['inputs'], seat, t)) or '-'
                require(r['in' + label] == held, f'{name}: {label} input at {t}')
                if name.startswith('p'):
                    prior_life = int(rows[t - 1]['life' + label]) if t else 1500
                    contact = rows[t - 1]['to' + label] if t else ''
                    delta = int(contact.split('/')[-1]) if contact else 0
                    require(prior_life - int(r['life' + label]) == int(r['paid' + label]) == delta,
                            f'{name}: {label} damage at {t}')
        if name.startswith('p'):
            verify_priority(name, case['state'], rows)
    verify_width(data)
    print(f'{len(cases)} trials, {sum(map(len, data.values()))} frames verified. Engine {identity["engine"]}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument('--export', type=Path, nargs='+', metavar='RAW_DIR')
    mode.add_argument('--verify', type=Path, nargs='?', const=PUBLISHED, metavar='TABLE_DIR')
    parser.add_argument('--output', type=Path, default=nc.ROOT / 'build/wp-tables')
    args = parser.parse_args()
    if args.export:
        export(args.export, args.output)
    else:
        verify(args.verify)


if __name__ == '__main__':
    main()
