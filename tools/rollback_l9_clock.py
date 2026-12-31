"""Pair slow Linux update clusters with same-duration, within-round clock controls.

No attribution to an individual process from the machine-wide /proc/stat counter.
This diagnostic uses monotonic time and retains the observer's own sampling gaps.
"""
import argparse
from bisect import bisect_right
from collections import defaultdict
import csv
import json
import math
from pathlib import Path
from statistics import mean, median
import subprocess
import sys
import time

from rollback_l3_summary import require, rows
from rollback_l4_summary import read
from rollback_l8_pair import cpu, observe
from rollback_l9_summary import Observer

MS = 10**6
SEC = 10**9


def worker(path, size, seconds):
    work = range(size)
    expected = size*(size-1)//2
    records = []
    end = time.monotonic_ns() + seconds*SEC
    while time.monotonic_ns() < end:
        before = time.thread_time_ns()
        start = time.monotonic_ns()
        value = sum(work)
        stop = time.monotonic_ns()
        after = time.thread_time_ns()
        require(value == expected, 'Incorrect fixed-work result')
        records.append((start, stop, after-before))
        time.sleep(.015)
    with path.open('x', newline='', encoding='ascii') as stream:
        writer = csv.writer(stream)
        writer.writerow(('start', 'end', 'cpu'))
        writer.writerows(records)


def reference(folder, size, seconds):
    folder.mkdir(parents=True)
    peers = []
    initial = cpu()
    begin = time.monotonic()
    try:
        for name in ('p1', 'p2'):
            if peers:
                time.sleep(.109)
            peers.append(subprocess.Popen([sys.executable, '-B', __file__, '--worker', folder/(name+'.csv'),
                                           '--size', str(size), '--seconds', str(seconds)]))
        trace = observe(peers, folder, 5, begin+seconds+20, sample_host=True)
        require(all(p.wait(timeout=10) == 0 for p in peers), 'Failed reference worker')
    finally:
        for p in peers:
            if p.poll() is None:
                p.terminate()
                p.wait(timeout=10)
    summary = dict(k=size, duration=seconds, observer=trace, elapsed=time.monotonic()-begin,
                   cgroup={k: v-initial[k] for k, v in cpu().items() if k in initial})
    (folder/'summary.json').write_text(json.dumps(summary, indent=2))


def histories(folder, control):
    for name in ('p1', 'p2'):
        if control:
            yield [(int(t['start']), int(t['end'])-int(t['start'])) for t in rows(folder/(name+'.csv'))]
        else:
            rounds = defaultdict(list)
            for t in rows(folder/name/'ticks.csv'):
                require(int(t['qpcHz']) == SEC, 'Expected nanosecond trace')
                rounds[t['round']].append((int(t['qpc']), round(float(t['updateMs'])*MS)))
            yield from rounds.values()


def clusters(history, threshold):
    """Trim a second from each end. Start a new cluster only after a gap >500 ms."""
    lo, hi = history[0][0]+SEC, history[-1][0]-SEC
    peaks = [t for t, length in history if lo <= t < hi and length > threshold*MS]
    return lo, hi, [t for j, t in enumerate(peaks) if j == 0 or t-peaks[j-1] > 500*MS]


def offsets(stamps, ticks, hz, when):
    # Attribute a delta to its read completion. Never interpolate through
    # a hole or use the observer clock as the execution time of one seat.
    result = []
    for shift in (-SEC, 0, SEC):
        a = bisect_right(stamps, when+shift-100*MS)-1
        b = bisect_right(stamps, when+shift+300*MS)-1
        require(0 <= a <= b < len(stamps), 'Missing clock bracket')
        result.append((ticks[b]-ticks[a])*1000/hz)
    return result


def pack(values):
    if not values:
        return None
    values = sorted(values)
    return dict(mean=round(mean(values), 4), median=round(median(values), 4),
                p95=round(values[math.ceil(len(values)*.95)-1], 4), maximum=round(values[-1], 4))


def inspect(folders):
    samples, cpus, hz, kind = 0, set(), set(), set()
    gaps, costs, work = [], [], []
    result = {}
    for folder in folders:
        ref = (folder/'summary.json').is_file()
        data = read(folder/('summary.json' if ref else 'load.json'))
        kind.add(data['k'] if ref else data['profile'])
        info = data['observer']
        trace = Observer(folder, info)
        cpus.add(info['hostCpus'])
        hz.add(info['stealHz'])
        require(len(cpus) == len(hz) == len(kind) == 1 and info['intervalMs'] == 5, 'Mixed sample settings')
        require(all(t['wakeNs'] <= t['statStartNs'] <= t['statEndNs'] <= t['workStartNs'] for t in trace.log),
                'Misplaced host sample')
        stamps = [t['statEndNs'] for t in trace.log]
        ticks = [t['stealTicks'] for t in trace.log]
        require(all(a <= b for a, b in zip(ticks, ticks[1:])), 'Non-monotonic steal counter')
        gaps.extend((b-a)/MS for a, b in zip(stamps, stamps[1:]))
        costs.append(info['cpuSeconds']/data['elapsed'])
        samples += len(stamps)
        histories_here = list(histories(folder, ref))
        require(len(histories_here) == (2 if ref else 4*data['matches']), 'Incomplete history')
        for history in histories_here:
            require(history and all(a < b for (a, _), (b, _) in zip(history, history[1:])), 'Unordered history')
            work.extend(length/MS for _, length in history)
            for threshold in (1000/60, 50, 100):
                item = result.setdefault(round(threshold, 4), dict(clusters=0, lagTrials=0, lags=[0]*5, windows=[]))
                lo, hi, peaks = clusters(history, threshold)
                item['clusters'] += len(peaks)
                for when in peaks:
                    if when+3200*MS <= hi:
                        item['lagTrials'] += 1
                        for j in range(5):
                            first = when+(1200+400*j)*MS
                            item['lags'][j] += any(first <= t < first+400*MS for t in peaks)
                    if when-1100*MS < max(stamps[0], lo) or when+1300*MS > min(stamps[-1], hi):
                        continue
                    item['windows'].append(offsets(stamps, ticks, info['stealHz'], when))
    for item in result.values():
        windows = item.pop('windows')
        item.update(trials=len(windows), higher=sum(b > (a+c)/2 for a, b, c in windows),
                    stealMs=[pack([row[i] for row in windows]) for i in range(3)],
                    differenceMs=pack([b-(a+c)/2 for a, b, c in windows]))
    return dict(pairs=len(folders), hostCpus=cpus.pop(), stealHz=hz.pop(), profile=kind.pop(),
                samples=samples, gapMs=pack(gaps), observerCores=pack(costs), durationsMs=pack(work), thresholds=result)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    mode = p.add_mutually_exclusive_group(required=True)
    mode.add_argument('--reference', type=Path, help='Run two fixed-work children only, in a fresh folder')
    mode.add_argument('--worker', type=Path, help=argparse.SUPPRESS)
    mode.add_argument('--inspect', type=Path, nargs='+', help='Matched reference runs or --sample-ms 5 --sample-host runs')
    p.add_argument('--size', choices=(65536, 131072), type=int, default=65536)
    p.add_argument('--seconds', type=int, default=60, choices=range(6, 181), metavar='6..180')
    args = p.parse_args()
    if args.inspect:
        require(len(set(f.resolve() for f in args.inspect)) == len(args.inspect), 'Duplicate folder')
        print(json.dumps(inspect(args.inspect), indent=2, allow_nan=False))
    else:
        (worker if args.worker else reference)(args.worker or args.reference, args.size, args.seconds)
