"""Check the unsealed, unadvanced prefix of a P2 verification timeout on Linux loopback."""
import argparse
import json
from pathlib import Path

from rollback_l3_summary import require, rows
from rollback_l4_summary import read
from rollback_l8_audit import SEATS, audit


def lost_release(target, records, route):
    """R5 F2 negative control. Missing ACKs alone cannot establish where the loss occurred."""
    from rollback_l9_ordered import align_release, jitter_due
    attempts, numbers = [], []
    for row in records:
        if (row['sender'], row['op'], row['round'], row['frame']) != ('1', 'Hash', '5', '2'):
            continue
        seq, arrival = int(row['seq']), int(row['arrivalNs'])
        require(row['version'] == '3' and row['value'] == target['hash'] and not row['sentNs'] and
                (not numbers or numbers[-1] < seq and attempts[-1][0] <= arrival),
                'Mismatched, reordered or forwarded F2')
        # Independently recompute loss from the second relay's datagram index.
        jitter_due(1, seq, arrival, 0, route)
        numbers.append(seq)
        attempts.append((arrival, 0, int(row['sequence'])))
    require(len(attempts) >= 2 and 'ackS' not in target and route['profile'] == 'jitter',
            'Expected an unacknowledged release and retries')
    return dict(align_release(target, attempts, 2225), jitterLosses=numbers)


def check(folder, raw, good):
    load, shape = (read(folder/name) for name in ('load.json', 'shaper.json'))
    recorded = load.get('recordOrdered', False)
    require(good['wireVersion'] == 3 and good['delay'] == 2 and good['window'] == 8 and
            good['load']['assemblies'] == load['assemblies'] and good['matches'] == load['matches'] and
            load['sameAssemblies'] and load['witness'] and load['transport'] == 'Redundant' and
            load['display'] == 'headless' and load['delay'] == 2 and
            not any(load.get(x) for x in ('observer', 'jitDump', 'keyProbe', 'recordEnet')),
            'Need an audited matching reference and D2 redundant witness peers')
    require(shape['done'] and not shape['ackObserved'] and set(shape['targets']) == {'2'} and
            not shape['partialReply'] and shape['requestsAfter'] is None and not shape['delayMs'],
            'Unexpected failure or intervention')
    target = shape['targets']['2']
    rd, f = shape['round'], shape['frame']
    attempts = target['attempts']
    dropped = bool(target.get('copiesDropped'))
    require(target['version'] == 3 and 'ackS' not in target and len(attempts) >= 2 and
            all(a['arrivalS'] < b['arrivalS'] and a['datagram'] < b['datagram']
                for a, b in zip(attempts, attempts[1:])), 'Missing reliable retries or unexpected ACK')
    release = None
    if recorded:
        require((rd, f, load['matches'], shape['holdMs']) == (5, 2, 10, 2225) and
                load['profile'] == 'hold' and shape['profile'] == 'hash-hold' and dropped and
                load['backgroundJitter'] and load['relayExits'] == [1, 0],
                'Expected the observed R5 F2 negative control')
        background = folder/'background'
        release = lost_release(target, rows(background/'ordered.csv'), read(background/'shaper.json'))
    elif load['profile'] == 'outage':
        require((rd, f, load['matches'], shape['holdMs']) == (1, 2, 1, 0) and
                load['outageDropCopies'] is dropped and shape['profile'] == 'hash-outage' and
                not load['backgroundJitter'] and load['relayExits'] == [0] and
                all(x['action'] == 'drop' for x in attempts), 'Expected a complete R1 F2 outage')
    else:
        # An isolated observation in a six-match control. The first
        # relay released F460, but no ACK made it back to that relay.
        released = [x for x in attempts if x['action'] == 'release']
        require((rd, f, load['matches'], shape['holdMs']) == (12, 460, 6, 3200) and
                load['profile'] == 'hold' and shape['profile'] == 'hash-hold' and dropped and
                load['backgroundJitter'] and load['relayExits'] == [1, 0] and len(released) == 1 and
                released[0]['releaseS'] >= target['firstS'] + 3.2 and
                any(x['action'] == 'pass' and x['arrivalS'] > released[0]['releaseS'] for x in attempts),
                'Expected the R12 F460 negative control with a release and later retry')
    # An ENet disconnect can reach the host before its final ordered
    # Leave message. The guest's explicit timeout is mandatory in both cases.
    host = (folder/'host.txt').read_text()
    left = '[LAN] stopped Peer left the room.' in host
    disconnected = '[LAN] stopped Peer disconnected.' in host
    require('[LAN] stopped Peer timeout. Ended without resuming stale input.' in (folder/'join.txt').read_text() and
            left != disconnected and left == any(x['op'] == 'Leave' and x['dir'] == 'rx'
                                                for x in rows(folder/'p1/wire.csv')),
            'Missing timeout and peer exit')
    verified = f - 1 if dropped else f + 127
    limit = verified + 129
    result = dict(round=rd, frame=f, dropped=dropped, attempts=len(attempts), hostLeave=left)
    if release:
        result['release'] = release
    for seat in SEATS:
        root = folder/seat
        prefix = (root/'frames.csv').read_bytes()
        size = len(prefix.splitlines())-1
        require(not (root/'report.json').exists() and raw.startswith(prefix) and
                prefix.endswith(b'\n'), f'{seat}: unexpected success or changed confirmed prefix')
        def current(name):
            return (x for x in rows(root/(name+'.csv')) if int(x['round']) == rd)
        samples = [int(x['sample']) for x in current('advances')]
        ticks = list(current('ticks'))
        require(ticks, f'{seat}: no ticks for the failed round')
        hi, c, v = 0, -1, -1
        for x in ticks:
            old_c, old_v = c, v
            n, c, v = (int(x[k]) for k in ('next', 'confirmed', 'verified'))
            require(int(x['entryNext']) == hi and 0 <= n-hi <= 6 and old_v <= v <= c < n and old_c <= c and n-c <= 9 and
                    n-v <= 129 and x['exitPhase'] == 'Playing' and x['qpcHz'] == '1000000000',
                    f'{seat}: discontinuous advance or exceeded bounds')
            hi = n
        require(samples == list(range(hi)) and size == (rd-1)*1150+c+1,
                f'{seat}: wrong final sample or commitment count')
        wire = list(current('wire'))
        require(not any(x['op'] == 'Seal' for x in wire), f'{seat}: sealed the failed round')
        result[seat] = dict(next=hi, confirmed=c, verified=v, prefix=size)
        if seat == 'p1':
            sent = [x['value'] for x in wire if x['dir'] == 'tx' and x['op'] == 'Hash' and int(x['frame']) == f]
            require(sent == [target['hash']] and hi == c+9 and ticks[-1]['waitMask'] == '1',
                    'P1 did not emit target or stop at its input window')
            if release:
                channel = [x for x in rows(root/'wire.csv') if x['dir'] == 'tx' and x['channel'] == '0']
                index, = [i for i, x in enumerate(channel, 1) if x['op'] == 'Hash' and
                          int(x['round']) == rd and int(x['frame']) == f]
                require(index % 65536 == target['sequence'] and
                        int(channel[index-1]['qpc']) <= target['firstS']*1e9 and
                        sum(x['op'] == 'HashCopy' and x['dir'] == 'tx' for x in wire) >= target['copiesDropped'] > 0,
                        'Wrong R5 original or copy count')
            continue
        originals = [int(x['frame']) for x in wire if x['dir'] == 'rx' and x['op'] == 'Hash']
        copies = {(int(x['frame']), x['value']) for x in wire if x['dir'] == 'rx' and x['op'] == 'HashCopy'}
        expected = {int(x['frame']): x['hash'] for x in current('frames') if f <= int(x['frame']) <= verified}
        require(originals == list(range(f)) and copies == set(expected.items()) and
                any(x['op'] == 'HashRequest' and x['dir'] == 'tx' and int(x['frame']) == f for x in wire),
                'Incorrect original prefix, copy coverage or missing request')
        held = [x for x in ticks if int(x['next']) == limit and x['waitMask'] == '2']
        require((hi, c, v) == (limit, limit-1, verified) and len(held) >= 2 and held[-1] == ticks[-1],
                'Missing terminal verification stop')
        start = next(int(x['qpc']) for x in ticks if int(x['verified']) == verified)
        end = int(ticks[-1]['qpc']) + round(1e6*float(ticks[-1]['updateMs']))
        require(end-start >= 8*10**9, 'Expired before eight seconds without verification progress')
        result.update(withoutProgressMs=(end-start)/1e6, entries=len(held), copies=len(copies),
                      spanMs=(int(held[-1]['qpc'])-int(held[0]['qpc']))/1e6)
    return result


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('failed', type=Path)
    p.add_argument('reference', type=Path)
    args = p.parse_args()
    print(json.dumps(check(args.failed, *audit(args.reference)), indent=2))
