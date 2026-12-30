"""Compare fixed local L9 headless cases. Never consumes a player directory.

Example: python3 -B tools/rollback_l9_paired.py /tmp/synthetic plain-warm
Use run_l9.sh to make fresh runs. The workspace labels A (L9) and B (joint)
identify the supplied builds, not identities inferred from the wire protocol.
"""
import argparse
from bisect import bisect_left, bisect_right
from contextlib import redirect_stdout
import json
from pathlib import Path
import sys

from rollback_l3_summary import TICK, require, rows
from rollback_l4_summary import gate, read
from rollback_l8_audit import SEATS, audit
from rollback_l8_pair import check_sounds
from rollback_l8_tail import boundary_sample, context, describe, overlaps, summarize, ticks
from rollback_l9_terminal import check_terminal, held, partial

DETAIL = {'Scene': ('Movement', 'Feedback', 'Hud', 'Status'),
          'Publish': ('Drain', 'SyncView', 'Events')}
COUNTERS = ('voluntary', 'involuntary', 'minor', 'major', 'slices')
# Reverse ordering in the separately instrumented series. Never combine
# warm and cold, the forced partial reply, or the F2 guard into one A/B.
PLAN = {'plain-warm': 'ABBA', 'probe-warm': 'BAAB', 'plain-cold': 'BA',
        'probe-cold': 'AB', 'late-warm': 'AB', 'probe-guard': 'AB', 'plain-blur': 'B'}


def expected(runs, order):
    require(''.join(r['label'] for r in runs) == order, 'Missing run or incorrect pair ordering')
    require(len({(r['version'], r['cores']) for r in runs}) == 1, 'Mixed engine, manifest or CPU quota')
    require(all(r['start'] < r['stop'] for r in runs) and
            all(a['stop'] <= b['start'] for a, b in zip(runs, runs[1:])),
            'Overlapping, reordered or reused load traces')


def assign_load(data, samples):
    # End stamps are CLOCK_MONOTONIC, like Stopwatch on these Linux builds.
    # Intersect bins, not just start times. A throttle elsewhere in a bin
    # does not establish that this thread or even this update was affected.
    ends = [s['endNs'] for s in samples]
    require(all(x < y for x, y in zip(ends, ends[1:])), 'Invalid cgroup sample order')
    for tick in data:
        start = tick['qpc']
        end = start + tick['updateMs'] * 1e6
        i = bisect_right(ends, start)
        require(i > 0 and end <= ends[-1], 'Update outside measured cgroup intervals')
        tick['nearThrottle'] = any(s['throttles'] for s in samples[i:bisect_left(ends, end) + 1])


def end_wait(events):
    def at(direction, op, frame=1149, copies=False):
        times = [int(r['qpc']) for r in events if r['dir'] == direction and
                 r['op'] == op and int(r['frame']) == frame]
        if copies:
            return min(times) if times else None
        require(len(times) == 1, f'Expected one {direction} {op}')
        return times[0]

    seal = at('tx', 'Seal', 0)
    own, original = at('tx', 'Hash'), at('rx', 'Hash')
    copy = at('rx', 'HashCopy', copies=True)
    require(seal > max(own, original), 'Seal must follow both terminal originals')
    return dict(localHashToSealMs=(seal-own)/1e6, originalToSealMs=(seal-original)/1e6,
                firstCopyToSealMs=None if copy is None else (seal-copy)/1e6)


def forward_tick(lane, rd, frame):
    # ticks() joins and verifies advances.csv in exact (round, sample)
    # order. One update can contain zero or several forward advances.
    index = (rd-1) * 1150 + frame
    require(rd in (1, 2) and 0 <= frame < 1150, 'Outside the public demo')
    for tick in lane:
        if index < tick['advanceCount']:
            require(tick['round'] == rd, 'Advance crossed a round')
            return tick
        index -= tick['advanceCount']
    raise ValueError('Missing forward advance')


def detail(probe):
    # The old L8 wall/CPU partition remains valid. Extra columns are a
    # breakdown of two buckets and cannot be added to that partition.
    out = {}
    for parent, children in DETAIL.items():
        for suffix, unit in [('Ns', ''), ('CpuNs', 'Cpu')]:
            require(sum(probe[c+suffix] for c in children) <= probe[parent+suffix],
                    'Child durations exceed ' + parent)
            for child in children:
                out[child+unit] = probe[child+suffix] / 1e6
    return out


def causal(data):
    over = [t for t in data if t['updateMs'] > TICK]
    reliable = [t for t in over if not boundary_sample(t)]
    return dict(over=len(over), uncertain=len(over)-len(reliable),
                cpuOver=sum(t['cpu'] > TICK for t in reliable),
                waitOver=sum(t['wait'] > TICK for t in reliable),
                residualOver=sum(t['residual'] > TICK for t in reliable),
                nearThrottle=sum(t['nearThrottle'] for t in reliable),
                noJitGcReplay=sum(not (t['jitMs'] or t['gcMs'] or t['batchMs']) for t in reliable),
                withJit=sum(t['jitMs'] > 0 for t in reliable),
                withGc=sum(t['gcMs'] > 0 for t in reliable),
                withReplay=sum(t['batchMs'] > 0 for t in reliable),
                withVoluntary=sum(t['voluntary'] > 0 for t in reliable),
                withInvoluntary=sum(t['involuntary'] > 0 for t in reliable),
                withMajorFault=sum(t['major'] > 0 for t in reliable))


def collapse(runs):
    return describe(v for r in runs for v in r['times'])


def check_guard(seat):
    require(seat['verifiedBeforeReliableRx'] == 0 and
            any(g['round'] == 1 and g['next'] == 130 and g['entryVerified'] == 1
                and g['entries'] > 1 and (g['pollEndSpanMs'] or 0) > 0 for g in seat['hashGuards']),
            'Missing observed wait at the 128-frame guard')


def compare(left, right):
    return dict(A=collapse(left), B=collapse(right), allIdle=all(r['idle'] for r in left+right))


def phases(data, probed):
    result = summarize(data)
    result['terminalAtEntry'] = describe(t['updateMs'] for t in data if t['blocked'] == 'terminalHash')
    result['overNearThrottle'] = sum(t['updateMs'] > TICK and t['nearThrottle'] for t in data)
    if probed:
        result['bounded'] = causal(data)
        result['details'] = {c+unit: describe(t[c+unit] for t in data)
                             for names in DETAIL.values() for c in names for unit in ('', 'Cpu')}
        result['scheduler'] = {k: sum(t[k] for t in data) for k in COUNTERS}
        worst = max(data, key=lambda t: t['updateMs'])
        result['worst'].update({k: worst[k] for k in (*COUNTERS, 'nearThrottle', *result['details'])})
    return result


def read_run(folder, label, kind, mode):
    probed = kind == 'probe'
    guard = mode == 'guard'
    raw, info = audit(folder)
    require(info['l7ReferenceMatched'] and info['wireVersion'] == 3 and info['snapshotProtocol'] == 2
            and info['load']['display'] == 'headless' and info['load']['relayExit'] == 0,
            'Expected canonical L9 Linux headless match')
    if guard:
        target = info['seats']['p2']['targetFromOriginalTx']
        require(info['seats']['p1']['targetFromOriginalTx'] is None and target and
                (target['round'], target['frame'], target['holdMs'], target['delayMs']) == (1, 2, 2265, 0)
                and target['copiesDropped'] > 0 and target['copyMs'] is None,
                'Expected the R1 F2 blocked-copy control')
        check_guard(info['seats']['p2'])
    else:
        held(folder, 1134)
    with redirect_stdout(sys.stderr):
        check_sounds(folder)
        if kind == 'late':
            partial(folder, 'p2', 'p1', True)

    samples = list(rows(folder/'load.csv'))
    cores = {float(s['cores']) for s in samples}
    require(len(cores) == 1 and sum(s['peers'] == '2' for s in samples) > 0, 'Untracked pair or quota')
    bins = [{key: int(s[key]) for key in ('endNs', 'throttles', 'peers')} for s in samples]
    load = gate(folder)
    settings = set()
    data, seats = [], {}
    for index, seat in enumerate(SEATS):
        if not guard:
            check_terminal(folder, seat)
        base = folder/seat
        report = read(base/'report.json')
        require((report['Seat'], report['witness'], report['Delay'], report['Window'], report['transport'],
                 report['debugBuild'], report['trace'], report['screenshots']) ==
                (index, bool(index), 2, 8, 'Redundant', True, True, False), 'Unexpected room settings')
        require((base/'tail.csv').is_file() == probed and
                all((report['warmup'][k] == 0) == (mode == 'cold')
                    for k in ('simulationMs', 'hashMs', 'pipelineMs')), 'Mixed probes or warmup')
        log = (folder / ('host.txt' if index == 0 else 'join.txt')).read_text()
        version, = [s for s in log.splitlines() if s.startswith('Godot Engine v')]
        manifest, = [s for s in log.splitlines() if s.startswith('[LAN] manifest=')]
        require('p1=Default p2=Default stage=wing-galaxy' in manifest, 'Expected the default demo')
        settings.add((version, manifest, report['logicalCpus']))
        lane = ticks(base, probed, report)
        require(len(lane) == report['profile']['updateMs']['count'] and
                all(t['qpcHz'] == 10**9 for t in lane), 'Missing updates or incorrect clock')
        assign_load(lane, bins)
        for t in lane:
            t.update(seat=seat, run=folder.name)
        if probed:
            for t, row in zip(lane, rows(base/'tail.csv'), strict=True):
                p = {k: int(v) for k, v in row.items()}
                require(p['qpc'] == t['qpc'] and
                        all(p[k+'Calls'] == t['commits'] for k in ('Drain', 'SyncView', 'Events')) and
                        all(p[k+'Calls'] == p['SceneCalls'] for k in DETAIL['Scene']), 'Incomplete stage coverage')
                t.update(detail(p))
                t.update({k: p[k] for k in COUNTERS})
        wire = list(rows(base/'wire.csv'))
        endpoints = [end_wait([r for r in wire if int(r['round']) == rd]) for rd in (1, 2)]
        seats[seat] = dict(end=endpoints, guard=info['seats'][seat]['hashGuards'],
                           early=info['seats'][seat]['verifiedBeforeReliableRx'],
                           target=info['seats'][seat]['targetFromOriginalTx'],
                           warmup=report['warmup'], first=context(lane[0]),
                           referenceTicks={f'R{rd}F{frame}': context(forward_tick(lane, rd, frame))
                                           for rd, frame in ((1, 1122), (1, 1123), (2, 941))},
                           worst=context(max(lane, key=lambda t: t['updateMs'])),
                           update=describe(t['updateMs'] for t in lane),
                           steps=sum(r['ReplayedFrames'] for r in report['rounds']),
                           batches=sum(r['RollbackCount'] for r in report['rounds']))
        data.extend(lane)
    require(len(settings) == 1, 'Mismatched peer settings')
    result = dict(label=label, start=bins[0]['endNs'], stop=bins[-1]['endNs'],
                  cores=cores.pop(), version=settings.pop(), times=[t['updateMs'] for t in data],
                  idle=all(p['passed'] for p in load.values()), load=load, cgroup=info['load']['cgroup'],
                  framesSha256=info['sha256'], seats=seats, pooled=phases(data, probed), overlaps=overlaps(data))
    return raw, data, result


def analyze(root, group):
    kind, mode = group.split('-')
    order = PLAN[group]
    outcome = {}
    batches = []
    reference = None
    for i, label in enumerate(order):
        suffix = str(i//2 + 1) if len(order) == 4 else ''
        name = f'{kind}-{label}-{mode}{suffix}'
        raw, data, run = read_run(root/name, label, kind, mode)
        if reference is None:
            reference = raw
        require(raw == reference, 'Confirmed streams differ')
        outcome[name] = run
        batches.append(data)
    runs = list(outcome.values())
    expected(runs, order)
    sets = {}
    for label in sorted(set(order)):
        data = [t for side, batch in zip(order, batches) if side == label for t in batch]
        sets[label] = phases(data, kind == 'probe')
    pairs = []
    for i in range(0, len(order)-1, 2):
        a, b = sorted(runs[i:i+2], key=lambda r: r['label'])
        pairs.append(compare([a], [b]))
    for run in runs:
        del run['times']
    return dict(group=group, runs=outcome, pooled=sets, pairs=pairs,
                allIdle=all(r['idle'] for r in runs),
                budgetPassed=all(v['update']['over'] == 0 for v in sets.values()))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('root', type=Path)
    parser.add_argument('group', choices=PLAN)
    args = parser.parse_args()
    result = analyze(args.root, args.group)
    print(json.dumps(result, indent=2, allow_nan=False))
    if not result['allIdle']:
        sys.exit('Load gate failed. Results retained only as a loaded sample.')
    if not result['budgetPassed']:
        sys.exit('Hard 1000/60 ms update budget failed.')
