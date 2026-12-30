"""Audit round starts and verification stalls on one Windows QPC clock, after the L4 audit."""
import argparse
import csv
from itertools import groupby
from pathlib import Path

from rollback_l3_summary import require, rows, stats


def messages(base):
    stream = {}
    for row in rows(base / 'wire.csv'):
        op = row['op']
        if op not in ('Open', 'Hash', 'InputBundle'):
            continue
        rd = int(row['round'])
        stamp = int(row['qpc'])
        part = stream.setdefault(rd, {'tx': {}, 'rx': {}, 'open': {}})
        direction = row['dir']
        if op == 'Open':
            require(direction not in part['open'], f'Duplicate Open {base} R{rd}')
            part['open'][direction] = stamp
        elif op == 'Hash':
            frame = int(row['frame'])
            require(frame == len(part[direction]), f'Hash order {base} R{rd} F{frame}')
            part[direction][frame] = (stamp, row['value'])
        elif direction == 'tx':
            part.setdefault('firstInput', stamp)
    return stream


def windows(ticks, hz):
    # Entry periods include the last poll, even when that poll immediately unblocks.
    # End-of-poll spans approximate the interval seen by TrackWait only when both
    # endpoints are observed. They are not added to the per-update CPU durations.
    def key(row):
        return row['blocked'], int(row['entryNext'])

    result = {}
    for reason in ('inputs', 'hashes', 'predictionEnd'):
        groups = []
        for (cause, frame), block in groupby(ticks, key):
            if cause == reason:
                part = list(block)
                groups.append((sum(float(t['periodMs']) for t in part), frame, part))
        result[reason + 'Groups'] = len(groups)
        fields = ('EntryMs', 'Next', 'EntryConfirmed', 'EntryVerified', 'ExitVerified', 'PollEndSpanMs')
        for field in fields:
            result[reason + field] = ''
        if not groups:
            continue
        total, frame, part = max(groups, key=lambda item: item[0])
        first, last = part[0], part[-1]
        span = ((int(last['qpc']) - int(first['qpc'])) * 1000 / hz
                + float(last['pollApplyMs']) - float(first['pollApplyMs']))
        values = (round(total, 4), frame, first['entryConfirmed'], first['entryVerified'],
                  last['verified'], round(span, 4) if last['unblocked'] == '1' else '')
        for field, value in zip(fields, values):
            result[reason + field] = value
    return result


def analyze(folder):
    peers = {seat: messages(folder / seat) for seat in ('p1', 'p2')}
    require(peers['p1'] and peers['p1'].keys() == peers['p2'].keys(), f'Round mismatch {folder}')
    hz = None
    for seat, other in (('p1', 'p2'), ('p2', 'p1')):
        seen = set()
        for rd, group in groupby(rows(folder / seat / 'ticks.csv'), lambda t: int(t['round'])):
            require(rd not in seen, f'Repeated round {folder} R{rd}')
            seen.add(rd)
            ticks = list(group)
            hz = hz or int(ticks[0]['qpcHz'])
            require(hz > 0 and all(int(t['qpcHz']) == hz for t in ticks), 'QPC frequency mismatch')
            local, peer = peers[seat][rd], peers[other][rd]
            rx, tx = local['rx'], peer['tx']
            require(rx and rx.keys() == tx.keys() == local['tx'].keys(), f'Hash coverage {folder} R{rd}')
            lag = {}
            for frame, (at, value) in rx.items():
                sent, expected = tx[frame]
                require(value == expected == local['tx'][frame][1] and at >= sent,
                        f'Hash mismatch or noncausal QPC {folder} R{rd} F{frame}')
                lag[frame] = (at - sent) * 1000 / hz
            peak = max(lag, key=lag.get)
            ms = stats(lag.values())
            opened = local['open']['rx']
            first = local['firstInput']
            require(first >= opened >= peer['open']['tx'], 'Noncausal round start')
            yield dict(run=folder.name, receiver=seat, round=rd, hashes=len(rx),
                       openTransitMs=round((opened-peer['open']['tx'])*1000/hz, 4),
                       openRxMinusPeerMs=round((opened-peer['open']['rx'])*1000/hz, 4),
                       openToFirstTxMs=round((first-opened)*1000/hz, 4),
                       firstTxMinusPeerMs=round((first-peer['firstInput'])*1000/hz, 4),
                       hashP50Ms=ms['p50'], hashP95Ms=ms['p95'], hashP99Ms=ms['p99'],
                       hashMaxMs=ms['max'], hashMaxFrame=peak, **windows(ticks, hz))
        require(seen == peers[seat].keys(), f'Missing rounds {folder} {seat}')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('pairs', nargs='+', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    require(len({p.name for p in args.pairs}) == len(args.pairs), 'Repeated run name')
    table = [row for p in args.pairs for row in analyze(p)]
    with args.out.open('x', encoding='utf-8', newline='') as output:
        writer = csv.DictWriter(output, fieldnames=list(table[0]), lineterminator='\n')
        writer.writeheader()
        writer.writerows(table)
    print(len(table), 'round/seat records,', sum(r['hashes'] for r in table), 'received hashes')
