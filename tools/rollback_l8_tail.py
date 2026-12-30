"""Join real Linux L8 traces by monotonic timestamp. Does not replace the recovery gate.

Usage: python3 -B tools/rollback_l8_tail.py [--instrumented] FOLDER [FOLDER ...]
One population per invocation. Results are pooled from samples, never from percentiles.
"""
import argparse
from collections import Counter
import json
from pathlib import Path

from rollback_l3_summary import TICK, require, rows, stats
from rollback_l4_summary import gate, read
from rollback_l8_audit import SEATS, audit
from rollback_contact_gate import check_replayed

BUCKETS = 'Other Simulate Replay Hash Verify Receive Send Flush Apply Publish Witness Scene Trace Transition'.split()
COLUMNS = ('updateMs pollApplyMs flushMs confirmMs hashMs batchMs sceneMs confirmedViewMs witnessMs '
           'jitMs gcMs betweenJitMs betweenGcMs barrierMs summaryMs transitionMs').split()


def describe(values):
    return {k: round(v, 4) for k, v in stats(values, True).items()}


def stage(tick):
    return f"R{tick['round']}." + ('start' if tick['entryNext'] < 130 else 'rest')


def account(t, p):
    require(t['qpcHz'] == 10**9 and p['qpc'] == t['qpc'], 'Probe clock mismatch')
    require(all(v >= 0 for v in p.values()), 'Negative probe value')
    require(p['HashCalls'] == t['commits'], 'Missing or duplicate hash')
    ns = p['endNs'] - p['qpc']
    require(sum(p[k+'Ns'] for k in BUCKETS) == ns, 'Exclusive durations do not partition update')
    require(ns >= t['updateMs'] * 1e6 - 51, 'Probe ended before tick')
    cpu = sum(p[k+'CpuNs'] for k in BUCKETS)
    out = {k: p[k+'Ns'] / 1e6 for k in BUCKETS}
    out.update({k+'Cpu': p[k+'CpuNs'] / 1e6 for k in BUCKETS})
    # Different clock boundaries. Never zero negative residuals or assign them to GC.
    out.update(cpu=cpu / 1e6, wait=p['waitNs'] / 1e6, residual=(ns-cpu-p['waitNs']) / 1e6,
               edge=p['edgeNs'] / 1e6, span=ns / 1e6, skew=ns / 1e6 - t['updateMs'])
    return out


def boundary_sample(t):
    # Label uncertain attribution. Keep every tick in the reported distribution.
    return t['edge'] > 1 or abs(t['skew']) > 1


def ticks(base, instrumented, report):
    def read_tick(row):
        tick = {k: int(row[k]) for k in ('round', 'qpc', 'qpcHz', 'commits', 'entryNext', 'next')}
        tick.update({k: float(row[k]) for k in COLUMNS})
        tick.update(blocked=row['blocked'], period=float(row['periodMs']))
        require(all(tick[k] >= 0 for k in COLUMNS), 'Negative duration')
        tick['phase'] = stage(tick)
        return tick

    data = [read_tick(row) for row in rows(base/'ticks.csv')]
    # advances.csv is inclusive of ConfirmReady. Join by time, not by the frame
    # number, which can be simulated again after a prediction is corrected.
    advances = iter(rows(base/'advances.csv'))
    item = next(advances, None)
    count, previous = 0, 0
    for t in data:
        end = t['qpc'] + (t['updateMs'] + 0.0001) * t['qpcHz'] / 1000
        t['advanceInclusive'] = 0.
        t['advanceCount'] = 0
        while item and int(item['begin']) <= end:
            prep, a, b = (int(item[k]) for k in ('prepare', 'begin', 'end'))
            require(max(previous, t['qpc']) <= prep <= a <= b <= end and int(item['round']) == t['round']
                    and (int(item['round'])-1, int(item['sample'])) == divmod(count, 1150),
                    'Unmatched or reordered advance')
            previous = b
            t['advanceCount'] += 1
            t['advanceInclusive'] += 1000 * (b-a) / t['qpcHz']
            count += 1
            item = next(advances, None)
    require(item is None and count == 2300, 'Missing or extra forward steps')
    steps = check_replayed(base, report)
    if instrumented:
        probes = [{k: int(v) for k, v in r.items()} for r in rows(base/'tail.csv')]
        for tick, p in zip(data, probes, strict=True):
            tick.update(account(tick, p))
            require(p['SimulateCalls'] == tick['advanceCount'] and
                    p['WitnessCalls'] == tick['commits'] * int(report['witness']), 'Probe call count mismatch')
        for k, expected in [('Simulate', count), ('Replay', steps), ('Hash', 2300),
                            ('Witness', 2300 if report['witness'] else 0)]:
            require(sum(p[k+'Calls'] for p in probes) == expected, f'{base} wrong {k} count')
        require(sum(p['slices'] for p in probes) > 0 and sum(p['waitNs'] for p in probes) > 0,
                'No Linux schedule observations, cannot attribute runnable waits')
    return data


def context(t):
    fields = ['run', 'seat', 'round', 'entryNext', 'next', 'commits', 'blocked', 'updateMs',
              'advanceInclusive', 'pollApplyMs', 'sceneMs', 'batchMs', 'jitMs', 'gcMs']
    if 'cpu' in t:
        fields += ['cpu', 'wait', 'residual', 'edge', 'skew']
    out = {k: round(t[k], 4) if isinstance(t[k], float) else t[k] for k in fields}
    if 'cpu' in t:
        keys = sorted(BUCKETS, key=t.get, reverse=True)[:3]
        out['largest'] = {k: [round(t[k], 4), round(t[k+'Cpu'], 4)] for k in keys}
    return out


def overlaps(data):
    # Same-host monotonic clock. Count interval pairs, not frames; coincident
    # spikes do not establish that one endpoint caused the other to stall.
    pairs = []
    endpoints = [[t for t in data if t['seat'] == seat and t['updateMs'] > TICK] for seat in SEATS]
    for a in endpoints[0]:
        for b in endpoints[1]:
            start = max(a['qpc'], b['qpc'])
            end = min(t['qpc'] + t['updateMs'] * 1e6 for t in (a, b))
            if end > start:
                pairs.append(((end-start) / 1e6, a, b))
    if not pairs:
        return {'pairs': 0}
    duration, left, right = max(pairs, key=lambda p: p[0])
    return dict(pairs=len(pairs), maxMs=round(duration, 4),
                rightMinusLeftMs=round((right['qpc']-left['qpc']) / 1e6, 4),
                p1=context(left), p2=context(right))


def summarize(data):
    worst = max(data, key=lambda t: t['updateMs'])
    over = [t for t in data if t['updateMs'] > TICK]
    summary = dict(update=describe(t['updateMs'] for t in data), worst=context(worst),
                   phases={p: describe(t['updateMs'] for t in data if t['phase'] == p)
                           for p in sorted({t['phase'] for t in data})},
                   nonzeroPeriod=describe(t['period'] for t in data if t['period']),
                   guard=describe(t['updateMs'] for t in data if t['blocked'] == 'hashes'),
                   overWithReplay=sum(t['batchMs'] > 0 for t in over),
                   overWithoutReplayJitGc=sum(not (t['batchMs'] or t['jitMs'] or t['gcMs']) for t in over))
    fields = COLUMNS + ['advanceInclusive']
    if 'cpu' in worst:
        fields += BUCKETS + [k+'Cpu' for k in BUCKETS] + ['cpu','wait','residual','edge','skew','span']
        bounded = [t for t in over if not boundary_sample(t)]
        summary.update(largestWall=Counter(max(BUCKETS, key=t.get) for t in over),
                       largestCpu=Counter(max(BUCKETS, key=lambda k: t[k+'Cpu']) for t in over),
                       cpuOver=sum(t['cpu'] > TICK for t in over),
                       waitOver=sum(t['wait'] > TICK for t in over),
                       residualOver=sum(t['residual'] > TICK for t in over),
                       edgeOver1ms=sum(t['edge'] > 1 for t in data),
                       skewOver1ms=sum(abs(t['skew']) > 1 for t in data),
                       uncertainEdges=sum(boundary_sample(t) for t in data),
                       uncertainOver=len(over)-len(bounded),
                       boundedOverCpu=describe(t['cpu'] for t in bounded),
                       boundedOverWait=describe(t['wait'] for t in bounded),
                       boundedOverResidual=describe(t['residual'] for t in bounded),
                       longestBoundedWait=context(max(bounded, key=lambda t: t['wait'])) if bounded else None)
    summary['all'] = {k: describe(t[k] for t in data) for k in fields}
    summary['active'] = {k: describe(t[k] for t in data if t[k] > 0) for k in fields}
    return summary


def analyze(folders, instrumented):
    result = {'runs': {}, 'instrumented': instrumented}
    pooled, batches, reference, cold = [], [], None, None
    for d in folders:
        require(d.name not in result['runs'], 'Duplicate run label')
        raw, info = audit(d)
        require(info['l7ReferenceMatched'] and info['wireVersion'] == 3, 'Expected L8 reference')
        if reference is None:
            reference = raw
        require(reference == raw, 'Inputs or confirmed record differ')
        group = []
        run = result['runs'][d.name] = dict(sha256=info['sha256'], seats={}, load=read(d/'load.json'))
        if (d/'load.csv').exists():
            samples = list(rows(d/'load.csv'))
            require(any(int(s['peers']) == 2 for s in samples), 'No paired Linux CPU observations')
            run['linuxLoad'] = gate(d)
            run['pairedSamples'] = sum(int(s['peers']) == 2 for s in samples if s['phase'] == 'pair')
            run['pairThrottles'] = sum(int(s['throttles']) for s in samples if s['phase'] == 'pair')
        for s, seat in enumerate(SEATS):
            base = d/seat
            report = read(base/'report.json')
            require((report['Seat'], report['Delay'], report['Window'], report['snapshotProtocol'],
                     report['witness'], report['transport']) == (s, 2, 8, 2, bool(s), 'Redundant'), 'Settings differ')
            require((base/'tail.csv').is_file() == instrumented, 'Unexpected or missing profile')
            if cold is None:
                cold = report['warmup']['simulationMs'] == 0
            require(all((report['warmup'][k] == 0) == cold for k in ['simulationMs', 'hashMs', 'pipelineMs']),
                    'Mixed cold and prepared sessions')
            values = ticks(base, instrumented, report)
            for t in values:
                t.update(run=d.name, seat=seat)
            group.extend(values)
            batches.extend(float(r['ms']) for r in rows(base/'batches.csv'))
            run['seats'][seat] = dict(warmup=report['warmup'], update=describe(t['updateMs'] for t in values),
                                      first=context(values[0]), worst=context(max(values, key=lambda t: t['updateMs'])),
                                      early=info['seats'][seat]['verifiedBeforeReliableRx'])
        require(all(t['qpcHz'] == 10**9 for t in group), 'Expected Linux monotonic nanoseconds')
        run['pooled'] = summarize(group)
        run['overlaps'] = overlaps(group)
        pooled.extend(group)
    result.update(cold=cold, pooled=summarize(pooled), replayBatches=describe(batches))
    return result


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--instrumented', action='store_true')
    ap.add_argument('runs', nargs='+', type=Path)
    args = ap.parse_args()
    print(json.dumps(analyze(args.runs, args.instrumented), indent=2, allow_nan=False))
