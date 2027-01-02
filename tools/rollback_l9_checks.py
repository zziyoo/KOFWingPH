"""Check fail-closed cases and challenge the auditor on disposable copies of an actual run."""
import argparse
from contextlib import contextmanager
from copy import deepcopy
import csv
from itertools import product
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory

from rollback_l3_summary import require, rows
from rollback_l8_audit import SEATS, audit, check_recovery
from rollback_l9_overlap import covering, intersections, shift


def check_overlap():
    # A slow display can span most of the OTHER seat's update. PostDraw
    # includes the update, so subtract the render interval from its end.
    from rollback_l9_overlap import displays, timeline
    with TemporaryDirectory() as name:
        directory = Path(name)
        (directory/'p1').mkdir()
        file = directory/'p1/ticks.csv'
        header = 'round,qpcHz,qpc,updateMs,postMs,renderMs\n'
        tick = '3,1000000000,9000000,4,307,300\n'
        file.write_text(header + tick, encoding='ascii')
        require(timeline(directory, 'p1') == {3: [(9_000_000, 13_000_000, 4)]} and
                timeline(directory, 'p1', draw=True) == {3: [(16_000_000, 316_000_000, 300)]},
                'Incorrect draw boundaries')
        for invalid in ('3,1000000000,9000000,4,,', tick.replace(',307,', ',30,'), tick + tick):
            file.write_text(header + invalid, encoding='ascii')
            try:
                timeline(directory, 'p1', draw=True)
            except ValueError:
                continue
            raise ValueError('Accepted invalid draw timestamps')
        require(displays(directory) is None, 'Unexpected display markers')
        (directory/'host.pid').write_text('10')
        (directory/'join.pid').write_text('20')
        (directory/'p1-display.txt').write_text('p1 10 :100')
        for label, count in ((':100', 1), (':101', 2)):
            (directory/'p2-display.txt').write_text('p2 20 ' + label)
            require(displays(directory) == count, 'Wrong display count')
        (directory/'p2-display.txt').write_text('p2 10 :101')
        try:
            displays(directory)
        except ValueError:
            pass
        else:
            raise ValueError('Accepted another seat’s PID')

    # Exhaust the occupancy patterns of two tiny clocks. A real update
    # boundary must not count twice, even for a span rotated across zero.
    def spans(bits):
        result = []
        for i, busy in enumerate(bits):
            if busy:
                start = result.pop()[0] if i and bits[i-1] else i
                result.append((start, i+1))
        return result

    for n in range(1, 7):
        for x, y in product(product((False, True), repeat=n), repeat=2):
            a, b = spans(x), spans(y)
            for offset in range(n):
                rotated = shift(b, n, offset)
                overlap = intersections(a, rotated)
                expected = [x[t] and y[(t-offset) % n] for t in range(n)]
                require(sum(q-p for p, q in rotated) == sum(y) and
                        sum(q-p for p, q in overlap) == sum(expected) and
                        [covering(overlap, t) for t in range(n)] == expected, 'Incorrect rotated overlap')


def check_clock():
    from rollback_l9_clock import MS, SEC, clusters, offsets, pack
    # Read-completion deltas belong to (left,right]. The counter at the
    # left edge is already in the prior window.
    stamps = [k*100*MS for k in range(50)]
    ticks = [int(k >= 9)+int(k >= 10)+3*int(k >= 20)+2*int(k >= 33) for k in range(50)]
    for hz, expected in ((100, [10, 30, 20]), (200, [5, 15, 10])):
        require(offsets(stamps, ticks, hz, 2*SEC) == expected, 'Wrong host sample boundary or unit')
    history = [(t*MS, v*MS) for t, v in [(0, 0), (900, 51), (1000, 50), (1200, 80), (1666, 90),
                                          (2044, 70), (2550, 60), (3300, 70), (4200, 60)]]
    require(clusters(history, 50) == (SEC, 3200*MS, [1200*MS, 2550*MS]) and
            pack([1.1, 1.2, 2.3, 4.6])['median'] == 1.75, 'Incorrect trimmed clusters or median')


def check_held_paths():
    """A held Hash can be dropped after release. ACK of a later attempt is not proof of delivery of the release."""
    from rollback_l9_ordered import HOLDS, check_hold
    for n in (3, 10):
        require(HOLDS.get((n, 2, 328, 3175)) == '1' and HOLDS.get((n, 5, 2, 2225)) == '2',
                'Observed intervention must face the original sender')
    require(HOLDS.get((3, 4, 722, 2625)) == '2' and
            all(k not in HOLDS for k in ((1, 2, 328, 3175), (3, 2, 328, 3176), (3, 4, 328, 3175))),
            'Unexpected observed intervention')
    target = dict(sequence=843, firstS=10., ackS=14., passS=13.7, attempts=[
        dict(datagram=43, arrivalS=10., action='drop'),
        dict(datagram=48, arrivalS=11., action='release', dueS=12.625, releaseS=12.626),
        dict(datagram=97, arrivalS=13.7, action='pass')])
    later = (13_701_000_000, 13_741_000_000, 843)
    for sent in (0, 12_649_000_000):
        receipts = [(12_627_000_000, sent, 843), later]
        release = check_hold(target, receipts, 2625, 12_648_000_000 if sent else 13_740_000_000)
        require(release['atJitterMs'] == 2627 and release['forwardedMs'] == (2649 if sent else None)
                and release['extraAttempts'] == 1 and release['suppressed'] == 1, 'Wrong release path')
    for change in (lambda t: t.update(sequence=0), lambda t: t.update(ackS=12.63),
                   lambda t: t.update(ackS=13.718), lambda t: t.update(ackS=13.748),
                   lambda t: t['attempts'].pop(), lambda t: t['attempts'][1].update(releaseS=12.628),
                   lambda t: t['attempts'][1].update(action='drop')):
        altered = deepcopy(target)
        change(altered)
        try:
            check_hold(altered, [(12_627_000_000, 0, 843), later], 2625, 13_740_000_000)
        except ValueError:
            continue
        raise ValueError('Accepted inconsistent two-relay observations')
    # When neither packet survives the second relay, only a failed-run
    # audit is possible. The same capture must not qualify as recovery.
    from rollback_l9_timeout import lost_release
    del target['ackS']
    target['hash'] = 'FE017EE590314521'
    target['firstS'] = target['attempts'][0]['arrivalS'] = 10.4
    route = dict(profile='jitter', toGuest=dict(received=82))
    row = dict(op='Hash', version='3', round='5', frame='2', sender='1', value=target['hash'],
               sequence='843', sentNs='')
    lost = [dict(row, seq='34', arrivalNs='12627000000'), dict(row, seq='81', arrivalNs='13701000000')]
    result = lost_release(target, lost, route)
    require(result['jitterLosses'] == [34, 81] and result['suppressed'] == 1, 'Incorrect held losses')
    try:
        check_hold(target, [(int(a['arrivalNs']), 0, 843) for a in lost], 2225, 12_636_000_000)
    except ValueError:
        pass
    else:
        raise ValueError('Accepted recovery without delivery')
    for change in (dict(seq='82'), dict(seq='34'), dict(sentNs='13750000000'), dict(value='0'),
                   dict(version='2'), dict(sender='2'), dict(sequence='844'), dict(arrivalNs='1370000000')):
        try:
            lost_release(target, [lost[0], dict(lost[1], **change)], route)
        except ValueError:
            continue
        raise ValueError('Accepted corrupted timeout evidence')


def check_barriers():
    """A dropped Open, its successful retry and both round seals."""
    from types import SimpleNamespace
    from rollback_l9_ordered import inspect_barriers, write

    # Two peers have the same submitted order. The first P1 Open cannot
    # reach P2. The gap between attempts includes a scheduled jitter loss.
    hello, opening, bundle, ending = [(op, 1, 0, 0) for op in ('Hello', 'Open', 'InputBundle', 'Seal')]
    def wire():
        return ({'tx': {hello: 1, opening: 2, bundle: 3, ending: 110_000_000},
                 'rx': {hello: 1, opening: 100_000_000, bundle: 3, ending: 220_000_000}},)
    wires = dict(p1=wire(), p2=wire())
    stats = dict(toGuest=dict(received=36), toHost=dict(received=12))
    capture = SimpleNamespace(incoming={}, sent={})
    for side, seq, op, ns in [(1, 34, 4, 10), (0, 11, 4, 20), (1, 35, 4, 8_000_000),
                              (0, 12, 7, 110_000_100), (1, 36, 7, 110_000_200)]:
        payload = b'NK' + bytes([3, op, 1]) + bytes([op])*32
        command = b'\x86\x00\x00' + bytes([2 if op == 4 else 3, 0, len(payload)]) + payload
        capture.incoming[side, seq] = ns, b'\x00\x00' + command
        if seq != 34:
            capture.sent[side, seq] = ns + 80_000_000
    with TemporaryDirectory() as name:
        write(capture, Path(name), [], [])
        attempts = json.loads((Path(name)/'ordered.json').read_text())['barriers']
    result = inspect_barriers(attempts, stats, 3, wires)
    require(result['p2'][0]['lostBeforePass'] == 1 and result['p2'][0]['attemptsMs'] == [0, 8] and
            result['p1'][1]['op'] == 'Seal' and result['p1'][1]['sequence'] == 3, 'Wrong barrier report')
    for change in (lambda a: a.pop(), lambda a: a[0].update(sentNs=90_000_000),
                   lambda a: a[1].update(digest='00'*32), lambda a: a[2].update(sequence=3),
                   lambda a: a[3].update(arrivalNs=1), lambda a: a[4].update(version=2),
                   lambda a: a[0].update(sender=2), lambda a: a.insert(1, a[0].copy())):
        bad = deepcopy(attempts)
        change(bad)
        try:
            inspect_barriers(bad, stats, 3, wires)
        except ValueError:
            continue
        raise ValueError('Accepted invalid opening or sealing evidence')


def check_wrap():
    from rollback_l9_ordered import reliable_numbers

    # Start with a handshake and two rounds of hashes. Copy traffic never
    # consumes a channel-0 number. A Seal/Open pair consumes two.
    def messages():
        for op in ('Hello', 'Manifest', 'Ready', 'Open'):
            yield op, 1, 0, 0
        for batch in range(2):
            for f in range(65527 if not batch else 65531):
                yield 'Hash', batch+1, f, 0
            yield 'HashRequest', batch+1, 2, 0
            yield 'InputBundle', batch+1, 9, 0
            yield 'HashCopy', batch+1, 3, 0
            yield 'Seal', batch+1, 0, 0
            yield 'Open', batch+2, 0, 0
            for f in range(3):
                yield 'Input', batch+2, f, 0

    result = [(n, seq) for key, n, seq in reliable_numbers(messages()) if key[0] == 'Input']
    require(result == [(65534, 65534), (65535, 65535), (65536, 0),
                       (131070, 65534), (131071, 65535), (131072, 0)], 'Wrong wrapped reliable sequence')


def check_checkpoints():
    """Replay five slow status writes against the real jitter loop with an in-memory UDP clock."""
    from collections import Counter
    import runpy, struct
    from unittest.mock import patch

    def replay(deferred):
        with TemporaryDirectory() as name:
            folder = Path(name)
            script = str(Path(__file__).with_name('rollback_loopback.py'))
            args = [script, '27863', 'jitter', name, '--record-ordered']
            if deferred:
                args.append('--defer-stats')
            # 200 packets each way, ten milliseconds apart. The original jitter
            # profile includes 47th-packet drops, reordering and duplicates.
            addresses = [('127.0.0.1', p) for p in (27863, 27865)]
            arrivals = []
            for seq in range(1, 201):
                for side in (0, 1):
                    data = struct.pack('!HHBBHH', 0x8000, seq, 134, 0, seq, 17)
                    data += struct.pack('<2sBBBIQ', b'NK', 3, 6, 1, seq, side)
                    arrivals.append((seq*10_000_000 + side*500_000, data, addresses[1-side]))
            incoming = list(reversed(arrivals))
            sent, writes = [], []
            now = 0

            def ready(readers, writers, errors, timeout):
                nonlocal now
                due = now + max(1, round(timeout * 10**9))
                available = incoming and incoming[-1][0] <= due
                now = max(now, incoming[-1][0]) if available else due
                return (readers if available else [], [], [])

            def write(path, content):
                nonlocal now
                if path.name == 'shaper.json':
                    writes.append(json.loads(content))
                    i = len(writes)-3  # Ready, then first poll at time zero.
                    if 0 <= i < 5:
                        now += (112857354, 216174907, 462929273, 445581205, 403502793)[i]
                return len(content)

            with patch('sys.argv', args), patch('time.monotonic', lambda: now/1e9), \
                 patch('time.monotonic_ns', lambda: now), patch('select.select', ready), \
                 patch.object(Path, 'write_text', write), \
                 patch.object(Path, 'exists', lambda p: now >= 3_000_000_000 if p.name == 'finish' else p.is_file()), \
                 patch('socket.socket') as udp:
                relay = udp.return_value.__enter__.return_value
                relay.recvfrom.side_effect = lambda n: incoming.pop()[1:]
                relay.sendto.side_effect = lambda b, a: sent.append((now, b, a))
                runpy.run_path(script)
            require(not incoming and writes[0]['toHost']['received'] == 0 and
                    all(writes[-1][k]['received'] == 200 for k in ('toGuest', 'toHost')), 'Incomplete status')
            events = {(b, addresses[1-addresses.index(a)]): t for t, b, a in arrivals}
            lag = [t-events[b, a] for t, b, a in sent]
            return len(writes), max(lag), Counter((b, a) for t, b, a in sent)

    before, after = replay(False), replay(True)
    require(before[0] > 5 and before[1] > 10**9, 'Did not reproduce the slow relay')
    require(after[0] == 2 and 0 < after[1] <= 171_000_001 and before[2] == after[2] and sum(after[2].values()) == 405,
            'Deferred loop still writes during play or changes packet selection')
    print('status writes, maximum ns', before[:2], after[:2], 'unchanged packets', sum(after[2].values()))


def challenge_controls(receipt):
    """A causal comparison must use the very same candidate for the copy-loss control."""
    case = json.loads(receipt.read_text())
    baseline, negative = case['baseline'], case['negativeControl']
    check_recovery(baseline, case, negative)
    receiver, = [p for p in SEATS if case['seats'][p]['targetFromOriginalTx']]
    for label, alter in (
            ('assembly', lambda c: c['load']['assemblies'].update({'NewKOF.dll': '0' * 64})),
            ('profile', lambda c: c['load'].update(profile='clean')),
            ('direction', lambda c: c.update(seats={'p1': c['seats']['p2'], 'p2': c['seats']['p1']})),
            ('wait cause', lambda c: c['seats'][receiver]['waits'].clear())):
        altered = deepcopy(negative)
        alter(altered)
        try:
            check_recovery(baseline, case, altered)
        except ValueError as exc:
            print('rejected control', label, exc)
        else:
            raise ValueError(f'Accepted mismatched negative control: {label}')

    # A real ten-match trace verified 96 copies yet reached F130 only
    # after the original had arrived, because of unrelated input waits.
    late = deepcopy(case)
    late['seats'][receiver]['targetFromOriginalTx'].update(nextBeforeOriginal=114, guardAdvanceLeadMs=-266.8987)
    try:
        check_recovery(baseline, late, negative)
    except ValueError as exc:
        require('advance past the guard' in str(exc), f'Wrong rejection: {exc}')
        print('rejected control', 'late advance', exc)
    else:
        raise ValueError('Accepted an advance after the original')


def no_seal(folder):
    for seat in SEATS:
        base = folder/seat
        require(not (base/'report.json').exists() and not any(t['op'] == 'Seal' for t in rows(base/'wire.csv')),
                f'{base}: failed session sealed or reported success')


def mixed_versions(folder):
    no_seal(folder)
    for seat, log in zip(SEATS, ('host.txt', 'join.txt')):
        require('Incompatible wire version.' in (folder/log).read_text() and
                not list(rows(folder/seat/'frames.csv')), f'{folder}: missing version rejection')


def bad_copy(folder):
    no_seal(folder)
    wire = list(rows(folder/'p1/wire.csv'))
    incoming = [r for r in wire if r['dir'] == 'rx' and r['round'] == '1' and
                r['frame'] == '48' and r['op'] in ('HashCopy', 'Hash')]
    require([(r['op'], r['channel']) for r in incoming] == [('HashCopy', '1')], 'Unexpected F48 receipt')
    local, = [r['value'] for r in wire if r['dir'] == 'tx' and r['op'] == 'Hash' and r['frame'] == '48']
    peer = incoming[0]['value']
    require(int(local, 16) ^ int(peer, 16) == 1 and
            f'Desync at frame 48: local {local}, peer {peer}.' in (folder/'host.txt').read_text(),
            'Expected the deliberate one-bit mismatch on the copy')


@contextmanager
def mutations(source):
    """Change one piece of disposable evidence, then restore and re-audit it."""
    with TemporaryDirectory() as d:
        target = Path(d)/'proof'
        shutil.copytree(source, target, ignore=shutil.ignore_patterns('*.dump', '*.map', '*.log', '*.txt'))

        def reject(name, reason, change=None, predicate=None):
            file = target/name
            if file.suffix == '.json':
                obj = json.loads(file.read_text())
                change(obj)
                file.write_text(json.dumps(obj))
            else:
                records = list(rows(file))
                idx = next(i for i, row in enumerate(records) if predicate is None or predicate(row))
                columns = list(records[0])
                if change:
                    change(records[idx])
                else:
                    records.pop(idx)
                with file.open('w', newline='', encoding='utf8') as f:
                    w = csv.DictWriter(f, fieldnames=columns, lineterminator='\n')
                    w.writeheader()
                    w.writerows(records)
            try:
                audit(target)
            except ValueError as exc:
                require(reason in str(exc), f'{name}: wrong rejection: {exc}')
            else:
                raise ValueError(f'{name}: altered trace accepted')
            finally:
                shutil.copyfile(source/name, file)
            print('rejected', name, reason)

        yield reject
        audit(target)


def check_live_suffix():
    from rollback_l8_audit import live_suffix

    ask = ('rx', 'HashRequest', 114, 2)
    wrap = ('tx', 'Hash', 244, 4)
    later = ('rx', 'HashRequest', 114, 25)
    reply = [('tx', 'HashCopy', f, f-110) for f in range(115, 130)]
    after = [(d, op, f, at+30) for d, op, f, at in reply]
    require(live_suffix([ask, wrap] + reply, 4) == (None, 2, [(f, at) for _, _, f, at in reply]),
            'Lost the pending request')
    require(live_suffix([wrap, later] + after, 4)[0:2] == (25, None), 'Lost a retry after eviction')
    require(live_suffix([wrap, later], 4) == (25, None, []), 'Expected an unanswered control')
    for bad in ([wrap] + reply + [later], [ask, ('tx', 'HashCopy', 129, 3), wrap] + reply,
                [ask, wrap, ('tx', 'HashCopy', 114, 5)] + reply, [ask, wrap] + reply[1:],
                [ask, wrap] + reply[:4] + reply[5:], [ask, wrap] + reply[:-1],
                [ask, wrap] + reply + after, [ask, wrap] + reply + [('tx', 'HashCopy', 130, 20)]):
        try:
            live_suffix(bad, 4)
        except ValueError:
            continue
        raise ValueError('Accepted malformed live suffix')


def check_recovered():
    from rollback_l9_route import predicted_groups

    # Lose every cover of F0 (four samples and two interleaves).
    # Then let the advancing F8, F9, retry F3 batch pass as one.
    tx, ticks = [], []
    for i, (entry, n, ends, cap, counter) in enumerate([
            (0, 4, [0, 1, 2, 3], 0, 7), (4, 7, [4, 5, 6, 1], 0, 14),
            (7, 8, [7, 3], 0, 21), (8, 10, [8, 9, 3], 31, 10)]):
        stamp = i * 50_000_000
        ticks.append(dict(round=1, entryNext=entry, next=n, verified=-1, qpc=stamp, updateMs=1,
                          enetIntervalMs=250, enetThrottle=cap, enetCounter=counter,
                          restoredEnd=-1, displacedEnd=-1))
        tx.extend(dict(round=1, frame=f, op='InputBundle', qpc=stamp + j) for j, f in enumerate(ends))
    ticks[-1].update(restoredEnd=3, displacedEnd=5)
    require(predicted_groups('test', ticks, tx) == {11, 12, 13}, 'Wrong recovered groups')
    for variant in ('possible', 'dropped', 'cursor', 'ack'):
        test = deepcopy(ticks)
        if variant == 'possible':
            test[1].update(enetThrottle=31, enetCounter=3)
            test[2].update(enetCounter=10)
            test[3].update(enetCounter=31)
        elif variant == 'dropped':
            test[3].update(enetThrottle=0, enetCounter=28)
        elif variant == 'cursor':
            test[3].update(displacedEnd=4)
        else:
            test[3].update(verified=0)
        try:
            predicted_groups('test', test, tx)
        except ValueError as e:
            reason = 'displaced' if variant == 'cursor' else 'recovered'
            require(f'invalid {reason} refresh' in str(e), 'Unexpected recovery error')
            continue
        raise ValueError('Accepted invalid recovery')


def challenge_route(source):
    """Use a separate copy of a step capture. Do not edit the measured run."""
    _, receipt = audit(source)
    require(receipt['load']['profile'] == 'step' and
            all(r['matchedModel'] and r['intervalMs'] < 5000 for r in receipt['route'].values()),
            'Use an instrumented candidate step match')

    def change_one_side(meta):
        for command in meta['configured'][0]:
            command[2] = 3 - command[2]  # Both one and two are valid trial values.

    with mutations(source) as reject:
        reject('p1/ticks.csv', 'counter mismatch', lambda r: r.update(enetCounter=(int(r['enetCounter'])+1) % 32))
        if 'deferredRetryEnd' in next(rows(source/'p1/ticks.csv')):
            reject('p1/ticks.csv', 'invalid deferred refresh', lambda r: r.update(deferredRetryEnd=0),
                   lambda r: r['entryNext'] != r['next'])
        if 'restoredEnd' in next(rows(source/'p1/ticks.csv')):
            reject('p1/ticks.csv', 'invalid recovered refresh', lambda r: r.update(restoredEnd=3),
                   lambda r: r['entryNext'] == '0')
            reject('p1/ticks.csv', 'invalid recovered refresh', lambda r: r.update(displacedEnd=5),
                   lambda r: r['entryNext'] == '0')
        reject('unsequenced.csv', 'one unwrapped ENet group', lambda r: r.update(group=65536))
        reject('unsequenced.csv', 'premature step forwarding', lambda r: r.update(sentNs=r['arrivalNs']))
        reject('route.json', 'Unexpected throttle configuration', lambda r: r['configured'][0].append([500, 0, 0]))
        reject('route.json', 'Peers disagree on throttle settings', change_one_side)


def challenge_stall(source):
    """Do not accept a manufactured retry or a changed sender cap."""
    _, receipt = audit(source)
    test = receipt['stallInput']
    require(receipt['wireVersion'] == 3 and test['frame'] in (200, 1074) and test['firstSixAtRelay']
            and test['via'] == 'InputBundle',
            'Use a complete six-loss run recovered via an input refresh')
    def covers(data):
        return data['targets'][test['receiver'][1]]['inputCovers']
    with mutations(source) as reject:
        reject('load.json', 'mixed stall intervention', lambda r: r.update(stallSenderFps=1))
        reject('shaper.json', 'Incorrect covered input', lambda r: covers(r)[0].update(group=0))
        reject('shaper.json', 'Incorrect covered input', lambda r: covers(r)[0].update(bits=1 << 64))
        reject('shaper.json', 'Incorrect covered input', lambda r: covers(r)[5].update(dropped=False))
        reject('shaper.json', 'Incorrect covered input', lambda r: covers(r)[6].update(at=0))
        reject('shaper.json', 'Leaked or missing covering input', lambda r: covers(r).pop())


def challenge_sweep(source):
    """The sender's last regular bundle is a measured boundary at the relay."""
    _, receipt = audit(source)
    test = receipt['stallInput']
    require(receipt['wireVersion'] == 3 and test['firstMarkerAtRelay'] and test['via'] == 'InputBundle',
            'Use an F886 run recovered after the first F905 arrived')
    def target(data):
        return data['targets']['1']
    with mutations(source) as reject:
        reject('load.json', 'mixed stall intervention', lambda r: r.pop('sweepInput'))
        reject('shaper.json', 'Invalid F905 marker', lambda r: target(r)['sweepMarker'].update(group=0))
        reject('shaper.json', 'Invalid F905 marker', lambda r: target(r)['sweepMarker'].update(bits=1 << 64))
        reject('shaper.json', 'Invalid F905 marker', lambda r: target(r)['sweepMarker'].update(at=0))
        reject('shaper.json', 'Invalid F905 marker', lambda r: target(r)['sweepMarker'].update(datagram=0))
        reject('shaper.json', 'Incorrect covered input', lambda r: target(r)['inputCovers'][-1].update(dropped=True))


def challenge_retry(source):
    """Challenge the loss count, the reliable sequence and the separate jitter path."""
    _, receipt = audit(source)
    require(receipt['load']['profile'] == 'retry', 'Use an observed retry capture')
    dst, = [p[-1] for p in SEATS if 'droppedAtFirstRelayMs' in receipt['ordered'][p]]
    with mutations(source) as reject:
        reject('load.json', 'Missing ordered observation', lambda r: r.pop('recordOrdered'))
        reject('shaper.json', 'configured losses', lambda r: r['targets'][dst]['attempts'][0].update(action='pass'))
        reject('shaper.json', 'configured losses', lambda r: r['targets'][dst].update(ackS=0))
        reject('load.json', 'Wrong retry fixture', lambda r: r.update(retryLosses=7-r.get('retryLosses', 3)))
        reject('background/ordered.csv', 'Missing ordered attempts')
        reject('background/ordered.csv', 'Invalid reliable sequence', lambda r: r.update(sequence=0))
        reject('background/ordered.csv', 'Inconsistent datagram drop', lambda r: r.update(sentNs=r['arrivalNs']))


def challenge_hold(source):
    """The first relay's release and the unreliable path must agree."""
    _, receipt = audit(source)
    require(receipt['load']['profile'] == 'hold' and receipt['load']['backgroundJitter'],
            'Use an observed hold with background jitter')
    dst, = [p[-1] for p in SEATS if 'release' in receipt['ordered'][p]]
    def release(data):
        return next(e for e in data['targets'][dst]['attempts'] if e['action'] == 'release')
    with mutations(source) as reject:
        reject('load.json', 'Missing ordered observation', lambda r: r.pop('recordOrdered'))
        reject('shaper.json', 'Wrong observed hold fixture', lambda r: r.update(holdMs=r['holdMs']-1))
        reject('shaper.json', 'held attempt', lambda r: release(r).update(action='pass'))
        reject('shaper.json', 'held attempt', lambda r: release(r).update(dueS=0))
        reject('shaper.json', 'held attempt', lambda r: r['targets'][dst].update(ackS=0))
        reject('shaper.json', 'held attempt', lambda r: r['targets'][dst].update(ackS=release(r)['releaseS']+.017))
        reject('shaper.json', 'held attempt', lambda r: r['targets'][dst].update(sequence=-1))
        reject('background/ordered.csv', 'Missing ordered attempts')
        reject('background/ordered.csv', 'Inconsistent datagram drop', lambda r: r.update(sentNs=r['arrivalNs']))


def challenge_wrap(source):
    _, receipt = audit(source)
    wrap = receipt['ordered']['p2']['wraps'][0]
    require(receipt['matches'] == 50 and wrap['previous'] < 65536 <= wrap['index'],
            'Use a recorded fifty-match jitter run')
    def hit(row):
        return (row['sender'] == '1' and row['op'] == wrap['op'] and int(row['round']) == wrap['round']
                and int(row['frame']) == wrap['frame'] and int(row['sequence']) == wrap['sequence'])
    with mutations(source) as reject:
        reject('ordered.csv', 'Invalid reliable sequence #', lambda r: r.update(sequence=65535), hit)


def challenge_deferred(source):
    _, receipt = audit(source)
    require(receipt['load'].get('deferStats'), 'Use a deferred ordered jitter run')
    with mutations(source) as reject:
        reject('load.json', 'relay accounting', lambda r: r.pop('deferStats'))
        reject('shaper.json', 'relay accounting', lambda r: r.pop('deferStats'))
        reject('ordered.json', 'relay accounting', lambda r: r['stopChecks'].clear())
        reject('ordered.json', 'relay accounting', lambda r: r['checkpoints'].append((1, 2)))


def challenge_ack(source):
    """An earlier reliable message may have been delivered yet remain unacknowledged."""
    _, receipt = audit(source)
    require(receipt['earlyAck']['ackLosses'] == 5 and receipt['earlyAck']['sameDatagram'],
            'Use an ACK comparison with a shared retry')
    def acks(r):
        return r['earlyHash']['acks']
    def attempts(r):
        return r['targets']['2']['attempts']
    with mutations(source) as reject:
        reject('load.json', 'mixed ACK comparison', lambda r: r.update(ackLosses=4))
        reject('load.json', 'mixed ACK comparison', lambda r: r.pop('ackDelayMs'))
        reject('shaper.json', 'Expected R2 F2', lambda r: r['earlyHash'].update(value=-1))
        reject('shaper.json', 'ACK identity', lambda r: acks(r)[2].update(stamp=-1))
        reject('shaper.json', 'ACK identity', lambda r: acks(r)[0].update(sequence=0))
        reject('shaper.json', 'ACK identity', lambda r: acks(r)[4].update(dropped=False))
        reject('shaper.json', 'ACK identity', lambda r: acks(r)[5].update(sent=0))
        reject('shaper.json', 'exactly one lost', lambda r: attempts(r)[0].update(action='pass'))
        reject('shaper.json', 'exactly one lost', lambda r: attempts(r)[1].update(beforeSend=0))
        reject('shaper.json', 'Inconsistent F2', lambda r: attempts(r)[1]['coalesced'].clear())


def challenge_quiet(source, candidate):
    """Untraced X11 jitter proof. Keep the process logs as a second copy of each report."""
    from rollback_l8_pair import assemblies
    from rollback_l9_quiet import collect
    build = assemblies(candidate)
    with TemporaryDirectory() as d:
        target = Path(d)/'proof'
        shutil.copytree(source, target)

        def check():
            return collect(target, build, 3, 'x11', 'jitter')

        def reject(name, reason, change):
            path = target/name
            original = path.read_bytes() if path.exists() else None
            if path.suffix == '.json':
                data = json.loads(original)
                change(data)
                path.write_text(json.dumps(data))
            else:
                path.write_bytes(change(original))
            try:
                check()
            except ValueError as exc:
                require(reason in str(exc), f'{name}: wrong rejection: {exc}')
            else:
                raise ValueError(f'{name}: altered untraced report accepted')
            finally:
                if original is None:
                    path.unlink()
                else:
                    path.write_bytes(original)

        valid = check()
        require(valid[1][0]['replayed'] > 0, 'Use an X11 jitter proof with P1 rollbacks')
        reject('p2/frames.csv', 'seat CSVs differ', lambda b: b.splitlines(keepends=True)[0])
        for key, value in [('display', 'headless'), ('witness', True), ('profile', 'clean'), ('sameAssemblies', False)]:
            reject('load.json', 'settings', lambda r: r.update({key: value}))
        reject('p2/report.json', 'seal R6', lambda r: r['rounds'][5].update(reliable=1149))
        reject('p1/report.json', 'room', lambda r: r.update(trace=True))
        reject('p1/report.json', 'samples', lambda r: r['profile']['hashMs'].update(count=6899))
        reject('p2/report.json', 'samples', lambda r: r['profile']['updateMs'].update(p99=-1))
        reject('p2/ticks.csv', 'room', lambda _: b'ticks')
        for name in ('replay.csv', 'batches.csv'):
            reject('p1/'+name, 'replay counts', lambda b: b.splitlines(keepends=True)[0])
        reject('shaper.json', 'Missing loss', lambda r: r['toHost'].update(dropped=0))
        reject('join.txt', 'process report', lambda b: b.replace(b'[LAN] complete', b'[LAN] incomplete'))
        require(check() == valid, 'Untraced report did not restore')
        print('Rejected 14 untraced report changes and rechecked the original')


def challenge(source):
    # A successful hold must include an early copy and at least one replay.
    _, reference = audit(source)
    require(reference['wireVersion'] == 3 and reference['seats']['p2']['verifiedBeforeReliableRx'] > 0,
            'Use a candidate P1 -> P2 hold with early recovery')
    with mutations(source) as mutate:
        def reject(seat, file, predicate, why, change=None):
            mutate(f'{seat}/{file}.csv', why, change, predicate)

        def flip(row):
            row['value'] = f"{int(row['value'], 16)^1:016X}"
        reject('p2', 'wire', lambda r: r['op'] == 'HashCopy' and r['dir'] == 'rx', 'wrong copy', flip)
        reject('p2', 'wire', lambda r: r['op'] == 'HashRequest' and r['dir'] == 'tx', 'premature hash request',
               lambda r: r.update(frame=1149))
        reject('p1', 'wire', lambda r: r['op'] == 'InputBundle' and r['dir'] == 'tx', 'incorrect input', flip)
        reject('p2', 'wire', lambda r: r['op'] == 'Hash' and r['dir'] == 'rx', 'incomplete or reordered controls')
        reject('p1', 'advances', lambda r: r['sample'] == '20', 'mistimed advance')
        reject('p2', 'commits', lambda r: r['frame'] == '48', 'missing confirmation calls')
        reject('p1', 'commits', lambda r: int(r['position']) > 0, 'invalid frame log position',
               lambda r: r.update(position=-1))
        reject('p1', 'feedback', lambda r: True, 'Edge count mismatch')
        reject('p1', 'ticks', lambda r: r['entryNext'] == '20' or int(r['next']) > 20, 'invalid post-poll wait',
               lambda r: r.update(waitMask='2'))
        seat = next(s for s in SEATS if list(rows(source/s/'batches.csv')))
        reject(seat, 'batches', lambda r: True, 'bad replay span')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('hold', type=Path)
    parser.add_argument('bad_copy', type=Path)
    parser.add_argument('mixed_versions', type=Path)
    parser.add_argument('--controls', type=Path, help='JSON result of a successful three-way audit')
    parser.add_argument('--route', type=Path, help='Also mutate a candidate step capture')
    parser.add_argument('--stall', type=Path, help='Also mutate a six-loss input recovery')
    parser.add_argument('--sweep', type=Path, help='Also mutate the F905 marker for an F886 recovery')
    parser.add_argument('--retry', type=Path, help='Also mutate a captured reliable retry')
    parser.add_argument('--observed-hold', type=Path, help='Also mutate a held Hash and its recorded jitter path')
    parser.add_argument('--ack', type=Path, help='Also mutate an R2 F2 ACK control with a joint F178 retry')
    parser.add_argument('--deferred', type=Path, help='Also mutate a deferred jitter run')
    parser.add_argument('--wrap', type=Path, help='Also mutate the first recorded sequence after wrap')
    args = parser.parse_args()
    check_overlap()
    check_clock()
    check_barriers()
    check_wrap()
    check_live_suffix()
    check_recovered()
    check_held_paths()
    check_checkpoints()
    if args.controls:
        challenge_controls(args.controls)
    mixed_versions(args.mixed_versions)
    bad_copy(args.bad_copy)
    challenge(args.hold)
    if args.route:
        challenge_route(args.route)
    if args.retry:
        challenge_retry(args.retry)
    if args.observed_hold:
        challenge_hold(args.observed_hold)
    if args.ack:
        challenge_ack(args.ack)
    if args.deferred:
        challenge_deferred(args.deferred)
    if args.wrap:
        challenge_wrap(args.wrap)
    if args.stall:
        challenge_stall(args.stall)
    if args.sweep:
        challenge_sweep(args.sweep)
    print('Mixed versions, bad F48 copy and evidence mutations rejected')
