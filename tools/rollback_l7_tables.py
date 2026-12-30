"""Combine audited L7 runs, QPC traces and callback spans into two CSV tables."""
import argparse
import csv
import json
from pathlib import Path

from rollback_l3_summary import require
from rollback_l4_summary import L7

COUNTS = ('terminals', 'edges', 'unmatched', 'corrected', 'predictedKo', 'revokedKo',
          'RepairFirst', 'CopyFirst', 'wireHashesTx', 'wireHashesRx')
PEER = ('rttMeanMs', 'rttP95Ms', 'rttMaxMs', 'txBytesSec', 'rxBytesSec', 'peakMiB', 'cpuCorePercent')
WAIT = ('count', 'mean', 'p95', 'p99', 'max')
TIMINGS = ('updateMs', 'renderMs', 'postMs', 'terminalUpdateMs', 'terminalPostMs', 'confirmMs',
           'hashMs', 'batchMs', 'sceneMs', 'sampleToPostDrawMs', 'sampleToConfirmMs', 'inputWindowEntryMs')
CLOCKS = ('entryPeriodMs', 'postToNextEntryMs', 'firstTxToFirstDecodeMs', 'postGapOverlapMs', 'updateThreadCpuMs')


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def join(runs, records):
    by_name = {r['name']: r for r in records}
    require(len(records) == len(runs) and runs.keys() == by_name.keys(), 'Unmatched or repeated run')
    return by_name


def tables(folder):
    runs = read(folder / 'strict.json')['runs']
    clocks = join(runs, read(folder / 'clocks.json'))
    spans = join(runs, read(folder / 'spans.json'))
    expected = {(d, n, 1) for d in (0, 2, 4) for n in ('clean', 'loss', 'jitter')} | {(2, 'jitter', 10)}
    require(len(runs) == len(expected) and
            {(r['delay'], r['network'], r['matches']) for r in runs.values()} == expected, 'Incomplete matrix')
    summary = [['run', 'framesPerSeat', 'eventsPerSeat', *COUNTS, 'waitMs', 'preN', 'preMean', 'preP95',
                'pairN', 'pairMean', 'pairP95', *(f'{seat}_{key}' for seat in ('p1', 'p2') for key in PEER),
                *(f'{seat}_trackWait_{key}' for seat in ('p1', 'p2') for key in WAIT)]]
    metrics = [['run', 'metric', 'n', 'p50Ms', 'p95Ms', 'p99Ms', 'maxMs', 'over60HzBudget']]
    for name, run in runs.items():
        data = run['stats']
        frames = run['framesPerSeat']
        sp = spans[name]
        require(run['idle'] and run['reference'] == L7 and
                not any(data[k] for k in ('postMissing', 'renderMissing', 'feedbackPostMissing',
                                          'terminalPostMissing')), f'{name}: rejected or incomplete')
        require(data['wireHashesTx'] == data['wireHashesRx'] == 2 * frames and
                all(sp['seats'][seat]['commits'] == frames for seat in ('p1', 'p2')), f'{name}: coverage')
        summary.append([name, frames, run['eventsPerSeat'], *(data.get(k, 0) for k in COUNTS),
                        round(data['waitMs'], 3),
                        *(run['load'][phase][k] for phase in ('pre', 'pair') for k in ('n', 'mean', 'p95')),
                        *(round(run['seats'][seat][k], 3) for seat in ('p1', 'p2') for k in PEER),
                        *(round(run['seats'][seat]['wait'][k], 4) for seat in ('p1', 'p2') for k in WAIT)])
        for source, keys in ((data, TIMINGS), (clocks[name]['stats'], CLOCKS), (sp['metrics'], sp['metrics'])):
            for key in keys:
                values = source.get(key, {})
                if values.get('n'):
                    metrics.append([name, key, values['n'],
                                    *(round(values[k], 5) for k in ('p50', 'p95', 'p99', 'max')),
                                    values.get('over', '')])
    return summary, metrics


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder', type=Path, help='contains strict.json, clocks.json and spans.json')
    parser.add_argument('--out', type=Path, required=True, help='new folder for RUNS.csv and SAMPLES.csv')
    args = parser.parse_args()
    result = tables(args.folder)
    args.out.mkdir()
    for filename, table in zip(('RUNS.csv', 'SAMPLES.csv'), result):
        with (args.out / filename).open('x', encoding='utf-8', newline='') as stream:
            csv.writer(stream, lineterminator='\n').writerows(table)
        print(filename, len(table) - 1)
