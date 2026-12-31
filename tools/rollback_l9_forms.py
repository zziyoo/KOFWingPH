"""Audit the clean Linux D2 grids for all 18 public Terry form and stage pairs."""
import argparse
from collections import Counter
from hashlib import sha256
from itertools import product
import json
from pathlib import Path
import re

from rollback_l3_summary import require, rows
from rollback_l4_summary import read
from rollback_l8_audit import L7_BUILD, SEATS, samples, timing, waits, wire
from rollback_l8_pair import assemblies
from rollback_l9_jit import first_events

FORMS = ('Default', 'Mode 2', 'RB2')
STAGES = ('wing-galaxy', 'wing-gears')
# Concatenate L7's 18 Linux LF frames.csv files in arena / P1 / P2 order.
REFERENCE = 'fa16b47359fcc2f6b2ba5fa4ba8f9d712bcdb14bb2a49fcbf32396f1940948f6'


def case(folder, build, version, label, release):
    arena, p, q = map(int, label)
    length, events = (1301, 64) if p == 2 else (1150, 57)
    rounds = {1: length, 2: length}
    load = read(folder/'load.json')
    require(load['assemblies'] == build and load['sameAssemblies'] and load['witness'] and
            (load['profile'], load['display'], load['delay'], load['matches']) == ('clean', 'headless', 2, 1)
            and load['transport'] == 'Redundant' and not load['relayExits'], f'{folder}: configuration')
    raw = (folder/'p1/frames.csv').read_bytes()
    require(raw == (folder/'p2/frames.csv').read_bytes(), f'{folder}: unequal frames')
    expected, inputs, emitted = {}, {}, set()
    for row in rows(folder/'p1/frames.csv'):
        rd, f = int(row['round']), int(row['frame'])
        require((rd-1, f) == divmod(len(expected), length) and re.fullmatch('[0-9A-F]{16}', row['hash']),
                f'{folder}: frame continuity')
        expected[rd, f] = row['hash']
        inputs[rd, f] = int(row['p1']), int(row['p2'])
        for event in row['events'].split('|') if row['events'] else []:
            number, kind = event.split('-', 1)
            key = rd, int(number)
            require(kind and key not in emitted, f'{folder}: duplicate event')
            emitted.add(key)
    require(len(expected) == 2*length and Counter(rd for rd, _ in emitted) == {1: events, 2: events},
            f'{folder}: unexpected script result')
    links = [wire(folder/s, expected, inputs, rounds, 2, 'Redundant', forms=(p, q), arena=arena)[0] for s in SEATS]
    pattern = r'\[LAN\] manifest=([0-9A-F]{64}) p1=' + FORMS[p] + ' p2=' + FORMS[q] + ' stage=' + STAGES[arena]
    manifests = set()
    rollbacks = 0
    for i, seat in enumerate(SEATS):
        base = folder/seat
        log = (folder/('join.txt' if i else 'host.txt')).read_text()
        signature, = re.findall(pattern, log)
        manifests.add(signature)
        r = read(base/'report.json')
        require('ERROR:' not in log and '[LAN] stopped' not in log and r['debugBuild'] == (not release) and
                r.get('wireVersion', 2) == version and r['snapshotProtocol'] == 2 and r['Seat'] == i and
                r['Delay'] == 2 and r['Window'] == 8 and r['transport'] == 'Redundant' and r['trace'] and
                r['witness'] == bool(i) and r['profile']['witnessMs']['count'] == 2*length*i and
                r['confirmed'] == r['profile']['hashMs']['count'] == 2*length and r['events'] == 2*events and
                r['feedback']['edges'] == (20 if i else 74 if p == 2 else 66), f'{base}: session')
        require([(s['round'], s['verified'], s['reliable'] if version == 3 else s['verified'],
                  s['P1Wins'], s['P2Wins'], s['hash'], s['reason'], s['events']) for s in r['rounds']] ==
                [(rd, length, length, rd, 0, expected[rd, length-1], 'Knockout', events) for rd in rounds],
                f'{base}: seal')
        local = links[i]
        require(all((f & 0xffffffff) == L7_BUILD for op, rd, f, _ in local['tx'] if op == 'Hello') and
                all(links[1-i]['tx'].get(k, float('inf')) <= at for k, at in local['rx'].items()),
                f'{base}: unmatched message')
        samples(base, r, False, inputs, rounds, variable_edges=p == 2)
        t = timing(base, expected, local['rx'], 10**9, rounds, None)
        w = waits(base, r)
        require(version == 2 or (w is not None and t['cpuSamples'] == t['updatesMs']['n']), f'{base}: timing')
        starts = [(e, f) for e, f, _ in first_events(base, list(rows(base/'ticks.csv')))]
        require(starts == [('MoveStarted', 11), ('ProjectileBlocked', 35 if p == 0 else 37), ('ThrowHit', 196)],
                f'{base}: first events')
        rollbacks += sum(s['RollbackCount'] for s in r['rounds'])
    require(len(manifests) == 1, f'{folder}: different manifest digests')
    return raw, manifests.pop(), rollbacks, len(expected), len(emitted)


def grid(root, baseline, candidate, release):
    builds = assemblies(baseline), assemblies(candidate)
    total = Counter()
    manifests = set(), set()
    digest = sha256()
    for a, b, c in product('01', '012', '012'):
        label = a + b + c
        left, right = [case(root/f'v{v}-{label}', builds[i], 2+i, label, release)
                       for i, v in enumerate((7, 9))]
        require(left[0] == right[0], f'First unequal configuration {label}')
        digest.update(left[0])
        for i, result in enumerate((left, right)):
            manifests[i].add(result[1])
        print(label, sha256(left[0]).hexdigest(), left[2], right[2])
        total.update(framesPerSeat=left[3], eventsPerSeat=left[4], pairs=1,
                     baselineRollbacks=left[2], candidateRollbacks=right[2])
    require([len(s) for s in manifests] == [18, 18], 'Repeated manifest')
    require(digest.hexdigest() == REFERENCE, 'Different L7 form or stage reference')
    print(json.dumps(dict(total, sha256=digest.hexdigest())))


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('root', type=Path)
    p.add_argument('baseline', type=Path)
    p.add_argument('candidate', type=Path)
    p.add_argument('--release', action='store_true', help='Expect the native Linux Release executable')
    args = p.parse_args()
    grid(args.root, args.baseline, args.candidate, args.release)
