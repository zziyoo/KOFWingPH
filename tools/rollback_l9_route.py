"""Observe channel 1 before shaping and check Godot 4.7.2 ENet's send decisions.
These are fixture assumptions for one short uncompressed loopback connection.
"""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path
import struct

from rollback_l3_summary import require, rows
from rollback_l4_summary import read
from rollback_l8_relay import commands

# A one-way path latency change. Do not drop, duplicate, or alter any datagram.
STEP_AFTER_NS = 11_000_000_000
BASELINE_NS = 10_000_000
CHANGED_NS = 50_000_000
OPERATIONS = {9: 'InputBundle', 10: 'HashRequest', 11: 'HashCopy'}


class Capture:
    """Buffer only for one diagnostic match. Decode our own loopback traffic after the game."""
    def __init__(self):
        self.incoming = {}
        self.sent = {}
        self.first = None

    def note(self, side, seq, stamp, data):
        self.incoming[side, seq] = stamp, data
        if self.first is None:
            self.first = stamp
        return stamp + (BASELINE_NS if stamp-self.first < STEP_AFTER_NS else CHANGED_NS)

    def write(self, folder):
        meta = dict(firstNs=self.first, datagrams=len(self.incoming), sent=len(self.sent),
                    configured=[[], []])
        with (folder/'unsequenced.csv').open('x', newline='', encoding='ascii') as stream:
            writer = csv.writer(stream, lineterminator='\n')
            writer.writerow(('sender', 'seq', 'arrivalNs', 'sentNs', 'group', 'version', 'op', 'round', 'frame', 'value'))
            for key, (ns, data) in self.incoming.items():
                side, seq = key
                # Side is the receiver. Write the sending seat to match wire.csv.
                sender = 2-side
                for cmd in commands(data)[1]:
                    if cmd[0] & 15 == 11:
                        meta['configured'][sender-1].append(struct.unpack_from('!III', cmd, 4))
                    if cmd[0] & 15 != 9:
                        continue
                    if (cmd[:2] != b'\x49\x01' or cmd[8:10] != b'NK' or
                            cmd[11] not in OPERATIONS or len(cmd) != (17 if cmd[11] == 10 else 25)):
                        raise ValueError('Unexpected loopback unsequenced command')
                    group = int.from_bytes(cmd[4:6], 'big')
                    frame = int.from_bytes(cmd[13:17], 'little')
                    value = int.from_bytes(cmd[17:], 'little')
                    writer.writerow((sender, seq, ns, self.sent.get(key), group, cmd[10], OPERATIONS[cmd[11]],
                                     cmd[12], frame, f'{value:016X}'))
        (folder/'route.json').write_text(json.dumps(meta, indent=2)+'\n')


def stalled_inputs(folder, peer, waits, bundles, seen):
    """For pure input waits only, find how the first missing input was supplied."""
    if waits is None:
        return None
    first = {}
    for r in rows(peer/'wire.csv'):
        if r['dir'] != 'rx' or r['op'] not in ('Input', 'InputBundle'):
            continue
        f = int(r['frame'])
        for age in range(4 if r['op'] == 'InputBundle' else 1):
            first.setdefault((int(r['round']), f-age), r)
    blocked, repaired, before_relay = [], [], []
    for w in waits:
        if w['mask'] != 1:
            continue
        rd, f = w['round'], w['confirmed']+1
        receipt = first[rd, f]
        arrived = int(receipt['qpc'])
        group = [i for i, x in enumerate(bundles, 1)
                 if x['op'] == 'InputBundle' and int(x['round']) == rd and
                 f <= int(x['frame']) <= f+3 and int(x['qpc']) < arrived]
        require(group, f'{folder}: no attempted input before receipt R{rd} F{f}')
        submitted = int(bundles[group[0]-1]['qpc'])
        case = dict(round=rd, frame=f, next=w['next'], waitMs=w['ms'],
                    firstMs=(arrived-submitted)/1e6, via=receipt['op'],
                    queued=len(group), observed=sum(i in seen for i in group))
        blocked.append(case)
        if receipt['op'] == 'Input':
            repaired.append(case)
            if not case['observed']:
                before_relay.append(case)

    def show(cases):
        return dict(count=len(cases), totalMs=round(sum(x['waitMs'] for x in cases), 4),
                    peak=max(cases, key=lambda x: x['waitMs'], default=None))
    return dict(all=show(blocked), firstReliable=show(repaired), noBundleAtRelay=show(before_relay))


def verify_throttle(base, ticks, tx, observed, configs):
    """Model the fixed Godot 4.7.2 queue, then compare every group to real relay ingress.

    Wire submissions are numbered on enqueue, starting at one in each direction.
    This room has just one channel-1 Flush at update end. No compression or fragments.
    """
    if 'enetCounter' not in ticks[0]:
        return None, None  # Pre-instrumentation builds cannot establish the send-side cause.
    interval = int(ticks[0]['enetIntervalMs'])
    # The interval is sampled after Flush. Read both adjustment steps from
    # the actual ENet command, or use Godot's defaults if neither end sends one.
    configuration = configs[0] if configs else [5000, 2, 2]
    require(interval > 0 and configuration in ([interval, 2, 2], [interval, 2, 1]) and
            all(c == configuration for c in configs), 'Unexpected throttle configuration')
    require(predicted_groups(base, ticks, tx) == set(observed), f'{base}: throttle prediction differs from relay')
    return interval, configuration[-1]


def predicted_groups(base, ticks, tx):
    """Predict which unsequenced groups leave the application, before loopback shaping."""
    interval = int(ticks[0]['enetIntervalMs'])
    predicted = set()
    eligible = {}
    index = counter = 0
    for tick in ticks:
        start = int(tick['qpc'])
        deadline = start + round(float(tick['updateMs'])*10**6) + 100
        throttle = int(tick['enetThrottle'])
        require(0 <= throttle <= 32 and int(tick['enetIntervalMs']) == interval, 'Invalid throttle or interval')
        # Unsequenced commands share both queue sequence fields (zero).
        # ENet retires the remaining suffix on the first rejection.
        dropped = False
        before = index
        while index < len(tx) and int(tx[index]['qpc']) <= deadline:
            require(start <= int(tx[index]['qpc']), f'{base}: unsequenced submission outside update')
            index += 1
            if not dropped:
                counter = (counter + 7) % 32
                dropped = counter > throttle
                if not dropped:
                    predicted.add(index)
        if 'deferredRetryEnd' in tick:
            end = int(tick['deferredRetryEnd'])
            require(end == -1 or (0 <= end and index > before and dropped and
                                  tx[index-1]['op'] == 'InputBundle' and
                                  int(tx[index-1]['frame']) > end and
                                  tick['entryNext'] == tick['next']),
                    f'{base}: invalid deferred refresh at group {index}')
        if 'restoredEnd' in tick or 'displacedEnd' in tick:
            require('restoredEnd' in tick and 'displacedEnd' in tick, 'Missing recovery column')
            end, displaced = int(tick['restoredEnd']), int(tick['displacedEnd'])
            if (end, displaced) != (-1, -1):
                # W8 fixture. Infer D from the first fresh sample, check all
                # previous submissions (including repeats) before this retry.
                rd, entry, n = map(int, (tick['round'], tick['entryNext'], tick['next']))
                start = end - 3
                bundles = [int(t['frame']) for t in tx[before:index] if t['op'] == 'InputBundle']
                require(entry < n and index in predicted and bundles and tx[index-1]['op'] == 'InputBundle' and
                        int(tx[index-1]['round']) == rd and bundles[-1] == end and
                        int(tick['verified']) < start and
                        all(eligible.get((rd, f)) is False for f in range(start, end + 1)),
                        f'{base}: invalid recovered refresh at group {index}')
                delay = bundles[0] - entry
                require(0 <= delay <= 8 and bundles[:-1] == list(range(entry + delay, n + delay)) and
                        start >= delay and 9 <= n + delay - start <= 2 * (8 + delay) and
                        end < displaced <= n + delay - 5 and (displaced - delay) % 2 == 1,
                        f'{base}: invalid displaced refresh at group {index}')
            for k in range(before, index):
                if tx[k]['op'] == 'InputBundle':
                    key = int(tx[k]['round']), int(tx[k]['frame'])
                    eligible[key] = eligible.get(key, False) or k + 1 in predicted
        require(counter == int(tick['enetCounter']), f'{base}: counter mismatch after group {index}')
    require(index == len(tx), f'{base}: unaccounted unsequenced submissions')
    return predicted


def inspect(folder, proof):
    """Correlate application order, pre-shaping ENet groups, and the send-side throttle."""
    meta = read(folder/'route.json')
    shape = read(folder/'shaper.json')
    profile = proof['load']['profile']
    require(proof['matches'] == 1 and proof['load']['recordEnet'] and shape['profile'] == profile and
            profile in ('step', 'jitter', 'loss') and proof['load']['transport'] == 'Redundant',
            'Expected a single recorded loopback match')
    require(meta['datagrams'] == sum(shape[k]['received'] for k in ('toHost', 'toGuest')) and
            meta['sent'] <= meta['datagrams'], 'Wrong pre-shaper datagram total')
    step = profile == 'step'
    change = meta['firstNs'] + STEP_AFTER_NS
    if step:
        require(meta['sent'] == sum(shape[k]['forwarded'] for k in ('toHost', 'toGuest')) and
                not any(shape[k][field] for k in ('toHost', 'toGuest')
                        for field in ('dropped', 'duplicates', 'reordered')), 'Unexpected step impairment')
    observed = {1: {}, 2: {}}
    for item in rows(folder/'unsequenced.csv'):
        sender, group, stamp = map(int, (item['sender'], item['group'], item['arrivalNs']))
        require(sender in observed and group not in observed[sender] and stamp >= meta['firstNs'] and
                int(item['version']) == proof['wireVersion'], 'Unexpected unsequenced group')
        if step:
            due = stamp + (BASELINE_NS if stamp < change else CHANGED_NS)
            require(item['sentNs'] and int(item['sentNs']) >= due-1, 'Missing or premature step forwarding')
        observed[sender][group] = item

    def signature(item):
        return tuple(item[k] for k in ('op', 'round', 'frame', 'value'))

    result = {}
    for sender in (1, 2):
        base, peer = folder/f'p{sender}', folder/f'p{3-sender}'
        actual = observed[sender]
        tx = [x for x in rows(base/'wire.csv') if x['dir'] == 'tx' and x['channel'] == '1']
        rx = [x for x in rows(peer/'wire.csv') if x['dir'] == 'rx' and x['channel'] == '1']
        require(0 < len(tx) < 65536 and actual and max(actual) <= len(tx) and min(actual) >= 1 and
                list(actual) == sorted(actual),
                'Expected one unwrapped ENet group stream')
        for group, item in actual.items():
            submit = tx[group-1]
            require(signature(item) == signature(submit) and int(item['arrivalNs']) >= int(submit['qpc']),
                    f'{base}: mismatched ENet group {group}')
        delivered = Counter(map(signature, rx))
        forwarded = Counter(signature(r) for r in actual.values() if r['sentNs'])
        require(delivered <= forwarded, 'Application receipt missing from forwarded groups')
        ticks = list(rows(base/'ticks.csv'))
        require(all(int(t['qpcHz']) == 10**9 for t in ticks), 'Linux nanosecond clock required')
        if step:
            require(int(ticks[0]['qpc']) < change < change+5_000_000_000 < int(ticks[-1]['qpc']),
                    'Step was not inside play')
        interval, step_down = verify_throttle(base, ticks, tx, actual, meta['configured'][sender-1])

        def section(begin, end):
            seen = Counter()
            emitted = Counter()
            for index, item in enumerate(tx, 1):
                if begin <= int(item['qpc']) < end:
                    emitted[item['op']] += 1
                    if index in actual:
                        seen[item['op']] += 1
            clocks = [int(t['enetThrottle']) for t in ticks if interval and begin <= int(t['qpc']) < end]
            return dict(queued=emitted, relay=seen, missing=emitted-seen,
                        ticks=len(clocks), zero=clocks.count(0), full=clocks.count(32),
                        minimum=min(clocks, default=None))

        info = dict(intervalMs=interval, deceleration=step_down, matchedModel=interval is not None,
                    full=section(0, 2**63), decoded=len(rx))
        if step:
            info.update(before=section(change-5_000_000_000, change), after=section(change, change+5_000_000_000))
        info['receiverWaits'] = stalled_inputs(folder, peer, proof['seats'][peer.name]['waits'], tx, actual)
        result[base.name] = info
    require(len({(s['intervalMs'], s['deceleration']) for s in result.values()}) == 1,
            'Peers disagree on throttle settings')
    return result


def totals(proof):
    """Pool counts, not per-seat percentages. Waiting time here is in seat-ms."""
    load = proof['load']
    require(proof['wireVersion'] == 3 and proof['delay'] == 2 and proof['window'] == 8 and
            load['profile'] == 'step' and load['display'] == 'headless' and load['sameAssemblies'] and
            load['witness'] and not load['keyProbe'] and not load['jitDump'] and not load['observer'],
            'Use a D2/W8 step match with P2 witness and unchanged assemblies')
    peers = list(proof['route'].values())
    require(len(peers) == 2 and len({s['intervalMs'] for s in peers}) == 1 and
            all(s['matchedModel'] and s['receiverWaits'] for s in peers),
            'Both seats need post-Flush counters and input wait evidence')
    result = dict(run=proof['run'], intervalMs=peers[0]['intervalMs'], deceleration=peers[0]['deceleration'])
    for segment in ('before', 'after', 'full'):
        queued = sum(s[segment]['queued'].get('InputBundle', 0) for s in peers)
        missing = sum(s[segment]['missing'].get('InputBundle', 0) for s in peers)
        require(queued > 0, 'Missing input bundles in measurement window')
        result[segment] = dict(queued=queued, missing=missing, zeros=sum(s[segment]['zero'] for s in peers))
    for k in ('all', 'firstReliable', 'noBundleAtRelay'):
        waits = [p['receiverWaits'][k] for p in peers]
        result[k] = dict(count=sum(w['count'] for w in waits), totalMs=round(sum(w['totalMs'] for w in waits), 4),
                         peakMs=max((w['peak']['waitMs'] for w in waits if w['peak']), default=0))
    return result


def pool(cases):
    """Keep every trial, including runs in which the old setting never saturated."""
    results = [totals(c) for c in cases]
    first = results[0]
    require(all(c['load']['assemblies'] == cases[0]['load']['assemblies'] and
                c['sha256'] == cases[0]['sha256'] for c in cases) and
            all((r['intervalMs'], r['deceleration']) == (first['intervalMs'], first['deceleration'])
                for r in results), 'Mixed builds, frames or settings within one group')
    group = dict(trials=results, intervalMs=first['intervalMs'], deceleration=first['deceleration'])
    for segment in ('before', 'after', 'full'):
        group[segment] = {k: sum(r[segment][k] for r in results) for k in ('queued', 'missing', 'zeros')}
    for key in ('all', 'firstReliable', 'noBundleAtRelay'):
        group[key] = dict(count=sum(r[key]['count'] for r in results),
                          totalMs=round(sum(r[key]['totalMs'] for r in results), 4),
                          peakMs=max(r[key]['peakMs'] for r in results))
    return group


def compare(before, after):
    require(len(before) == len(after) > 0, 'Use the same number of matches per group')
    old, new = pool(before), pool(after)
    a, b = before[0]['load']['assemblies'], after[0]['load']['assemblies']
    require(a['NewKOF.BattleCore.dll'] == b['NewKOF.BattleCore.dll'] and a['NewKOF.dll'] != b['NewKOF.dll'] and
            before[0]['sha256'] == after[0]['sha256'] and (old['intervalMs'], old['deceleration']) == (5000, 2) and
            0 < new['intervalMs'] < 5000,
            'Expected an adapter-only comparison with identical Core and frame records')
    x, y = old['after'], new['after']
    require(any(r['after']['zeros'] and r['noBundleAtRelay']['count'] for r in old['trials']),
            'Baseline did not reproduce input starvation')
    require(y['missing'] * x['queued'] < x['missing'] * y['queued'] and
            new['noBundleAtRelay']['totalMs'] < old['noBundleAtRelay']['totalMs'],
            'No reduction in pre-shaper omissions and their associated input waits')
    return dict(before=old, after=new, verified=True)


if __name__ == '__main__':
    from rollback_l8_audit import audit
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('match', type=Path, nargs='+')
    parser.add_argument('--baseline', type=Path, nargs='+', help='Compare with equally many default step controls')
    args = parser.parse_args()
    if args.baseline:
        runs = args.match + args.baseline
        require(len({read(f/'route.json')['firstNs'] for f in runs}) == len(runs), 'Repeated ENet recording')
        report = compare([audit(f)[1] for f in args.baseline], [audit(f)[1] for f in args.match])
    else:
        require(len(args.match) == 1, 'Inspect one match or specify --baseline')
        _, candidate = audit(args.match[0])
        require('route' in candidate, 'Run --profile step or --record-enet first')
        report = candidate['route']
    print(json.dumps(report, indent=2))
