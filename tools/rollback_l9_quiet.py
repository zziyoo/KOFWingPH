"""Compare untraced, no-witness D2/W8 Release reports. No claims about packet timing.

The eight-way layout crosses host display, network and binary. --initial
checks the untraced A/B subset of the earlier X11 trace-on/off comparison.
"""
import argparse
from collections import Counter
from hashlib import sha256
import json
import math
from pathlib import Path
from statistics import median

from rollback_l3_summary import require, rows
from rollback_l4_summary import read
from rollback_l8_audit import check_network, frames
from rollback_l8_pair import assemblies

ROUNDS = dict.fromkeys(range(1, 7), 1150)
COUNT = sum(ROUNDS.values())


def replays(base, report):
    batches = list(rows(base/'batches.csv'))
    steps = list(rows(base/'replay.csv'))
    p = report['profile']
    require(len(batches) == p['batchMs']['count'] and len(steps) == p['replayMs']['count'],
            f'{base}: replay counts')
    expected = []
    for b in batches:
        rd, start, n = (int(b[key]) for key in ('round', 'start', 'length'))
        require(rd in ROUNDS and 1 <= n <= 8 and 0 <= start < start+n == int(b['newFrame']),
                f'{base}: replay window')
        expected.extend((rd, f) for f in range(start, start+n))
    require(expected == [(int(r['round']), int(r['frame'])) for r in steps], f'{base}: replay sequence')
    for rd, r in enumerate(report['rounds'], 1):
        lengths = [int(b['length']) for b in batches if int(b['round']) == rd]
        require((len(lengths), sum(lengths), max(lengths, default=0)) ==
                (r['RollbackCount'], r['ReplayedFrames'], r['MaxRollbackLength']), f'{base}: replay R{rd}')


def collect(folder, build, version, display, profile):
    cfg = read(folder/'load.json')
    require(cfg['sameAssemblies'] and cfg['assemblies'] == build and not cfg['witness'] and
            (cfg['profile'], cfg['display'], cfg['delay'], cfg['matches'], cfg['transport']) ==
            (profile, display, 2, 3, 'Redundant') and not cfg['relayExit'] and
            not any(cfg.get(k) for k in ('observer', 'keyProbe', 'recordEnet', 'recordOrdered',
                                         'jitDump', 'backgroundJitter', 'deferStats')), f'{folder}: settings')
    if profile == 'jitter':
        require(cfg['relayExits'] == [0], f'{folder}: missing relay')
        check_network(read(folder/'shaper.json'), profile)
    else:
        require(profile == 'clean' and cfg['relayExits'] == [] and not (folder/'shaper.json').exists(),
                f'{folder}: unexpected relay')
    raw, expected, _, _ = frames(folder, ROUNDS, 3)
    result = []
    for seat, role in enumerate(('host', 'join')):
        base = folder/f'p{seat+1}'
        report = read(base/'report.json')
        log = (folder/f'{role}.txt').read_text().splitlines()
        require(not any((base/name).exists() for name in ('wire.csv', 'ticks.csv', 'advances.csv', 'commits.csv'))
                and not any(report[k] for k in ('witness', 'trace', 'debugBuild', 'screenshots')) and
                (report.get('wireVersion', 2), report['snapshotProtocol'], report['Seat'], report['Delay'],
                 report['Window'], report['matches'], report['transport'], report['confirmed'], report['events']) ==
                (version, 2, seat, 2, 8, 3, 'Redundant', COUNT, 342), f'{base}: room')
        require(len(report['rounds']) == len(ROUNDS), f'{base}: round count')
        for rd, r in enumerate(report['rounds'], 1):
            require((r['match'], r['round'], r['events'], r['reason'], r['hash'], r['P1Wins'], r['P2Wins']) ==
                    ((rd+1)//2, rd, 57, 'Knockout', expected[rd, 1149], 1+(rd-1)%2, 0) and
                    r['verified'] == 1150 and (version == 2 or r['reliable'] == 1150), f'{base}: seal R{rd}')
        p = report['profile']
        u = p['updateMs']
        require(p['hashMs']['count'] == p['confirmedViewMs']['count'] == COUNT and not p['witnessMs']['count']
                and (p['renderMs']['count'] > 0) == (display == 'x11') and
                u['count'] >= COUNT//6 and 0 <= u['overBudget'] <= u['count'] and
                0 < u['p95'] <= u['p99'] <= u['max'], f'{base}: samples')
        replays(base, report)
        prefix = '[LAN] complete '
        require(any(line.startswith('Godot Engine v4.7.2.stable.mono.official.') for line in log) and
                any(line.startswith(f'[LAN] bound seat={seat} address=127.0.0.1 ') for line in log) and
                [json.loads(line[len(prefix):]) for line in log if line.startswith(prefix)] == [report],
                f'{base}: process report')
        # Total update wall time divided by the same 6900 confirmed frames.
        # Includes updates without advances. This is not a single-step timer.
        measures = dict(updates=u['count'], over=u['overBudget'], rate=100*u['overBudget']/u['count'],
                        p95=u['p95'], p99=u['p99'], peak=u['max'], wait=p['totalWaitMs'],
                        framesPerUpdate=COUNT/u['count'], msPerFrame=u['mean']*u['count']/COUNT,
                        hashes99=p['hashMs']['p99'], replayed=p['replayMs']['count'],
                        view99=p['confirmedViewMs']['p99'], render99=p['renderMs']['p99'],
                        seconds=report['elapsed'], sent=report['Sent'], tx=report['txBytesSec'],
                        allocation=p['allocatedMiB'], pause=p['gcPauseMs'])
        require(all(math.isfinite(x) and x >= 0 for x in measures.values()), f'{base}: invalid sample')
        result.append(measures)
    return raw, result


def comparison(display, profile, pairs):
    by_version = []
    for i in (0, 1):
        seats = [seat for pair in pairs for seat in pair[i]]
        total = Counter()
        for row in seats:
            total.update(row)
        by_version.append(dict(medians={k: median(r[k] for r in seats) for k in seats[0]},
                               over=total['over'], updates=total['updates'], peak=max(s['peak'] for s in seats),
                               rate=100*total['over']/total['updates'], wait=total['wait']))
    differences = [{key: b[key]-a[key] for key in a} for left, right in pairs
                   for a, b in zip(left, right, strict=True)]
    return dict(display=display, profile=profile, runsPerVersion=len(pairs), seatPairs=len(differences),
                baseline=by_version[0], candidate=by_version[1],
                medianDiff={k: median(row[k] for row in differences) for k in differences[0]},
                **{key+'Lower': sum(d[key] < 0 for d in differences)
                   for key in ('p99', 'wait', 'msPerFrame', 'framesPerUpdate', 'hashes99')},
                roomsLower=sum(sum(s['p99'] for s in b) < sum(s['p99'] for s in a) for a, b in pairs))


def campaign(root, old, current, *, initial=False):
    builds = assemblies(old), assemblies(current)
    require(builds[0] != builds[1], 'Expected different builds')
    conditions = [('AB', 'x11', 'jitter')] if initial else [
        ('AB', 'headless', 'clean'), ('CD', 'headless', 'jitter'),
        ('EF', 'x11', 'clean'), ('GH', 'x11', 'jitter')]
    seen = set()
    reference = None
    summaries = []
    for labels, display, profile in conditions:
        pairs = []
        for i in range(1, 5 if initial else 9):
            pair = []
            for v, label in enumerate(labels):
                folder = root/f'{i}-{label}'
                raw, pair_rows = collect(folder, builds[v], 2+v, display, profile)
                if reference is None:
                    reference = raw
                require(raw == reference, f'{folder}: changed frame bytes')
                fingerprint = tuple(sha256((folder/s/'report.json').read_bytes()).digest() for s in ('p1', 'p2'))
                require(fingerprint not in seen, f'{folder}: duplicate reports')
                seen.add(fingerprint)
                pair.append(pair_rows)
            pairs.append(pair)
        summaries.append(comparison(display, profile, pairs))
    return dict(pairs=len(seen), matches=3*len(seen), framesPerSeat=COUNT*len(seen),
                eventsPerSeat=342*len(seen), sha256=sha256(reference).hexdigest(), comparisons=summaries)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('runs', type=Path)
    parser.add_argument('baseline', type=Path)
    parser.add_argument('candidate', type=Path)
    parser.add_argument('--initial', action='store_true', help='Only check the four X11 jitter A/B pairs')
    args = parser.parse_args()
    print(json.dumps(campaign(args.runs, args.baseline, args.candidate, initial=args.initial), indent=2))
