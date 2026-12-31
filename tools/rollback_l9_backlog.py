"""Verify a real 256-event disconnect and a complete recovery on the same Core.
Both runs must hold the two reliable R1 F2 originals for 5500 ms on loopback.
"""
import argparse
from bisect import bisect_right
from collections import Counter
import json
from pathlib import Path

from rollback_l3_summary import require, rows
from rollback_l4_summary import read
from rollback_l8_audit import SEATS, audit
from rollback_l9_checks import no_seal


def build(folder):
    load, shape = (read(folder/f) for f in ('load.json', 'shaper.json'))
    require(load['sameAssemblies'] and load['relayExit'] == 0 and load['profile'] == 'hold' and
            load['delay'] == 2 and load['transport'] == 'Redundant' and load['matches'] == 1 and
            load['display'] == 'headless' and load['witness'] and not load['backgroundJitter'] and
            not load['observer'] and not load['jitDump'] and not load['keyProbe'], 'Unexpected backlog settings')
    require(shape['done'] and shape['ackObserved'] and shape['profile'] == 'hash-hold' and
            (shape['round'], shape['frame'], shape['holdMs'], shape['delayMs']) == (1, 2, 5500, 0) and
            set(shape['targets']) == {'1', '2'} and not shape.get('partialReply') and not shape.get('requestsAfter')
            and all(t['version'] == 3 and not t.get('copiesDropped') and t['ackS'] >= t['firstS'] + 5.5
                    for t in shape['targets'].values()), 'Expected a symmetric R1 F2 hold with both ACKs')
    return load['assemblies']


def stopped(folder, raw):
    no_seal(folder)
    result = {}
    for seat, log in zip(SEATS, ('host.txt', 'join.txt')):
        base = folder/seat
        text = (folder/log).read_text()
        prefix = (base/'frames.csv').read_bytes()
        require(len(prefix.splitlines()) == 259 and raw.startswith(prefix), f'{seat}: wrong prefix through F257')
        if '[LAN] stopped Packet budget exceeded.' not in text:
            require('[LAN] stopped Peer disconnected.' in text, f'{seat}: unexpected exit')
            continue
        last = list(rows(base/'ticks.csv'))[-1]
        require([int(last[k]) for k in ('round', 'next', 'confirmed', 'verified', 'waitMask', 'qpcHz')] ==
                [1, 258, 257, 129, 2, 10**9], f'{seat}: expected the full receipt guard')
        # The aborted poll never wrote its tick. Count all events following
        # the last completed update, including any unsequenced messages.
        end = int(last['qpc']) + round(float(last['updateMs'])*1e6)
        failed = [r for r in rows(base/'wire.csv') if int(r['qpc']) > end]
        counts = Counter(r['op'] for r in failed)
        require(len(failed) == 256 and all(r['dir'] == 'rx' and r['round'] == '1' for r in failed) and
                counts['Hash'] >= 64 and counts['Input'] >= 64 and
                [int(r['frame']) for r in failed if r['op'] == 'Hash'] == list(range(130, 130+counts['Hash'])),
                f'{seat}: incomplete failure burst')
        result[seat] = counts
    require(result, 'Control did not reproduce a packet-budget stop')
    return result


def drained(base, s):
    target = s['targetFromOriginalTx']
    require(target['recoveredBeforeTarget'] == 128 and s['reconciliationYields'] >= 2 and
            any(w['round'] == 1 and w['next'] == 258 and w['verified'] == 129 and w['mask'] == 2
                for w in s['waits']), f'{base}: did not fill the receipt ledger')
    ticks = [t for t in rows(base/'ticks.csv') if t['round'] == '1']
    starts = [int(t['qpc']) for t in ticks]
    per_poll, arrivals, hashes, repairs = Counter(), Counter(), [], []
    for row in rows(base/'wire.csv'):
        if row['dir'] != 'rx' or row['round'] != '1':
            continue
        op, f, at = row['op'], int(row['frame']), int(row['qpc'])
        i = bisect_right(starts, at) - 1
        arrivals[i] += 1
        if op == 'Input' and 130 <= f <= 257:
            repairs.append(f)
        if op != 'Hash' or not 2 <= f <= 257:
            continue
        hashes.append(f)
        require(i >= 0 and at <= starts[i] + round(float(ticks[i]['updateMs'])*1e6) + 100,
                f'{base}: receipt outside update')
        per_poll[i] += 1
    require(hashes == list(range(2, 258)), f'{base}: missing original')
    require(repairs == list(range(130, 258)), f'{base}: missing reliable repairs')
    chunks = list(per_poll.values())
    require(max(chunks) == 64 and sum(chunks) == 256 and chunks.count(64) <= s['reconciliationYields'],
            f'{base}: invalid matching slices')
    indices = list(per_poll)
    require(all(arrivals[i] < 256 for i in indices), f'{base}: poll reached hard ceiling')
    return dict(originalsPerPoll=chunks, arrivals=[arrivals[i] for i in indices],
                repairs=len(repairs), yields=s['reconciliationYields'],
                pollApplyMs=[float(ticks[i]['pollApplyMs']) for i in indices],
                updateMs=[float(ticks[i]['updateMs']) for i in indices],
                entrySpanMs=(starts[indices[-1]]-starts[indices[0]])/1e6)


def compare(before, after):
    a, b = build(before), build(after)
    require(a['NewKOF.BattleCore.dll'] == b['NewKOF.BattleCore.dll'] and a['NewKOF.dll'] != b['NewKOF.dll'],
            'Expected an adapter-only comparison')
    raw, verified = audit(after)
    return dict(before=stopped(before, raw),
                after={s: drained(after/s, verified['seats'][s]) for s in SEATS},
                framesPerSeat=verified['framesPerSeat'], sha256=verified['sha256'])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('before', type=Path)
    parser.add_argument('after', type=Path)
    args = parser.parse_args()
    print(json.dumps(compare(args.before, args.after), indent=2))
