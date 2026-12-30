"""Audit a same-host Linux Terry match. No Windows or idle claim.
Run with python3 -B tools/rollback_l8_audit.py RUN [--baseline L7_RUN [--without-copies L8_CONTROL]] [--out receipt.json].
"""
import argparse
from collections import Counter
from hashlib import sha256
from itertools import groupby
import json
from pathlib import Path
import re

from rollback_l3_summary import check_frames, require, rows, stats
from rollback_l4_summary import L7, Samples, audit_wire, read, ticks

SEATS = ('p1', 'p2')
ROUNDS = {1: 1150, 2: 1150}
L7_BUILD = 0xBED21022


def frames(folder):
    raw = (folder/'p1/frames.csv').read_bytes()
    require(raw == (folder/'p2/frames.csv').read_bytes(), f'{folder}: seat CSVs differ')
    expected, events = {}, set()
    for row in rows(folder/'p1/frames.csv'):
        rd, f = map(int, (row['round'], row['frame']))
        require((rd - 1, f) == divmod(len(expected), 1150) and rd in ROUNDS and
                re.fullmatch('[0-9A-F]{16}', row['hash']), f'{folder}: invalid R{rd} F{f}')
        expected[rd, f] = row['hash']
        emitted = row['events'].split('|') if row['events'] else []
        for event in emitted:
            eid, kind = event.split('-', 1)
            key = rd, int(eid)
            require(kind and key not in events, f'{folder}: repeated event {key}')
            events.add(key)
        if f == 1149:
            require([s.split('-', 1)[1] for s in emitted][-2:] == ['Knockout', 'RoundEnded'],
                    f'{folder}: missing KO at R{rd} F{f}')
    require(len(expected) == 2300 and Counter(r for r, _ in events) == {1: 57, 2: 57}, 'Incomplete match')
    digest = sha256(('\r\n'.join(raw.decode('utf-8-sig').splitlines()) + '\r\n').encode()).hexdigest()
    check_frames(raw, 1, L7)
    return raw, expected, digest


def wire(base, expected):
    # Each key stores the first application timestamp. Unsequenced replies may be lost or repeated.
    first = {'tx': {}, 'rx': {}}
    counts = Counter({op+d: 0 for op in ('HashRequest', 'HashCopy') for d in ('Tx', 'Rx')})
    controls = {'rx': [], 'tx': []}
    for row in rows(base/'wire.csv'):
        op, direction = row['op'], row['dir']
        rd, f, stamp = int(row['round']), int(row['frame']), int(row['qpc'])
        value = int(row['value'], 16)
        secondary = op in ('InputBundle', 'HashRequest', 'HashCopy')
        require(int(row['channel']) == int(secondary), f'{base}: invalid channel for {op}')
        if op in ('Input', 'InputBundle'):
            continue
        require(direction in first and stamp > 0, f'{base}: invalid trace')
        key = op, rd, f, value
        if not secondary:
            controls[direction].append((op, rd))
        if op == 'HashRequest':
            require((rd, f) in expected and value == 0, f'{base}: malformed request {key}')
        if op == 'HashCopy':
            require(expected.get((rd, f)) == row['value'], f'{base}: wrong copy {key}')
            if direction == 'tx':
                require(('Hash', rd, f, value) in first['tx'] and
                        any(('HashRequest', rd, start, 0) in first['rx']
                            for start in range(max(0, f-15), f+1)), f'{base}: unsolicited copy {key}')
        if op == 'Hello':
            seat = int(base.name[1])-1 if direction == 'tx' else 2-int(base.name[1])
            fields = bytes([seat, 0, 255 if seat else 0, 2, 8, 23, 30, 2])
            require(value.to_bytes(8, 'little') == fields, f'{base}: unexpected Hello')
        first[direction].setdefault(key, stamp)
        counts[op+direction.title()] += 1
    order = [(op, 0) for op in ('Hello', 'Manifest', 'Ready')]
    for rd, n in ROUNDS.items():
        order += [('Open', rd)] + [('Hash', rd)]*n + [('Seal', rd)]
    require(counts['HashCopyTx'] <= 16*counts['HashRequestRx'], f'{base}: excessive copies')
    require(controls['rx'] == controls['tx'] == order, f'{base}: incomplete or reordered controls')
    for rd, n in ROUNDS.items():
        terminal = 'Hash', rd, n-1, int(expected[rd, n-1], 16)
        require(first['rx'][terminal] <= first['tx']['Seal', rd, 0, 0],
                f'{base}: sealed before the last reliable hash R{rd}')
    commits = list(rows(base/'commits.csv'))
    require(len(commits) == len(expected), f'{base}: missing confirmation calls')
    for t, ((rd, f), value) in zip(commits, expected.items()):
        require((int(t['round']), int(t['frame'])) == (rd, f) and
                int(t['enter']) <= int(t['record']) <= int(t['recorded']) <= int(t['send']) <=
                first['tx']['Hash', rd, f, int(value, 16)] <= int(t['end']),
                f'{base}: confirmation and hash handoff disagree at R{rd} F{f}')
    return first, counts


def timing(base, expected, received, hz):
    data = Samples()
    transitions = ticks(base, ROUNDS, data)
    audit_wire(base, [(*k, v) for k, v in expected.items()], transitions)
    last, credited, guards = {}, 0, []
    for key, group in groupby(rows(base/'ticks.csv'), lambda t: (t['round'], t['blocked'], t['entryNext'])):
        part = list(group)
        for t in part:
            rd = int(t['round'])
            entry = tuple(int(t[k]) for k in ('entryNext', 'entryConfirmed', 'entryVerified'))
            end = tuple(int(t[k]) for k in ('next', 'confirmed', 'verified'))
            require(entry == last.get(rd, (0, -1, -1)) and int(t['qpcHz']) == hz > 0 and
                    end[1] - entry[1] == int(t['commits']) and entry[2] <= end[2] <= end[1] < end[0] and
                    end[0]-end[2]-1 <= 128 and end[0]-end[1]-1 <= 8, f'{base}: discontinuous tick {entry}')
            last[rd] = end
            at_guard = entry[0]-entry[2]-1 == 128 and entry[0]-entry[1]-1 < 8
            if t['blocked'] not in ('terminalHash', 'predictionEnd'):
                require(at_guard == (t['blocked'] == 'hashes'), f'{base}: wrong guard label {entry}')
            # Tick duration has four decimal places in milliseconds.
            deadline = int(t['qpc']) + (float(t['updateMs']) + 0.0001)*hz/1000
            for f in range(entry[2]+1, end[2]+1):
                k = rd, f, int(expected[rd, f], 16)
                if received['Hash', *k] > deadline:
                    require(received.get(('HashCopy', *k), float('inf')) <= deadline,
                            f'{base}: verification before receipt R{rd} F{f}')
                    credited += 1
        if key[1] == 'hashes':
            a, b = part[0], part[-1]
            span = (int(b['qpc'])-int(a['qpc']))*1000/hz + float(b['pollApplyMs'])-float(a['pollApplyMs'])
            guards.append(dict(round=int(key[0]), next=int(key[2]), entryConfirmed=int(a['entryConfirmed']),
                               entryVerified=int(a['entryVerified']), exitVerified=int(b['verified']),
                               entries=len(part), entrySumMs=round(sum(float(t['periodMs']) for t in part), 4),
                               pollEndSpanMs=round(span, 4) if b['unblocked'] == '1' else None))
    require(set(transitions) == set(ROUNDS), f'{base}: incomplete terminal trace')
    return dict(terminalPostMs=[float(t['postMs']) if t['postMs'] else None for t in transitions.values()],
                hashGuards=guards, verifiedBeforeReliableRx=credited,
                updatesMs=stats(data.columns['updateMs'], True), missingPostDraw=data.counts['postMissing'],
                missingTerminalPostDraw=data.counts['terminalPostMissing'])


def audit(folder):
    raw, expected, normalized = frames(folder)
    wires = {seat: wire(folder/seat, expected) for seat in SEATS}
    hz = int(next(rows(folder/'p1/ticks.csv'))['qpcHz'])
    load = read(folder/'load.json')
    require(load['relayExit'] == 0 and load['elapsed'] > 0, 'Failed relay or invalid CPU sample')
    shaper = read(folder/'shaper.json') if (folder/'shaper.json').exists() else {}
    if load['profile'] in ('once', 'hold'):
        require(shaper.get('profile') == 'hash-' + load['profile'] and shaper['done'] and
                shaper['ackObserved'] and shaper['targets'], 'Missing intervention or ACK')
    elif load['profile'] == 'burst':
        burst = shaper.get('burst', {})
        require(burst.get('dropped', 0) and burst.get('hashBlocked', 0), 'Burst did not hit its target')
    else:
        require(load['profile'] == 'clean' and not shaper, 'Unexpected relay')
    seats = {}
    version = read(folder/"p1/report.json").get("wireVersion", 2)
    for i, seat in enumerate(SEATS):
        base = folder/seat
        report = read(base/'report.json')
        require(version in (2, 3) and report.get("wireVersion", 2) == version, 'Wire version mismatch')
        if version == 3:
            require(all(r['reliable'] == r['verified'] for r in report['rounds']), 'Reliable prefix missing at seal')
        p = report['profile']
        require(report['Seat'] == i and report['witness'] == bool(i) and report['trace'] and report['snapshotProtocol'] == 2 and
                report['Delay'] == 2 and report['Window'] == 8 and report['transport'] == 'Redundant' and
                report['matches'] == 1 and report['confirmed'] == p['hashMs']['count'] == 2300 and
                p['witnessMs']['count'] == 2300*int(report['witness']) and report['events'] == 114,
                f'{base}: wrong configuration or missing commits')
        seals = [(s['match'], s['round'], s['verified'], s['events'], s['P1Wins'], s['P2Wins'],
                  s['reason'], s['hash']) for s in report['rounds']]
        require(seals == [(1, rd, n, 57, rd, 0, 'Knockout', expected[rd, n-1]) for rd, n in ROUNDS.items()],
                f'{base}: incorrect round result')
        local, counts = wires[seat]
        remote = wires[SEATS[1-i]][0]
        for key, at in local['rx'].items():
            require(remote['tx'].get(key, float('inf')) <= at, f'{base}: unmatched or noncausal {key}')
        build, = [f & 0xffffffff for op, _, f, _ in local['tx'] if op == 'Hello']
        require(build == L7_BUILD and all((f & 0xffffffff) == build for op, _, f, _ in local['rx'] if op == 'Hello'),
                f'{base}: build mismatch')
        def transit(key):
            return (local['rx'][key]-remote['tx'][key])*1000/hz
        f2 = 1, 2, int(expected[1, 2], 16)
        copy = local['rx'].get(('HashCopy', *f2))
        target = shaper.get('targets', {}).get(str(i + 1))
        proof = None
        if target:
            rd, f = shaper['round'], shaper['frame']
            k = rd, f, int(expected[rd, f], 16)
            send = remote['tx']['Hash', *k]
            reliable = local['rx']['Hash', *k]
            shadow = local['rx'].get(('HashCopy', *k))
            request = local['tx'].get(('HashRequest', rd, f, 0))
            require(target['hash'] == expected[rd, f] and target['version'] == version
                    and send/hz <= target['firstS'] <= reliable/hz
                    and (reliable/hz - target['firstS'])*1000 >= shaper['holdMs'],
                    f'{base}: target or relay timestamps differ')
            if target.get('copiesDropped'):
                require(shadow is None and not any(k[0] == 'HashCopy' and k[1] == rd for k in local['rx']),
                        f'{base}: copy leaked through negative control')
            def offset(at):
                return round((at-send)*1000/hz, 4) if at is not None else None
            proof = dict(round=rd, frame=f, wireVersion=target['version'], holdMs=shaper['holdMs'], delayMs=shaper['delayMs'],
                         attempts=len(target['attempts']), copiesDropped=target.get('copiesDropped', 0), reliableMs=offset(reliable),
                         requestMs=offset(request), copyMs=offset(shadow))
        seats[seat] = dict(targetFromOriginalTx=proof, debug=report['debugBuild'], witness=report['witness'], cpuCorePercent=report['cpuCorePercent'],
                           logicalCpus=report['logicalCpus'], elapsedSeconds=report['elapsed'],
                           reconciliationYields=report['channels'].get('ReconciliationYields'),
                           txBytesSec=report['txBytesSec'], repairsSent=report['channels']['RepairsSent'],
                           trackWaitMs=p['waitMs'], totalWaitMs=p['totalWaitMs'], wire=dict(counts),
                           reliablePeakMs=round(max(transit(k) for k in local['rx'] if k[0] == 'Hash'), 4),
                           f2ReliableMs=round(transit(('Hash', *f2)), 4),
                           f2CopyFromOriginalMs=round((copy-remote['tx']['Hash', *f2])*1000/hz, 4) if copy else None,
                           **timing(base, expected, local['rx'], hz))
    display = load.get('display', 'headless')
    require(display in ('headless', 'x11'), 'Unknown display')
    if display == 'x11':
        require(all(s['missingTerminalPostDraw'] == 0 for s in seats.values()), 'Missing terminal PostDraw')
    return raw, dict(scope='Linux ' + display + ' loopback', terminalPostDrawVerified=display == 'x11',
                     run=folder.name, load=load, wireVersion=version, gameBuild=f'{build:08X}', snapshotProtocol=2, delay=2, window=8,
                     framesPerSeat=2300, eventsPerSeat=114, seals=seals, sha256=sha256(raw).hexdigest(),
                     crlfSha256=normalized, l7ReferenceMatched=normalized == L7, seats=seats)


def check_recovery(baseline, result, negative):
    # The single-direction experiment holds only R1 F2. The two controls
    # must actually stop at the verification guard, not at the input window.
    for case in (baseline, result, negative):
        seat = case['seats']['p2']
        target = seat['targetFromOriginalTx']
        require(case['scope'] == result['scope'] and case['sha256'] == result['sha256'] and
                case['wireVersion'] == (2 if case is baseline else 3) and
                case['seats']['p1']['targetFromOriginalTx'] is None and target and
                (target['round'], target['frame'], target['holdMs'], target['delayMs']) == (1, 2, 2265, 0),
                'Expected identical one-way R1 F2 hold fixtures')
        if case is result:
            require(not seat['hashGuards'] and seat['verifiedBeforeReliableRx'] > 0 and
                    target['copyMs'] is not None and 0 < target['requestMs'] <= target['copyMs'] < target['reliableMs'],
                    'No causal improvement from the earlier matching copies')
        else:
            require(target['copyMs'] is None and seat['verifiedBeforeReliableRx'] == 0 and
                    any(g['round'] == 1 and g['next'] == 130 and g['entryVerified'] == 1 and
                        g['entries'] > 1 and g['pollEndSpanMs'] and g['pollEndSpanMs'] > 0 for g in seat['hashGuards']),
                    'Control did not reproduce the expected wait')
    require(negative['seats']['p2']['targetFromOriginalTx']['copiesDropped'] > 0,
            'Negative control did not intercept any copies')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('run', type=Path)
    parser.add_argument('--baseline', type=Path)
    parser.add_argument('--without-copies', type=Path)
    parser.add_argument('--out', type=Path)
    args = parser.parse_args()
    raw, result = audit(args.run)
    result.update(strictIdleVerified=False, baselineBytesMatched=None)
    if args.baseline:
        prior, baseline = audit(args.baseline)
        require(args.baseline.resolve() != args.run.resolve() and baseline['gameBuild'] == f'{L7_BUILD:08X}' and
                baseline['wireVersion'] == 2 and result['wireVersion'] == 3 and
                baseline['scope'] == result['scope'] and prior == raw, 'Expected a distinct L7 control with byte-identical frames')
        for seat in SEATS:
            require(all(result['seats'][seat][k] == baseline['seats'][seat][k] for k in ('debug', 'witness')),
                    f'{seat}: control and candidate peer settings differ')
        result.update(baselineBytesMatched=True, baseline=baseline)
    if args.without_copies:
        require(args.baseline, 'A negative control also needs an L7 baseline')
        _, negative = audit(args.without_copies)
        check_recovery(baseline, result, negative)
        result.update(negativeControl=negative, recoveryVerified=True)
    text = json.dumps(result, indent=2, allow_nan=False)
    if args.out:
        with args.out.open('x', encoding='utf8') as stream:
            print(text, file=stream)
    print(text)
