"""Audit trace-only timing spans. QPC joins apply only to two processes on one Windows host."""
import argparse
import json
from collections import defaultdict
from pathlib import Path
from statistics import median

from rollback_l3_summary import rows, require, stats
from rollback_l4_summary import gate


def indexed(path, field):
    data = {}
    for row in rows(path):
        key = int(row['round']), int(row[field])
        require(key not in data, f'Duplicate {key} in {path}')
        data[key] = {k: int(v) for k, v in row.items()}
    return data


def analyze(pair):
    metrics = defaultdict(list)
    worst = {}
    seats = {}
    hz = int(next(rows(pair / 'p1/ticks.csv'))['qpcHz'])
    scale = 1000 / hz

    def add(name, ms, context):
        require(ms >= 0, f'Clock error {name} {ms} {context}')
        metrics[name].append(ms)
        if name not in worst or worst[name]['ms'] < ms:
            worst[name] = dict(ms=ms, **context)

    for seat in ('p1', 'p2'):
        root = pair / seat
        report = json.loads((root / 'report.json').read_text(encoding='utf-8-sig'))
        delay = report['Delay']
        advances = indexed(root / 'advances.csv', 'sample')
        commits = indexed(root / 'commits.csv', 'frame')
        expected = [(int(r['round']), int(r['frame'])) for r in rows(root / 'frames.csv')]
        require(list(commits) == expected, 'Missing or reordered confirmed callback')
        submitted, offsets = {}, []
        for r in rows(root / 'wire.csv'):
            qpc = int(r['qpc'])
            offsets.append(int(r['localUs']) / 1000 - qpc * scale)
            if r['dir'] == 'tx' and r['op'] == 'InputBundle':
                submitted.setdefault((int(r['round']), int(r['frame'])), qpc)
        shift = median(offsets)
        require(len(advances) == len(submitted), 'Sample to submit count mismatch')
        for (rd, frame), a in advances.items():
            key = rd, frame + delay
            ctx = dict(seat=seat, round=rd, sample=frame, target=key[1])
            add('prepareMs', (a['begin'] - a['prepare']) * scale, ctx)
            add('advanceInclusiveMs', (a['end'] - a['begin']) * scale, ctx)
            add('prepareToSubmitMs', (submitted[key] - a['prepare']) * scale, ctx)
            if key in commits:
                # A local D0 commit can precede submission in the very same TryAdvance.
                add('prepareToCommitMs', (commits[key]['end'] - a['prepare']) * scale, ctx)
        for edge in rows(root / 'feedback.csv'):
            rd, sample, target = [int(edge[k]) for k in ('round', 'sample', 'target')]
            name = edge['source']
            ctx = dict(seat=seat, round=rd, sample=sample, target=target, kind=edge['kind'])
            key = rd, target
            tx = submitted[key] * scale + shift
            at = float(edge['sampleMs'])
            add(name + '.sampleToSubmitMs', tx - at, ctx)
            for field in ('eventToSampleMs', 'eventToPostDrawMs', 'sampleToDrawMs',
                          'sampleToPostDrawMs', 'sampleToConfirmMs'):
                if edge[field]:
                    add(name + '.' + field, float(edge[field]), ctx)
            if edge['eventMs']:
                add(name + '.eventToSubmitMs', tx - float(edge['eventMs']), ctx)
                if edge['sampleToConfirmMs']:
                    add(name + '.eventToConfirmMs', float(edge['sampleToConfirmMs']) +
                        float(edge['eventToSampleMs']), ctx)
        prev = 0
        growth = None
        for (rd, frame), c in commits.items():
            ctx = dict(seat=seat, round=rd, frame=frame, position=c['position'])
            require(c['position'] >= prev, 'Log position moved backwards')
            for name, start, end in [('view', 'enter', 'record'), ('record', 'record', 'recorded'),
                                     ('effects', 'recorded', 'send'), ('hashSubmit', 'send', 'end'),
                                     ('callback', 'enter', 'end')]:
                add(name + 'Ms', (c[end] - c[start]) * scale, ctx)
            elapsed = (c['recorded'] - c['record']) * scale
            if not prev and c['position']:
                growth = dict(ms=elapsed, **ctx)
                add('firstGrowthMs', elapsed, ctx)
            add('growthMs' if c['position'] > prev else 'bufferedMs', elapsed, ctx)
            prev = c['position']
        seats[seat] = dict(firstGrowth=growth, advances=len(advances), commits=len(commits),
                           offsetMs=shift, residualMs=stats(abs(x-shift) for x in offsets))
    return dict(name=pair.name, load=gate(pair), seats=seats, worst=worst,
                metrics={k: stats(v, True) for k, v in metrics.items()})


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('pairs', nargs='+', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    results = [analyze(pair) for pair in args.pairs]
    with args.out.open('x', encoding='utf-8') as stream:
        json.dump(results, stream, indent=2, allow_nan=False)
