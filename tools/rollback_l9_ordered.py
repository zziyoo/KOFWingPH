"""Observe reliable Hash, Input, Open and Seal retries on an unmodified L7 jitter schedule.

This is a same-clock Linux loopback diagnostic. Decode only the game's own
fixed-size messages, after capture. Align each reliable number with the full
channel-0 submit order, including the controls omitted from the capture.
"""
import csv
import json
from collections import Counter, defaultdict
from math import ceil

from rollback_l3_summary import require, rows
from rollback_l4_summary import read
from rollback_l8_relay import RETRY_TARGETS, commands

# (matches, round, frame, hold ms) -> receiver. The jitter relay records
# channel 0 AFTER the hold relay, including the reverse R2 F328 fixture.
HOLDS = {(3, 4, 722, 2625): '2', (3, 5, 2, 2225): '2', (10, 5, 2, 2225): '2',
         (3, 2, 328, 3175): '1', (10, 2, 328, 3175): '1'}


def write(capture, folder, checkpoints, stop_checks):
    totals = [0, 0]
    barriers = []
    with (folder/'ordered.csv').open('x', newline='', encoding='ascii') as stream:
        writer = csv.writer(stream, lineterminator='\n')
        writer.writerow(('sender', 'seq', 'arrivalNs', 'sentNs', 'sequence', 'version', 'op', 'round', 'frame', 'value'))
        for key, (ns, data) in capture.incoming.items():
            side, seq = key
            for cmd in commands(data)[1]:
                if len(cmd) < 10 or cmd[:2] != b'\x86\x00' or cmd[6:8] != b'NK':
                    continue
                if cmd[9] in (4, 7):
                    require(len(cmd) == 43, 'Unexpected barrier length')
                    barriers.append(dict(sender=2-side, seq=seq, arrivalNs=ns, sentNs=capture.sent.get(key),
                                         sequence=int.from_bytes(cmd[2:4], 'big'), version=cmd[8],
                                         op='Open' if cmd[9] == 4 else 'Seal', round=cmd[10], digest=cmd[11:].hex()))
                    continue
                if cmd[9] not in (5, 6):
                    continue
                require(len(cmd) == (17 if cmd[9] == 5 else 23), 'Unexpected ordered command length')
                totals[1-side] += 1
                writer.writerow((2-side, seq, ns, capture.sent.get(key), int.from_bytes(cmd[2:4], 'big'),
                                 cmd[8], 'Input' if cmd[9] == 5 else 'Hash', cmd[10],
                                 int.from_bytes(cmd[11:15], 'little'), f'{int.from_bytes(cmd[15:], "little"):016X}'))
    incoming = [stamp for stamp, _ in capture.incoming.values()]
    outgoing = sorted(capture.sent.values())
    def gaps(times):
        return [(a, b) for a, b in zip(times, times[1:]) if b-a >= 100_000_000]
    (folder/'ordered.json').write_text(json.dumps(dict(datagrams=len(capture.incoming), attempts=totals, barriers=barriers,
        checkpoints=checkpoints, stopChecks=stop_checks, ingressGaps=gaps(incoming), egressGaps=gaps(outgoing))))


def check_retry(target, attempts, sequence, losses):
    events = target['attempts']
    require(len(events) == len(attempts)+losses and target['sequence'] == sequence and
            [e['action'] for e in events] == ['drop']*losses + ['pass']*len(attempts) and
            events[0]['arrivalS'] == target['firstS'] < events[losses]['arrivalS'] == target['passS'] <= target['ackS'] and
            all(a['datagram'] < b['datagram'] and a['arrivalS'] <= b['arrivalS']
                for a, b in zip(events, events[1:])) and
            all(e['arrivalS'] <= stamp/1e9 for e, (stamp, _, _) in zip(events[losses:], attempts)),
            'Expected configured losses followed only by real retries')
    return [round(1000*(e['arrivalS']-target['firstS']), 4) for e in events[:losses]]


def align_release(target, attempts, hold_ms):
    """Match the first relay's release and retries even if the next relay drops every one."""
    events = target['attempts']
    reason = 'Inconsistent held attempt or jitter path'
    require(events and attempts, reason)
    # The first relay retains only the latest attempt before the deadline.
    # Every later attempt must pass to the independent jitter schedule.
    offset = len(events) - len(attempts)
    require(offset >= 0 and [e['action'] for e in events] ==
            ['drop']*offset + ['release'] + ['pass']*(len(attempts)-1) and
            all(a['datagram'] < b['datagram'] and a['arrivalS'] <= b['arrivalS']
                for a, b in zip(events, events[1:])), reason)
    first = target['firstS']
    due = first + hold_ms/1000
    held = events[offset]
    arrival, forwarded, _ = attempts[0]
    later = events[offset+1:]
    require(events[0]['arrivalS'] == first and held['arrivalS'] < due == held['dueS'] <= held['releaseS'] and
            held['releaseS'] <= arrival/1e9 and all(n == target['sequence'] for _, _, n in attempts) and
            target.get('passS') == (later[0]['arrivalS'] if later else None) and
            all(due <= e['arrivalS'] <= stamp/1e9 for e, (stamp, _, _) in zip(later, attempts[1:])), reason)

    def elapsed(t):
        return round((t-first)*1000, 4)

    return dict(suppressed=offset, releaseMs=elapsed(held['releaseS']), atJitterMs=elapsed(arrival/1e9),
                forwardedMs=elapsed(forwarded/1e9) if forwarded else None,
                extraAttempts=len(later))


def check_hold(target, attempts, hold_ms, first_due_ns):
    """Successful controls require both a surviving attempt and a plausible ACK."""
    result = align_release(target, attempts, hold_ms)
    # Even the earliest surviving attempt has a scheduled delay, and
    # the reverse ACK has to pass the same jitter relay (at least 9 ms).
    # sentNs is sampled after sendto, so it cannot be used as a lower bound.
    passed = [(a, s) for a, s, _ in attempts if s]
    require(passed and min(a for a, _ in passed) + 9_000_000 <= first_due_ns <= min(s for _, s in passed) and
            (first_due_ns + 9_000_000)/1e9 <= target.get('ackS', 0), 'Inconsistent held attempt or jitter path')
    result['firstAckMs'] = round((target['ackS']-target['firstS'])*1000, 4)
    return result


def reliable_numbers(messages, operations=('Input', 'Hash')):
    """Number first submissions, never raw retry arrival order."""
    index = 0
    for key in messages:
        if key[0] in ('InputBundle', 'HashRequest', 'HashCopy'):
            continue
        index += 1
        if key[0] in operations:
            yield key, index, index % 65536


def jitter_due(sender, seq, stamp, sent, summary):
    """Original jitter route. A duplicate is scheduled 95 ms after the first send."""
    require(sender in (1, 2) and 0 < seq <= summary['toGuest' if sender == 1 else 'toHost']['received'],
            'Invalid reliable route')
    index = seq + 13*(2-sender)
    drop = seq > 30 and (index % 47 == 0 or 500 <= index % 1250 < 507)
    due = stamp + (9 + index*37 % 68)*10**6
    require((not sent if drop else sent and sent >= due), 'Inconsistent datagram drop or jitter')
    return due


def inspect_barriers(rows, summary, version, wires):
    """Separate retry time before the countdown from delivery of the first delayed input."""
    records = defaultdict(list)
    digests, last = {}, {}
    for row in rows:
        src, seq, arrived, sent = (row[k] for k in ('sender', 'seq', 'arrivalNs', 'sentNs'))
        op, rd, digest = row['op'], row['round'], row['digest']
        require(row['version'] == version and op in ('Open', 'Seal') and
                len(digest) == 64 and len(bytes.fromhex(digest)) == 32 and
                digest == digests.setdefault((op, rd), digest), 'Inconsistent barrier digest or type')
        due = jitter_due(src, seq, arrived, sent, summary)
        prev = last.get(src, (0, 0, None))
        current = last[src] = (seq, arrived, sent)
        key = (src, op, rd)
        attempts = records[key]
        require((current == prev or prev[0] < seq and prev[1] <= arrived) and
                (not attempts or attempts[-1]['seq'] < seq), 'Repeated or reordered barrier attempt')
        attempts.append(dict(row, dueNs=due))

    report = {}
    for i, receiver in enumerate(('p2', 'p1'), 1):
        tx, rx = wires['p'+str(i)][0]['tx'], wires[receiver][0]['rx']
        result = report[receiver] = []
        for key, _, number in reliable_numbers(tx, ('Open', 'Seal')):
            op, rd, _, _ = key
            attempts = records.pop((i, op, rd), [])
            passed = [a for a in attempts if a['sentNs']]
            # sentNs is sampled after sendto and can be later than peer decode.
            require(key in rx and passed and tx[key] <= attempts[0]['arrivalNs'] and
                    min(a['dueNs'] for a in passed) <= rx[key] and
                    all(a['sequence'] == number for a in attempts), 'Invalid barrier time or sequence')
            def elapsed(stamp):
                return round((stamp - tx[key])/1e6, 4)
            result.append(dict(op=op, round=rd, sequence=number, decodedMs=elapsed(rx[key]),
                               lostBeforePass=attempts.index(passed[0]),
                               attemptsMs=[elapsed(a['arrivalNs']) for a in attempts],
                               forwardedMs=[elapsed(a['sentNs']) if a['sentNs'] else None for a in attempts]))
    require(not records, 'Unexpected barrier')
    return report


def inspect(folder, result, wires, hz):
    load = result['load']
    retry = load['profile'] == 'retry'
    hold = load['profile'] == 'hold'
    paired = retry or hold
    require(hz == 10**9 and load['profile'] in ('retry', 'hold', 'jitter') and
            paired == load['backgroundJitter'] and load['transport'] == 'Redundant' and
            not load['recordEnet'] and result['matches'] <= 50, 'Invalid ordered observation settings')
    path = folder/'background' if paired else folder
    summary = read(path/'shaper.json')
    intervention = read(folder/'shaper.json') if paired else None
    destination = '2'
    if hold:
        fixture = (result['matches'], intervention['round'], intervention['frame'], intervention['holdMs'])
        destination = HOLDS.get(fixture)
        require(destination and set(intervention['targets']) == {destination} and result['delay'] == 2 and
                not intervention['delayMs'] and intervention.get('requestsAfter') is None and
                not intervention.get('partialReply'), 'Wrong observed hold fixture')
        held_sender = 3 - int(destination)
        held_key = 'Hash', intervention['round'], intervention['frame']
    if retry:
        # The first instrumented pilot always removed three attempts.
        forced_losses = load.get('retryLosses', 3)
        fixture = RETRY_TARGETS.get((intervention['round'], intervention['frame']))
        require(fixture and fixture[0] == result['matches'] and set(intervention['targets']) == {fixture[1]} and
                result['delay'] == 2 and
                forced_losses in (3, 4) and forced_losses == intervention.get('retryLosses', 3) and
                not intervention['holdMs'] and not intervention['delayMs'],
                'Wrong retry fixture')
        destination = fixture[1]
    records = [defaultdict(list), defaultdict(list)]
    previous = [(0, 0, 0), (0, 0, 0)]
    forwarded = []
    held_due = []
    for row in rows(path/'ordered.csv'):
        sender, seq = int(row['sender']), int(row['seq'])
        stamp, sent = int(row['arrivalNs']), int(row['sentNs'] or 0)
        number = int(row['sequence'])
        due = jitter_due(sender, seq, stamp, sent, summary)
        require(int(row['version']) == result['wireVersion'] and 0 <= number <= 65535,
                'Invalid reliable sequence or route')
        last = previous[sender-1]
        require((last[0] < seq and last[1] <= stamp) or last == (seq, stamp, sent),
                'Incorrect datagram order or aggregate')
        previous[sender-1] = seq, stamp, sent
        if sent and last[0] != seq:
            forwarded.append((int(row['round']), stamp, due, sent))
        key = row['op'], int(row['round']), int(row['frame']), int(row['value'], 16)
        if hold and sent and sender == held_sender and key[:3] == held_key:
            held_due.append(due)
        records[sender-1][key].append((stamp, sent, number))
    meta = read(path/'ordered.json')
    require(meta['datagrams'] == sum(summary[s]['received'] for s in ('toGuest', 'toHost')) and
            meta['attempts'] == [sum(map(len, d.values())) for d in records], 'Missing ordered attempts')

    deferred = load.get('deferStats', False)
    stops = meta.get('stopChecks', [])
    require(deferred is summary.get('deferStats', False) and
            ((not paired and stops and not meta['checkpoints']) if deferred else meta['checkpoints']) and
            all(0 < a <= b for a, b in meta['checkpoints'] + stops) and
            (not stops or deferred or len(stops) == len(meta['checkpoints'])),
            'Missing relay accounting')
    # Keep stage loading, warmup and intermission out of relay gap counts.
    periods = {}
    for peer in ('p1', 'p2'):
        hashes = defaultdict(list)
        for (op, rd, _, _), at in wires[peer][0]['tx'].items():
            if op == 'Hash':
                hashes[rd].append(at)
        for rd, times in hashes.items():
            start, end = periods.get(rd, (times[0], times[-1]))
            periods[rd] = max(start, times[0]), min(end, times[-1])

    def longest(name):
        return max((b-a for a, b in meta[name] if any(start <= a <= b <= end for start, end in periods.values())),
                   default=0)/1e6

    by_receiver = dict(relay=dict(checkpoints=len(meta['checkpoints']), maxSaveMs=None if deferred else longest('checkpoints'),
                                  maxIngressOver100Ms=longest('ingressGaps'), maxEgressOver100Ms=longest('egressGaps')))
    if stops:
        # One observation per forwarded datagram with a reliable command,
        # ignoring the delayed duplicates. Keep startup and intermission out.
        excess = sorted((sent-due)/1e6 for rd, stamp, due, sent in forwarded
                        if periods[rd][0] <= stamp and sent <= periods[rd][1])
        require(excess and all(a[1] <= b[0] for a,b in zip(stops, stops[1:])), 'Incomplete relay timeline')
        by_receiver['relay'].update(stopChecks=len(stops), maxStopCheckMs=longest('stopChecks'),
                                    datagrams=len(excess), p99LateMs=excess[ceil(.99*len(excess))-1],
                                    maxLateMs=excess[-1], lateOverBudget=sum(t > 1000/60 for t in excess),
                                    lateOver100Ms=sum(t > 100 for t in excess))
    for i, receiver in enumerate(('p2', 'p1')):
        sender = 'p1' if i == 0 else 'p2'
        tx = {k: v for k, v in wires[sender][0]['tx'].items() if k[0] in ('Input', 'Hash')}
        rx = {k: v for k, v in wires[receiver][0]['rx'].items() if k[0] in ('Input', 'Hash')}
        attempts = records[i]
        require(tx.keys() == attempts.keys() and list(tx) == list(rx), 'Incomplete ordered observation')
        first, previous, wraps = {}, 0, []
        for k, index, sequence in reliable_numbers(wires[sender][0]['tx']):
            sent_at = tx[k]
            events = attempts[k]
            passed = [s for _, s, _ in events if s]
            require(all(n == sequence for _, _, n in events), f'Invalid reliable sequence #{index} for {k}')
            # sentNs is read just after sendto and can follow the peer's
            # timestamp. Use ingress for the causal check.
            require(passed and sent_at <= events[0][0] and
                    min(a for a, s, _ in events if s) <= rx[k] and
                    all(a[0] <= b[0] for a, b in zip(events, events[1:])),
                    f'Inconsistent retry order for {k}')
            if index // 65536 != previous // 65536:
                wraps.append(dict(previous=previous, index=index, sequence=sequence, op=k[0], round=k[1], frame=k[2]))
            previous, first[k] = index, min(passed)

        def describe(k):
            op, rd, frame, _ = k
            events = attempts[k]
            return dict(op=op, round=rd, frame=frame, sequence=events[0][2],
                        decodedMs=round((rx[k]-tx[k])/1e6, 4),
                        attemptsMs=[round((a-tx[k])/1e6, 4) for a, _, _ in events],
                        forwardedMs=[round((s-tx[k])/1e6, 4) if s else None for _, s, _ in events],
                        laterHashesSentFirst=sum(other == 'Hash' and r == rd and f > frame and at < first[k]
                                                for (other, r, f, _), at in first.items()))

        hashes = {k[1:3]: k for k in tx if k[0] == 'Hash'}
        guards = result['seats'][receiver]['hashGuards']
        peak = max(hashes.values(), key=lambda k: rx[k]-tx[k])
        require(describe(peak)['decodedMs'] == result['seats'][receiver]['reliablePeakMs'],
                'Reliable peak does not match endpoint trace')
        losses = Counter(next(j for j, (_, s, _) in enumerate(attempts[k]) if s) for k in hashes.values())
        seat = dict(observed=len(tx), hashes=len(hashes), lossesBeforeFirstSend=dict(sorted(losses.items())),
                    peak=describe(peak), guards=[describe(hashes[g['round'], g['entryVerified']+1]) for g in guards])
        if wraps:
            seat['wraps'] = wraps
        if paired and receiver == 'p'+destination:
            k = hashes[intervention['round'], intervention['frame']]
            seat['target'] = describe(k)
            target = intervention['targets'][destination]
            if hold:
                require(held_due and min(held_due) <= rx[k], 'Original decoded before held attempt was due')
                seat['release'] = check_hold(target, attempts[k], intervention['holdMs'], min(held_due))
            else:
                seat['droppedAtFirstRelayMs'] = check_retry(target, attempts[k], attempts[k][0][2], forced_losses)
        by_receiver[receiver] = seat
    # Captures predating this diagnostic only contained Hash and Input.
    if 'barriers' in meta:
        for seat, items in inspect_barriers(meta['barriers'], summary, result['wireVersion'], wires).items():
            by_receiver[seat]['barriers'] = items
    return by_receiver
