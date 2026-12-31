"""Re-audit raw Linux runs and pool actual observations. No percentile-of-percentiles.
Usage: python3 -B tools/rollback_l9_summary.py OUT RUN... [--grid]
The grid requires one L7 and one candidate set on the same display, each with
D0/2/4 x clean/loss/jitter and one uninterrupted D2 jitter ten-match pair.
"""
import argparse
from bisect import bisect_left, bisect_right
from collections import Counter, defaultdict
import csv
import math
from pathlib import Path

from rollback_l3_summary import TICK, require, rows, stats
from rollback_l4_summary import Samples, WINDOW, read, ticks
from rollback_l8_audit import SEATS, audit
from rollback_l9_jit import first_events

GRID = Counter([(d, p, 1) for d in (0, 2, 4) for p in ('clean', 'loss', 'jitter')] + [(2, 'jitter', 10)])
BUDGET = {'updateMs', 'renderMs', 'postMs', 'batchMs', 'firstStepMs', 'firstCommitTickMs',
          'commitCallbackMs', 'recordWithGrowthMs', 'recordWithoutGrowthMs',
          'firstRecordPast4KiBMs', 'sameFrameCommitOverlapMs', 'sameFrameRecordOverlapMs'}
METRICS = ('updateMs', 'renderMs', 'postMs', 'batchMs', 'periodMs', 'firstStepMs', 'firstCommitTickMs',
           'firstJitMs', 'setupPipelineMs', 'warmupMs', 'setupJitMs',
           'pollApplyMs', 'flushMs', 'confirmMs', 'confirmedViewMs', 'hashMs', 'sceneMs', 'jitMs', 'gcMs',
           'threadCpuMs', 'sampleToConfirmMs', 'sampleToDrawMs', 'sampleToPostDrawMs', 'prepareToCommitMs',
           'commitCallbackMs', 'recordWithGrowthMs', 'recordWithoutGrowthMs', 'firstRecordPast4KiBMs',
           'sameFrameCommitOverlapMs', 'sameFrameRecordOverlapMs',
           'reliableTransitMs', 'firstHashTransitMs', 'localHashToVerifiedEndMs',
           'unverifiedConfirmedFrames', 'historyUsedFrames',
           WINDOW, 'hashGuardPollSpanMs', 'trackWaitMs', 'inputWaitMs', 'hashWaitMs', 'predictionWaitMs',
           'mixedWaitMs', 'terminalUpdateMs', 'terminalPostMs', 'observerGapMs', 'fixedWorkMs', 'fixedWorkCpuMs',
           'overlapWorkMs', 'otherWorkMs', 'overlapWorkCpuMs', 'otherWorkCpuMs')


def paired_grid():
    """Keep the run and re-audit order identical, including alternating the two builds."""
    for i, fixture in enumerate(GRID):
        yield fixture, (3, 2) if i % 2 else (2, 3)


def percentiles(scope, version, display, data):
    for metric in METRICS:
        v = sorted(data.columns[metric])
        s = stats(v, metric in BUDGET)
        yield dict(scope=scope, wire=version, display=display, metric=metric, n=len(v),
                   p50=s.get('p50'), p95=s.get('p95'), p99=s.get('p99'),
                   p999=v[math.ceil(len(v)*999/1000)-1] if v else None,
                   maximum=s.get('max'), over16_667=s.get('over'))


class Observer:
    """Enclose the update in two complete samples. Bracket times are not in-update CPU times."""
    def __init__(self, folder, info):
        self.log = [{k: int(x) if x else None for k, x in r.items()} for r in rows(folder/'observer.csv')]
        self.wake = [r['wakeNs'] for r in self.log]
        self.end = [r['sampledNs'] for r in self.log]
        self.sleep_ms = info['intervalMs']
        require(len(self.log) == info['samples'] and len(self.log) > 1 and
                all(a <= b < c for a, b, c in zip(self.wake, self.end, self.wake[1:])),
                f'{folder}: invalid observer timeline')
        self.fixed = info.get('workItems')
        self.rounds = {s: {} for s in SEATS}
        self.overruns = []
        if self.fixed:
            require(self.fixed == 4096 and
                    all(r['wakeNs'] <= r['workStartNs'] <= r['workEndNs'] <= r['sampledNs'] and
                        r['workCpuNs'] >= 0 for r in self.log), f'{folder}: invalid work sample')

    def register(self, t, seat):
        require(int(t['qpcHz']) == 1_000_000_000, 'Expected nanosecond Stopwatch')
        start = int(t['qpc'])
        stop = start + round(float(t['updateMs'])*1e6)
        self.rounds[seat].setdefault(t['round'], [start, stop])[1] = stop
        if float(t['updateMs']) > TICK:
            self.overruns.append((start, stop))

    def include(self, data):
        # One independent time series for the pair. Do not double-count it by seat.
        for start, end in zip(self.wake, self.wake[1:]):
            data.add('observerGapMs', (end-start)/1e6)
        if self.fixed:
            # Count each sum by start time, even if both games overran. Compare
            # samples within the same rounds, excluding setup and countdowns.
            a, b = self.rounds.values()
            require(a.keys() == b.keys(), 'Observer needs both seats')
            active = [(max(a[k][0], b[k][0]), min(a[k][1], b[k][1])) for k in a]
            def coverage(intervals):
                starts = sorted(x for x, _ in intervals)
                ends = sorted(y for _, y in intervals)
                return lambda at: bisect_right(starts, at) > bisect_right(ends, at)
            playing = coverage(active)
            over = coverage(self.overruns)
            for r in self.log:
                at = r['workStartNs']
                wall, cpu = (r['workEndNs']-at)/1e6, r['workCpuNs']/1e6
                data.add('fixedWorkMs', wall)
                data.add('fixedWorkCpuMs', cpu)
                if playing(at):
                    group = 'overlap' if over(at) else 'other'
                    data.add(group+'WorkMs', wall)
                    data.add(group+'WorkCpuMs', cpu)

    def bracket(self, t, seat):
        require(int(t['qpcHz']) == 1_000_000_000, 'Expected nanosecond Stopwatch')
        start = int(t['qpc'])
        stop = start + round(float(t['updateMs'])*1e6)
        i, j = bisect_right(self.end, start)-1, bisect_left(self.wake, stop)
        require(0 <= i < j < len(self.log), 'Observer failed to bracket update')
        a, b = self.log[i], self.log[j]
        def delta(key, scale=1e6):
            if a[key] is None or b[key] is None:
                return None
            require(b[key] >= a[key], 'Non-monotonic observer counter')
            return round((b[key]-a[key])/scale, 4)
        spans = [(self.wake[k-1], self.wake[k]) for k in range(i+1, j+1)]
        max_overlap = max((min(stop, y)-max(start, x) for x, y in spans if y-x > 2*self.sleep_ms*1e6), default=0)
        work = cpu = overlap = None
        if self.fixed:
            # Report the slowest fixed sum that actually overlapped the update.
            # A long sleep interval does not on its own mean a slow sum.
            hits = [(r['workEndNs']-r['workStartNs'], r['workCpuNs'],
                     min(stop, r['workEndNs'])-max(start, r['workStartNs']))
                    for r in self.log[i+1:j] if r['workStartNs'] < stop and start < r['workEndNs']]
            if hits:
                work, cpu, overlap = (round(v/1e6, 5) for v in max(hits))
        return dict(bracketMs=round((self.end[j]-self.wake[i])/1e6, 4),
                    taskRunBracketMs=delta(seat+'RunNs'), taskWaitBracketMs=delta(seat+'WaitNs'),
                    throttleBracketMs=delta('throttledUs', 1000),
                    maxGapMs=round(max(y-x for x, y in spans)/1e6, 4),
                    gapOverlapMs=round(max_overlap/1e6, 4),
                    fixedWorkMs=work, fixedWorkCpuMs=cpu, fixedWorkOverlapMs=overlap)


def hash_samples(folder, data):
    """Use the audited per-frame control stream. Only pair processes on the same Linux host."""
    ledgers = {}
    for seat in SEATS:
        sent, ordered, first = {}, {}, {}
        for message in rows(folder/seat/'wire.csv'):
            op = message['op']
            if op not in ('Hash', 'HashCopy'):
                continue
            key = int(message['round']), int(message['frame'])
            stamp = int(message['qpc'])
            if message['dir'] == 'rx':
                first.setdefault(key, stamp)
                if op == 'Hash':
                    ordered[key] = stamp
            elif op == 'Hash':
                sent[key] = stamp
        ledgers[seat] = sent, ordered, first
    for index, seat in enumerate(SEATS):
        sent, ordered, first = ledgers[seat]
        peer = ledgers[SEATS[1-index]][0]
        n = 0
        for t in rows(folder/seat/'ticks.csv'):
            require(int(t['qpcHz']) == 10**9, 'Expected nanosecond Stopwatch')
            end = int(t['qpc']) + round(float(t['updateMs'])*1e6)
            verified = int(t['verified'])
            data.add('unverifiedConfirmedFrames', int(t['confirmed'])-verified)
            data.add('historyUsedFrames', int(t['next'])-1-verified)
            for f in range(int(t['entryVerified'])+1, verified+1):
                key = int(t['round']), f
                require(peer[key] <= first[key] <= ordered[key] and
                        max(first[key], sent[key]) <= end + 100, 'Invalid hash transit or tick timestamps')
                data.add('reliableTransitMs', (ordered[key]-peer[key])/1e6)
                data.add('firstHashTransitMs', (first[key]-peer[key])/1e6)
                # VerifiedFrame is observed at tick end, not at the exact
                # comparison. A confirmation may already have matched at send.
                data.add('localHashToVerifiedEndMs', max(0, end-sent[key])/1e6)
                n += 1
        require(n == len(sent) == len(ordered) == len(first), 'Incomplete per-frame verification samples')


def link_overruns(tails):
    """Intersect over-budget updates on the same Linux monotonic clock."""
    groups = {s: [] for s in SEATS}
    for t in tails:
        require(int(t['qpcHz']) == 1_000_000_000, 'Expected nanosecond Stopwatch')
        start = int(t['qpc'])
        stop = start + round(float(t['updateMs'])*1e6)
        t.update(peerOverrunOverlapMs=0, peerLongestOverlapMs=0, peerEntry=None, peerRound=None, peerUpdateMs=None)
        groups[t['seat']].append((start, stop, t))
    left, right = groups.values()
    i = j = 0
    while i < len(left) and j < len(right):
        a, b, first = left[i]
        c, d, second = right[j]
        ms = (min(b, d)-max(a, c))/1e6
        if ms > 0:
            for item, peer in ((first, second), (second, first)):
                item['peerOverrunOverlapMs'] = round(item['peerOverrunOverlapMs'] + ms, 6)
                if ms > item['peerLongestOverlapMs']:
                    item.update(peerLongestOverlapMs=ms, peerEntry=peer['entryNext'],
                                peerRound=peer['round'], peerUpdateMs=peer['updateMs'])
        if b <= d:
            i += 1
        if d <= b:
            j += 1


def commit_samples(base, data):
    """Recorded room callbacks only. Logical FileStream position cannot identify a physical I/O."""
    previous = 0
    spans = {}
    for row in rows(base/'commits.csv'):
        key = int(row['round']), int(row['frame'])
        enter, begin, stop, end = (int(row[k]) for k in ('enter', 'record', 'recorded', 'end'))
        spans[key] = enter, begin, stop, end
        position = int(row['position'])
        data.add('commitCallbackMs', (end-enter)/1e6)
        data.add('recordWithGrowthMs' if position > previous else 'recordWithoutGrowthMs', (stop-begin)/1e6)
        if previous <= 4096 < position:
            data.add('firstRecordPast4KiBMs', (stop-begin)/1e6)
        previous = position
    return spans


def commit_overlap(callbacks, data):
    # Both streams were audited against identical (round, frame) pairs.
    # Each pair contributes exactly once, including non-overlap as zero.
    left, right = callbacks
    for key, (enter, begin, stop, end) in left.items():
        peer_enter, peer_begin, peer_stop, peer_end = right[key]
        data.add('sameFrameCommitOverlapMs', max(0, min(end, peer_end)-max(enter, peer_enter))/1e6)
        data.add('sameFrameRecordOverlapMs', max(0, min(stop, peer_stop)-max(begin, peer_begin))/1e6)


def collect(base, info, observer, tails):
    seat, name = base.name, base.parent.name
    s, report = info['seats'][seat], read(base/'report.json')
    delay, load = info['delay'], info['load']
    data = Samples()
    ticks(base, {r['round']: r['verified'] for r in report['rounds']}, data)
    data.add('firstStepMs', s['firstStep']['updateMs'])
    data.add('firstJitMs', s['firstStep']['jitMs'])
    # WarmUp records three successive wall intervals. Compilation can overlap
    # any of them, so do not add it to the pre-Ready cost.
    setup = report['warmup']
    warmup = sum(setup[k] for k in ('simulationMs', 'hashMs', 'pipelineMs'))
    data.add('setupPipelineMs', setup['pipelineMs'])
    data.add('warmupMs', warmup)
    data.add('setupJitMs', setup['jitMs'])
    first_commit, opening = None, []
    for t in rows(base/'ticks.csv'):
        if t['round'] == '1':
            opening.append(t)
        if observer:
            observer.register(t, seat)
        if float(t['periodMs']) > 0:
            data.add('periodMs', t['periodMs'])
        if first_commit is None and int(t['commits']):
            first_commit = t
            data.add('firstCommitTickMs', t['updateMs'])
        if float(t['updateMs']) > TICK:
            columns = ('round', 'entryNext', 'next', 'qpc', 'qpcHz', 'commits', 'updateMs', 'pollApplyMs', 'confirmMs',
                       'hashMs', 'batchMs', 'sceneMs', 'flushMs', 'jitMs', 'gcMs', 'threadCpuMs')
            tails.append(dict(run=name, seat=seat, **{k: t[k] for k in columns},
                              **(observer.bracket(t, seat) if observer else {})))
    for batch in rows(base/'batches.csv'):
        data.add('batchMs', batch['ms'])
    for guard in s['hashGuards']:
        data.add('hashGuardPollSpanMs', guard['pollEndSpanMs'])
    for wait in s['waits'] or ():
        data.add('trackWaitMs', wait['ms'])
        cause = {1: 'inputWaitMs', 2: 'hashWaitMs', 4: 'predictionWaitMs'}
        data.add(cause.get(wait['mask'], 'mixedWaitMs'), wait['ms'])
    # For input edges only. Target is the local sample plus the negotiated delay.
    advances = {(int(a['round']), int(a['sample'])): int(a['prepare']) for a in rows(base/'advances.csv')}
    require(int(first_commit['qpcHz']) == 10**9, 'Expected nanosecond Stopwatch')
    commits = commit_samples(base, data)
    event_cost = {}
    for event, frame, tick in first_events(base, opening):
        enter, record, recorded, end = commits[1, frame]
        # This update can contain other frames. Keep the individual callback,
        # view (including optional witness) and recording intervals separate.
        label = 'first' + event
        event_cost.update({label + 'Frame': frame, label + 'Ms': tick['updateMs'],
                           label + 'JitMs': tick['jitMs'], label + 'CallbackMs': (end-enter)/1e6,
                           label + 'ViewMs': (record-enter)/1e6, label + 'RecordMs': (recorded-record)/1e6})
    for e in rows(base/'feedback.csv'):
        for k in ('sampleToConfirmMs', 'sampleToDrawMs', 'sampleToPostDrawMs'):
            data.add(k, e[k])
        rd, f = int(e['round']), int(e['sample'])
        span = commits[rd, f+delay][-1]-advances[rd, f]
        require(span >= 0, f'{base}: commit before prepare')
        data.add('prepareToCommitMs', round(1000*span/int(first_commit['qpcHz']), 4))
    worst = data.worst['updateMs']['row']
    convert = lambda v: round(v, 4) if v is not None else None
    line = dict(run=name, wire=info['wireVersion'], display=load['display'], profile=load['profile'],
                delay=delay, matches=info['matches'], seat=seat, witness=int(s['witness']),
                confirmed=report['confirmed'], events=report['events'], batches=len(data.columns['batchMs']),
                replayed=sum(r['ReplayedFrames'] for r in report['rounds']),
                longestReplay=max(r['MaxRollbackLength'] for r in report['rounds']),
                guards=len(s['hashGuards']), earlyVerified=s['verifiedBeforeReliableRx'],
                copiesSent=s['wire']['HashCopyTx'], requestsSent=s['wire']['HashRequestTx'],
                maxWaitMs=convert(s['trackWaitMs']['max']), totalWaitMs=convert(s['totalWaitMs']),
                meanRttMs=convert(report['rttMeanMs']), txBytesSec=convert(s['txBytesSec']),
                meanCores=convert(load['meanCores']), throttleCount=load['cgroup'].get('nr_throttled'),
                setupPipelineMs=setup['pipelineMs'], warmupMs=convert(warmup), setupJitMs=setup['jitMs'],
                firstMs=s['firstStep']['updateMs'], firstJitMs=s['firstStep']['jitMs'],
                firstCommitTickMs=first_commit['updateMs'], missingPost=s['missingPostDraw'],
                missingTerminalPost=s['missingTerminalPostDraw'], ticks=s['updatesMs']['n'],
                over16_667=s['updatesMs']['over'], slowestMs=worst['updateMs'], slowestRound=worst['round'],
                slowestEntry=worst['entryNext'], slowestJitMs=worst['jitMs'], slowestGcMs=worst['gcMs'],
                slowestThreadCpuMs=worst['threadCpuMs'], framesSha256=info['sha256'], **event_cost)
    return line, data, commits


def write(path, records):
    if not records:
        return
    with path.open('x', newline='', encoding='utf8') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(dict.fromkeys(k for r in records for k in r)), lineterminator='\n')
        writer.writeheader()
        writer.writerows(records)


def summarize(out, folders, grid):
    runs, tails, tables = [], [], []
    crossings = []
    pools = defaultdict(Samples)
    fixtures, builds = defaultdict(Counter), defaultdict(set)
    names = {}
    settings = set()
    require(len(set(f.name for f in folders)) == len(folders), 'Duplicate run name')
    for folder in folders:
        _, info = audit(folder)
        load, version = info['load'], info['wireVersion']
        display = load['display']
        if grid:
            require(load['sameAssemblies'] and not load.get('jitDump') and not load.get('recordEnet') and
                    not load.get('recordOrdered') and
                    not load['keyProbe'] and load.get('witness', True) and
                    load.get('transport', 'Redundant') == 'Redundant', 'Grid needs scripted redundant pairs with P2 witness')
            if version == 3:
                require(all(s['waits'] is not None and s['cpuSamples'] == s['updatesMs']['n']
                            for s in info['seats'].values()), 'Incomplete candidate trace')
            fixture = info['delay'], load['profile'], info['matches']
            fixtures[version][fixture] += 1
            names[version, fixture] = folder.name
            builds[version].add(tuple(sorted(load['assemblies'].items())))
            observer = load.get('observer') or {}
            settings.add((display, observer.get('intervalMs'), observer.get('workItems'), observer.get('stealHz')))
        observer = Observer(folder, load['observer']) if load.get('observer') else None
        both, pair_tails, callbacks = Samples(), [], []
        for seat in SEATS:
            line, samples, commits = collect(folder/seat, info, observer, pair_tails)
            runs.append(line)
            crossings.extend(dict(run=folder.name, seat=seat, **event)
                             for event in info['seats'][seat]['requiredCopies'])
            callbacks.append(commits)
            both.merge(samples)
        commit_overlap(callbacks, both)
        link_overruns(pair_tails)
        tails.extend(pair_tails)
        hash_samples(folder, both)
        if observer:
            observer.include(both)
        tables.extend(percentiles(folder.name, version, display, both))
        if grid:
            pools[version, display, 'matrix' if info['matches'] == 1 else 'series'].merge(both)
    if grid:
        require(set(fixtures) == {2, 3} and all(v == GRID for v in fixtures.values()), 'Incomplete network grid')
        require(len(settings) == 1 and all(len(v) == 1 for v in builds.values()), 'Mixed builds or display settings')
        # A shell glob groups versions and sorts profiles lexically. Restore
        # acquisition order from audited settings, preserving order within runs.
        order = {names[v, fixture]: (i, j) for i, (fixture, vs) in enumerate(paired_grid())
                 for j, v in enumerate(vs)}
        runs.sort(key=lambda r: order[r['run']])
        tails.sort(key=lambda r: order[r['run']])
        crossings.sort(key=lambda r: order[r['run']])
        tables.sort(key=lambda r: order[r['scope']])
        for (version, display, scope), data in sorted(pools.items()):
            tables.extend(percentiles(scope, version, display, data))
    out.mkdir(exist_ok=False, parents=True)
    write(out/'runs.csv', runs)
    write(out/'samples.csv', tables)
    write(out/'tails.csv', tails)
    write(out/'required-copies.csv', crossings)
    print(f'{len(folders)} runs, {sum(r["confirmed"] for r in runs)} confirmations, '
          f'{sum(r["events"] for r in runs)} events, {len(tails)} updates over one 60 Hz tick')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('out', type=Path)
    parser.add_argument('runs', type=Path, nargs='+')
    parser.add_argument('--grid', action='store_true')
    args = parser.parse_args()
    summarize(args.out, args.runs, args.grid)
