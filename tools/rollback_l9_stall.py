"""Check the F200, F1074 and F886 input-loss fixtures against both application traces."""
from rollback_l3_summary import require, rows
from rollback_l9_route import predicted_groups


def _case(seat, frame, fps):
    return (seat, frame, fps) in (('1', 200, 12), ('1', 200, 60), ('2', 1074, 15), ('2', 1074, 60))


def settings(a):
    if a.sweep_input:
        require((a.to, a.frame, a.stall_input) == ('1', 886, None), 'Use --sweep-input for F886 to 1')
    else:
        require(_case(a.to, a.frame, a.stall_input), 'Use --stall-input for F200 to 1 at 12/60 or F1074 to 2 at 15/60')
    require(a.round == 1 and a.hold_ms == 1000 and
            a.delay_ms == 10 and not (getattr(a, 'once', False) or a.drop_copies or
            a.partial_reply or a.requests_after is not None),
            'Use R1 with --hold-ms 1000 --delay-ms 10 only')


def inspect(folder, proof, shaper, hz):
    load = proof['load']
    fps = load.get('stallSenderFps')
    sweep = load.get('sweepInput', False)
    require(load['profile'] == 'hold' and proof['matches'] == 1 and load['transport'] == 'Redundant' and
            not load['backgroundJitter'] and fps == shaper.get('stallSenderFps') and
            sweep is shaper.get('sweepInput', False) and
            shaper['holdMs'] == 1000 and shaper['delayMs'] == 10 and shaper['round'] == 1 and
            shaper['requestsAfter'] is None and not shaper['partialReply'] and len(shaper['targets']) == 1,
            'Missing or mixed stall intervention')
    seat, target = next(iter(shaper['targets'].items()))
    f = shaper['frame']
    marker = target.get('sweepMarker')
    if sweep:
        require((seat, f, fps) == ('1', 886, None), 'Wrong sweep intervention')
    else:
        require(_case(seat, f, fps) and marker is None, 'Wrong input stall configuration')
    require(proof['delay'] == (0 if f == 200 else 2) and not target.get('copiesDropped'),
            'Wrong input stall delay or mixed loss')
    sender, receiver = 'p'+str(3-int(seat)), 'p'+seat

    def covers(row):
        return row['round'] == '1' and row['op'] == 'InputBundle' and f <= int(row['frame']) <= f+3

    # ENet increments the unsequenced group on submission, even if its
    # throttle later discards the message before it reaches this relay.
    tx = [r for r in rows(folder/sender/'wire.csv') if r['dir'] == 'tx' and r['channel'] == '1']
    attempts = {group: row for group, row in enumerate(tx, 1) if covers(row)}
    rx = [r for r in rows(folder/receiver/'wire.csv') if r['dir'] == 'rx' and (covers(r) or
          (r['round'] == '1' and r['op'] == 'Input' and int(r['frame']) == f))]
    require(len(tx) < 65536 and attempts and rx, 'Missing input or wrapped group')
    first = int(next(iter(attempts.values()))['qpc'])
    arrived = int(rx[0]['qpc'])
    require(first <= arrived, 'Noncausal input receipt')
    observed = target.get('inputCovers', [])
    prev = (0, 0, 0)
    passed = []
    count = shaper['toHost' if seat == '1' else 'toGuest']['received']
    ticks = list(rows(folder/sender/'ticks.csv'))
    first_at_relay = None
    if sweep:
        require('enetCounter' in ticks[0], 'Missing ENet counters')
        markers = {i: r for i, r in enumerate(tx, 1) if r['round'] == '1' and
                   r['op'] == 'InputBundle' and int(r['frame']) == 905}
        require(markers, 'F905 never sent')
        if marker is not None:
            gate = markers.get(marker['group'])
            require(gate and 1 <= marker['datagram'] <= count and int(gate['qpc'])/hz <= marker['at'] and
                    int(gate['value'], 16) == marker['bits'], 'Invalid F905 marker')
    for i, item in enumerate(observed):
        group, number, stamp = item['group'], item['datagram'], item['at']
        row = attempts.get(group)
        drop = i < 6
        if sweep:
            drop = marker is None or number <= marker['datagram']
            if marker is not None:
                require((number == marker['datagram'] and stamp == marker['at']) or
                        (number < marker['datagram'] and group < marker['group'] and stamp <= marker['at']) or
                        (number > marker['datagram'] and group > marker['group'] and stamp >= marker['at']),
                        'Wrong F905 datagram order')
        require(row and prev[0] < group and 1 <= number <= count and number >= prev[1] and
                stamp >= prev[2] and int(row['qpc'])/hz <= stamp and item['version'] == proof['wireVersion'] and
                item['frame'] == int(row['frame']) and item['bits'] == int(row['value'], 16) and
                item['dropped'] is drop, 'Incorrect covered input or relay order')
        if not item['dropped']:
            passed.append(item)
        prev = group, number, stamp
    bundles = [r for r in rx if covers(r)]
    require(len(bundles) == len(passed) and all(item['frame'] == int(r['frame']) and
            item['at'] + shaper['delayMs']/1000 <= int(r['qpc'])/hz
            for item, r in zip(passed, bundles)), 'Leaked or missing covering input')

    def wait(name, n):
        spans = proof['seats'][name]['waits']
        if spans is None:
            return None
        return round(sum(s['ms'] for s in spans if s['round'] == 1 and s['mask'] == 1 and s['next'] == n), 4)

    def offset(qpc):
        return round((qpc-first)*1000/hz, 4)

    groups = [x['group'] for x in observed]
    if 'enetCounter' in ticks[0]:
        emitted = predicted_groups(folder/sender, ticks, tx)
        require(set(groups) == emitted.intersection(attempts), 'Missing or invented covering group')
        if sweep:
            first_marker = min(emitted.intersection(markers), default=None)
            require((marker['group'] if marker is not None else None) == first_marker,
                    'Wrong first F905 group at relay')
            first_at_relay = first_marker == min(markers)
    return dict(receiver=receiver, frame=f, senderFps=fps or 60, relayGroups=groups, dropped=len(groups)-len(passed),
                sweepMarker=marker, firstMarkerAtRelay=first_at_relay,
                firstSixAtRelay=len(groups) >= 6 and groups[:6] == list(attempts)[:6],
                submissionsMs=[offset(int(row['qpc'])) for row in attempts.values()],
                firstInputMs=offset(arrived), via=rx[0]['op'], inputEnd=int(rx[0]['frame']),
                receiverWaitMs=wait(receiver, f+8), senderWaitMs=wait(sender, f+16+proof['delay']))
