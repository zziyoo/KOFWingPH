"""Same-host over-budget updates. The circular shifts are descriptive controls, not a causal test."""
import argparse
from bisect import bisect_right
from collections import defaultdict
import json
from pathlib import Path

from rollback_l3_summary import TICK, require, rows, stats
from rollback_l8_audit import SEATS, audit
from rollback_l9_summary import Observer

NS = 1_000_000_000
PHASES = 41


def shift(spans, duration, offset):
    """Rotate half-open intervals within ONE common round, preserving their length."""
    result = []
    for start, end in spans:
        begin = (start + offset) % duration
        stop = begin + end - start
        result.append((begin, min(stop, duration)))
        if stop > duration:
            result.append((0, stop - duration))
    return sorted(result)


def intersections(left, right):
    hits = []
    i = j = 0
    while i < len(left) and j < len(right):
        a, b = left[i]
        c, d = right[j]
        if max(a, c) < min(b, d):
            hits.append((max(a, c), min(b, d)))
        if b <= d:
            i += 1
        if d <= b:
            j += 1
    return hits


def covering(spans, at):
    i = bisect_right(spans, (at, float('inf'))) - 1
    return i >= 0 and at < spans[i][1]


def timeline(folder, seat, *, draw=False):
    rounds = defaultdict(list)
    last = 0
    for row in rows(folder/seat/'ticks.csv'):
        begin, ms = int(row['qpc']), float(row['updateMs'])
        if draw:
            require(row['renderMs'] and row['postMs'], 'Missing draw timestamp')
            post, ms = float(row['postMs']), float(row['renderMs'])
            require(post >= ms >= 0, 'Invalid draw interval')
            begin += round(post * 1e6) - round(ms * 1e6)
        require(int(row['qpcHz']) == NS and begin >= last and ms >= 0, 'Unexpected tick clock')
        last = begin + round(ms * 1e6)
        rounds[int(row['round'])].append((begin, last, ms))
    return rounds


def compare(pairs, threshold):
    totals = [0] * PHASES
    work = [[], [], []]
    peaks = []
    active = 0
    for name, left, right, observer in pairs:
        require(left and left.keys() == right.keys(), 'Unpaired rounds')
        for rd, p1 in left.items():
            p2 = right[rd]
            # Exclude one second at either end of the shared playing time.
            # Never rotate a stall across a countdown or into another round.
            begin = max(p1[0][0], p2[0][0]) + NS
            stop = min(p1[-1][1], p2[-1][1]) - NS
            duration = stop - begin
            require(duration > 0, 'No common interior')
            active += duration
            a, b = ([(max(x, begin)-begin, min(y, stop)-begin) for x, y, t in ticks
                     if t > threshold and x < stop and begin < y] for ticks in (p1, p2))
            for i in range(PHASES):
                hits = intersections(a, shift(b, duration, i * duration // PHASES))
                totals[i] += sum(y-x for x, y in hits)
                if i == 0:
                    peaks.extend((y-x, name, rd, begin+x) for x, y in hits)
            if observer:
                # Classify by start, not by any overlap with a possibly long
                # sum. A single observation counts once even with two stalls.
                require(observer.end[0] <= begin and stop <= observer.wake[-1], 'Partial observer timeline')
                for row in observer.log:
                    at = row['workStartNs'] - begin
                    if 0 <= at < duration:
                        count = covering(a, at) + covering(b, at)
                        work[count].append(row['workCpuNs'] / 1e6)
    return dict(overMs=threshold, commonMs=active / 1e6, jointMs=totals[0] / 1e6,
                jointIntervals=len(peaks), shiftedMs=stats(n / 1e6 for n in totals[1:]),
                peak=[dict(ms=n/1e6, run=name, round=rd, startNs=start)
                      for n, name, rd, start in sorted(peaks, reverse=True)[:3]],
                sumCpuMsByActiveSeats=[stats(group) for group in work])


def displays(folder):
    # An optional Xvfb wrapper records the display and then execs Godot.
    labels = []
    for seat, role in zip(SEATS, ('host', 'join')):
        path = folder/(seat+'-display.txt')
        if path.exists():
            side, pid, display = path.read_text().split()
            require(side == seat and pid == (folder/(role+'.pid')).read_text().strip() and
                    display.startswith(':'), 'Display does not match the observed local process')
            labels.append(display)
    require(len(labels) in (0, 2), 'Missing peer display')
    return len(set(labels)) or None


def analyze(folders, *, cross_draw=False):
    pairs = []
    reverse = []
    names = set()
    keys = set()
    for folder in folders:
        require(folder.name not in names, 'Repeated run name')
        names.add(folder.name)
        _, info = audit(folder)
        load = info['load']
        require(not cross_draw or load['display'] == 'x11', 'Use X11 for draw comparison')
        observer = Observer(folder, load['observer']) if load.get('observer') else None
        require(not observer or observer.fixed, 'No independent work samples')
        targets = tuple((seat, t['round'], t['frame'], t['holdMs'], t['delayMs'],
                         t.get('requestsAfter'), t.get('resumeFrame'), bool(t['copiesDropped']))
                        for seat in SEATS if (t := info['seats'][seat]['targetFromOriginalTx']))
        keys.add((load['display'], load['profile'], load['matches'], load['delay'], load.get('witness'),
                  load.get('transport'), load.get('backgroundJitter'), load.get('jitDump'),
                  load.get('keyProbe'), load.get('recordEnet'), observer.sleep_ms if observer else None,
                  tuple(sorted(load['assemblies'].items())), info['sha256'], targets,
                  load.get('stallSenderFps'), load.get('sweepInput'), displays(folder)))
        pairs.append((folder.name, timeline(folder, 'p1'), timeline(folder, 'p2', draw=cross_draw), observer))
        if cross_draw:
            reverse.append((folder.name, timeline(folder, 'p2'), timeline(folder, 'p1', draw=True), observer))
    require(len(keys) == 1, 'Mixed settings, assemblies or frame files')
    require(len({p1[1][0][0] for _, p1, _, _ in pairs}) == len(pairs), 'Reused timing trace')
    limits = TICK, 50, 100, 200
    result = [compare(pairs, limit) for limit in limits]
    if cross_draw:
        return dict(displays=next(iter(keys))[-1], p1UpdateP2Draw=result,
                    p2UpdateP1Draw=[compare(reverse, limit) for limit in limits])
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('runs', nargs='+', type=Path)
    parser.add_argument('--cross-draw', action='store_true', help='Compare each update with the other seat’s draw')
    args = parser.parse_args()
    print(json.dumps(analyze(args.runs, cross_draw=args.cross_draw), indent=2))
