"""Audit same-host Linux Terry matches. No Windows or idle claim.
Run with python3 -B tools/rollback_l8_audit.py RUN [--baseline L7_RUN [--without-copies NEGATIVE_RUN]] [--out receipt.json].
"""
import argparse
from collections import Counter
from hashlib import sha256
from itertools import groupby
import json
from pathlib import Path
import re

from rollback_l3_summary import check_frames, require, rows, stats
from rollback_l4_summary import L7, Samples, audit_wire, feedback, read, ticks

SEATS = ('p1', 'p2')
L7_BUILD = 0xBED21022


def frames(folder, rounds, matches):
    raw = (folder/'p1/frames.csv').read_bytes()
    require(raw == (folder/'p2/frames.csv').read_bytes(), f'{folder}: seat CSVs differ')
    expected, inputs, events = {}, {}, set()
    for row in rows(folder/'p1/frames.csv'):
        rd, f = map(int, (row['round'], row['frame']))
        require((rd - 1, f) == divmod(len(expected), 1150) and rd in rounds and
                re.fullmatch('[0-9A-F]{16}', row['hash']), f'{folder}: invalid R{rd} F{f}')
        expected[rd, f] = row['hash']
        inputs[rd, f] = int(row['p1']), int(row['p2'])
        emitted = row['events'].split('|') if row['events'] else []
        for event in emitted:
            eid, kind = event.split('-', 1)
            key = rd, int(eid)
            require(kind and key not in events, f'{folder}: repeated event {key}')
            events.add(key)
        if f == 1149:
            require([s.split('-', 1)[1] for s in emitted][-2:] == ['Knockout', 'RoundEnded'],
                    f'{folder}: missing KO at R{rd} F{f}')
    require(len(expected) == 2300 * matches and Counter(r for r, _ in events) == {rd: 57 for rd in rounds}, 'Incomplete match')
    digest = sha256(('\r\n'.join(raw.decode('utf-8-sig').splitlines()) + '\r\n').encode()).hexdigest()
    check_frames(raw, matches, L7)
    return raw, expected, inputs, digest


def wire(base, expected, inputs, rounds, delay, transport, *, forms=(0, 0), arena=0):
    # Each key stores the first application timestamp. Unsequenced replies may be lost or repeated.
    first = {'tx': {}, 'rx': {}}
    counts = Counter({op+d: 0 for op in ('HashRequest', 'HashCopy') for d in ('Tx', 'Rx')})
    controls = {'rx': [], 'tx': []}
    samples = {'rx': {}, 'tx': {}}
    for row in rows(base/'wire.csv'):
        op, direction = row['op'], row['dir']
        rd, f, stamp = int(row['round']), int(row['frame']), int(row['qpc'])
        value = int(row['value'], 16)
        secondary = op in ('InputBundle', 'HashRequest', 'HashCopy')
        require(int(row['channel']) == int(secondary) and (not secondary or transport == 'Redundant'),
                f'{base}: invalid channel for {op}')
        require(direction in first and stamp > 0, f'{base}: invalid trace')
        key = op, rd, f, value
        seat = int(base.name[1])-1 if direction == 'tx' else 2-int(base.name[1])
        if op in ('Input', 'InputBundle'):
            require(rd in rounds and delay <= f < rounds[rd]+delay, f'{base}: unexpected input {key}')
            # Include all four slots, including retransmissions. The fixed demo
            # is neutral both before D and for D extra samples after the KO.
            for age in range(4 if secondary else 1):
                target = f-age
                want = inputs.get((rd, target), (0, 0))[seat] if target >= delay else 0
                require((value >> (16*age)) & 65535 == want, f'{base}: incorrect input {key} slot {age}')
                if target >= delay:
                    samples[direction].setdefault((rd, target), (stamp, op, f))
        elif not secondary:
            controls[direction].append((op, rd))
        if op == 'HashRequest':
            require((rd, f) in expected and value == 0, f'{base}: malformed request {key}')
            # Even when the last request overlaps an earlier range, all
            # 16 requested hashes must already be confirmed locally.
            if direction == 'tx':
                last = (rd, f + 15)
                require(last in expected and ('Hash', *last, int(expected[last], 16)) in first['tx'],
                        f'{base}: premature hash request {key}')
        if op == 'HashCopy':
            require(expected.get((rd, f)) == row['value'], f'{base}: wrong copy {key}')
            if direction == 'tx':
                require(('Hash', rd, f, value) in first['tx'] and
                        any(('HashRequest', rd, start, 0) in first['rx']
                            for start in range(max(0, f-15), f+1)), f'{base}: unsolicited copy {key}')
        if op == 'Hello':
            fields = bytes([seat, forms[seat], 255 if seat else arena, delay, 8, 23, 30, 2])
            require(value.to_bytes(8, 'little') == fields, f'{base}: unexpected Hello')
        first[direction].setdefault(key, stamp)
        counts[op+direction.title()] += 1
    order = [(op, 0) for op in ('Hello', 'Manifest', 'Ready')]
    for rd, n in rounds.items():
        order += [('Open', rd)] + [('Hash', rd)]*n + [('Seal', rd)]
    require(counts['HashCopyTx'] <= 16*counts['HashRequestRx'], f'{base}: excessive copies')
    require(controls['rx'] == controls['tx'] == order, f'{base}: incomplete or reordered controls')
    for rd, n in rounds.items():
        for target in range(delay, n+delay):
            require((rd, target) in samples['tx'] and samples['tx'][rd, target][2] == target and
                    (target >= n or (rd, target) in samples['rx']),
                    f'{base}: missing input R{rd} F{target}')
        terminal = 'Hash', rd, n-1, int(expected[rd, n-1], 16)
        require(first['rx'][terminal] <= first['tx']['Seal', rd, 0, 0],
                f'{base}: sealed before the last reliable hash R{rd}')
    commits = list(rows(base/'commits.csv'))
    require(len(commits) == len(expected), f'{base}: missing confirmation calls')
    position = 0
    size = (base/'frames.csv').stat().st_size
    for t, ((rd, f), value) in zip(commits, expected.items()):
        require(position <= int(t['position']) <= size, f'{base}: invalid frame log position R{rd} F{f}')
        position = int(t['position'])
        require((int(t['round']), int(t['frame'])) == (rd, f) and
                int(t['enter']) <= int(t['record']) <= int(t['recorded']) <= int(t['send']) <=
                first['tx']['Hash', rd, f, int(value, 16)] <= int(t['end']),
                f'{base}: confirmation and hash handoff disagree at R{rd} F{f}')
    return first, counts, samples


def timing(base, expected, received, hz, rounds, target):
    data = Samples()
    transitions = ticks(base, rounds, data)
    audit_wire(base, [(*k, v) for k, v in expected.items()], transitions)
    advances = rows(base/'advances.csv')
    advanced = 0
    last, credited, guards = {}, Counter(), []
    crossings = []
    if target:
        key = target['round'], target['frame']
        cutoff = received['Hash', *key, int(expected[key], 16)]
        target.update(recoveredBeforeTarget=0, nextBeforeOriginal=0, guardAdvanceLeadMs=None)
    first_step = None
    for key, group in groupby(rows(base/'ticks.csv'), lambda t: (t['round'], t['blocked'], t['entryNext'])):
        part = list(group)
        for t in part:
            rd = int(t['round'])
            entry = tuple(int(t[k]) for k in ('entryNext', 'entryConfirmed', 'entryVerified'))
            end = tuple(int(t[k]) for k in ('next', 'confirmed', 'verified'))
            require(entry == last.get(rd, (0, -1, -1)) and int(t['qpcHz']) == hz > 0 and
                    0 <= end[0] - entry[0] <= 6 and
                    end[1] - entry[1] == int(t['commits']) and entry[2] <= end[2] <= end[1] < end[0] and
                    end[0]-end[2]-1 <= 128 and end[0]-end[1]-1 <= 8, f'{base}: discontinuous tick {entry}')
            last[rd] = end
            if rd == 1 and entry[0] == 0 and end[0] > 0:
                first_step = {k: float(t[k]) if t[k] else None for k in
                              ('updateMs', 'jitMs', 'threadCpuMs', 'confirmMs', 'hashMs', 'confirmedViewMs')}
            at_guard = entry[0]-entry[2]-1 == 128 and entry[0]-entry[1]-1 < 8
            if t['blocked'] not in ('terminalHash', 'predictionEnd'):
                require(at_guard == (t['blocked'] == 'hashes'), f'{base}: wrong guard label {entry}')
            # Tick duration has four decimal places in milliseconds.
            deadline = int(t['qpc']) + (float(t['updateMs']) + 0.0001)*hz/1000
            if target and rd == target['round'] and deadline < cutoff:
                # Later gaps in the same round may earn additional copies
                # after the ordered stream catches up. Count this hole alone.
                target['recoveredBeforeTarget'] = max(0, end[2]-target['frame']+1)
            cursor = int(t['qpc'])
            for f in range(entry[0], end[0]):
                a = next(advances, None)
                require(a and (int(a['round']), int(a['sample'])) == (rd, f) and
                        cursor <= int(a['prepare']) <= int(a['begin']) <= int(a['end']) <= deadline,
                        f'{base}: missing, reordered or mistimed advance R{rd} F{f}')
                cursor = int(a['end'])
                advanced += 1
                # A delayed original is not proof by itself. To advance F,
                # the receipt for F-128 must already exist, even mid-batch.
                if f >= 128:
                    prior = rd, f-128, int(expected[rd, f-128], 16)
                    original = received['Hash', *prior]
                    if original > cursor:
                        copy = received.get(('HashCopy', *prior))
                        require(copy is not None and copy <= int(a['prepare']),
                                f'{base}: advanced before receiving a required hash R{rd} F{f-128}')
                        crossings.append(dict(round=rd, frame=f-128, sample=f,
                                              copyQpc=copy, advanceQpc=cursor, originalQpc=original,
                                              leadMs=round((original-cursor)*1000/hz, 4)))
                if target and rd == target['round']:
                    if cursor < cutoff:
                        target['nextBeforeOriginal'] = f + 1
                    if f == target['frame'] + 128:
                        # Positive only if the step that needs this missing
                        # hash actually completed before the reliable RX.
                        target['guardAdvanceLeadMs'] = round((cutoff - cursor)*1000/hz, 4)
            for f in range(entry[2]+1, end[2]+1):
                k = rd, f, int(expected[rd, f], 16)
                if received['Hash', *k] > deadline:
                    require(received.get(('HashCopy', *k), float('inf')) <= deadline,
                            f'{base}: verification before receipt R{rd} F{f}')
                    credited[rd] += 1
                    if target and (rd, f) == (target['round'], target['frame']):
                        target['verifiedEarly'] = True
        if key[1] == 'hashes':
            a, b = part[0], part[-1]
            span = (int(b['qpc'])-int(a['qpc']))*1000/hz + float(b['pollApplyMs'])-float(a['pollApplyMs'])
            guards.append(dict(round=int(key[0]), next=int(key[2]), entryConfirmed=int(a['entryConfirmed']),
                               entryVerified=int(a['entryVerified']), exitVerified=int(b['verified']),
                               firstEntry=int(a['qpc']), lastPoll=int(b['qpc']) + round(float(b['pollApplyMs'])*hz/1000),
                               entries=len(part), entrySumMs=round(sum(float(t['periodMs']) for t in part), 4),
                               pollEndSpanMs=round(span, 4) if b['unblocked'] == '1' else None))
    require(set(transitions) == set(rounds), f'{base}: incomplete terminal trace')
    require(advanced == len(expected) and next(advances, None) is None, f'{base}: unexpected advance')
    require(first_step, f'{base}: no timed first step')
    if target:
        target.setdefault('verifiedEarly', False)
        target['earlyInRound'] = credited[target['round']]
        require(target['recoveredBeforeTarget'] <= min(128, target['earlyInRound']),
                f'{base}: exceeded original receipt ledger')
    return dict(firstStep=first_step, cpuSamples=len(data.columns['threadCpuMs']), advances=advanced,
                terminalPostMs=[float(t['postMs']) if t['postMs'] else None for t in transitions.values()],
                hashGuards=guards, requiredCopies=crossings, verifiedBeforeReliableRx=sum(credited.values()),
                updatesMs=stats(data.columns['updateMs'], True), missingPostDraw=data.counts['postMissing'],
                missingTerminalPostDraw=data.counts['terminalPostMissing'])


def waits(base, report):
    # Older logs have pre-Poll labels and summary statistics only. Do not
    # manufacture durations for these logs by summing tick intervals.
    spans, current, waiting_ticks = [], None, 0
    for t in rows(base/'ticks.csv'):
        if 'waitMask' not in t:
            return None
        mask, rd, n = int(t['waitMask']), int(t['round']), int(t['next'])
        if mask:
            require(1 <= mask <= 7 and not t['waitEndMs'] and n == int(t['entryNext']) and
                    bool(mask & 1) == (n-int(t['confirmed'])-1 == 8) and
                    bool(mask & 2) == (n-int(t['verified'])-1 == 128), f'{base}: invalid post-poll wait')
            if current is None:
                current = dict(round=rd, next=n, confirmed=int(t['confirmed']), verified=int(t['verified']),
                               ticks=0, mask=0)
            require((rd, n) == (current['round'], current['next']), f'{base}: advanced during wait')
            current['mask'] |= mask
            current['ticks'] += 1
            waiting_ticks += 1
        elif t['waitEndMs']:
            require(current and rd == current['round'] and int(t['entryNext']) == current['next'] and
                    float(t['waitEndMs']) >= 0, f'{base}: unexpected end of wait')
            current.update(ms=float(t['waitEndMs']))
            spans.append(current)
            current = None
        else:
            require(current is None, f'{base}: missing wait closure')
    profile = report['profile']
    ms = [s['ms'] for s in spans]
    require(current is None and waiting_ticks == report['stalls'] and len(ms) == profile['waitMs']['count'] and
            abs(sum(ms) - profile['totalWaitMs']) <= .0001 * max(1, len(ms)) and
            abs(max(ms, default=0) - profile['waitMs']['max']) <= .0001, f'{base}: TrackWait totals differ')
    return spans


def samples(base, report, key_probe, inputs, rounds, *, variable_edges=False):
    batches = list(rows(base/'batches.csv'))
    require(len(batches) == report['profile']['batchMs']['count'] and
            all(1 <= int(b['length']) <= 8 and int(b['start']) + int(b['length']) == int(b['newFrame'])
                and 1 <= int(b['round']) <= len(report['rounds']) for b in batches),
            f'{base}: bad replay span')
    for r in report['rounds']:
        sizes = [int(b['length']) for b in batches if int(b['round']) == r['round']]
        require((len(sizes), sum(sizes), max(sizes, default=0)) ==
                (r['RollbackCount'], r['ReplayedFrames'], r['MaxRollbackLength']),
                f"{base}: bad replay counts R{r['round']}")
    data = Samples()
    feedback(base, report, rounds, data, variable_edges, inputs)
    source = 'key-probe' if key_probe else 'script'
    require(data.counts[source+'.edges'] == data.counts['edges'], f'{base}: unexpected input source')


def check_network(shaper, profile):
    require(shaper.get('profile') == profile, 'Wrong network profile')
    for side in ('toHost', 'toGuest'):
        counts = shaper[side]
        require(0 < counts['dropped'] < counts['received'] and counts['forwarded'] > 0, 'Missing loss')
        if profile == 'jitter':
            require(counts['duplicates'] > 0 and counts['reordered'] > 0, 'Missing jitter')


def check_burst(folder, burst, via, frame, hit, hz):
    # All initial copies must be lost. A HashCopy is never an input repair.
    cover = {f'B{n}' for n in range(769, 773)}
    dropped, forwarded = set(), []
    for r in rows(folder/'datagrams.csv'):
        if r['toSeat'] != '1':
            continue
        affected = cover.intersection(r['round1Markers'].split())
        if not affected:
            continue
        if r['action'] == 'drop':
            require(not r['sentS'] and float(r['arrivalS']) <= burst['end'], 'Invalid F769 drop timing')
            dropped.update(affected)
        elif r['sentS']:
            require(float(r['arrivalS']) >= burst['end'], 'Early F769 bundle escaped')
            if f'B{frame}' in affected and float(r['dueS']) <= hit/hz:
                forwarded.append(r)
    require(dropped == cover and via == 'InputBundle' and forwarded,
            'Expected all four initial F769 copies dropped and recovery via a later refresh')


def live_suffix(trace, cutoff):
    """D2, F244 releases the F115-129 suffix. A request can span that commit."""
    post = pending = queued = None
    latest = -1
    replies = []
    for direction, op, f, at in trace:
        if (direction, op) == ('tx', 'Hash'):
            latest = f
        elif (direction, op) == ('rx', 'HashRequest'):
            if f == 114:
                pending = at
                if at >= cutoff and post is None:
                    post = at
            elif f > 114:
                pending = None
        elif (direction, op) == ('tx', 'HashCopy'):
            if at < cutoff:
                pending = None
                continue
            if not replies or replies[-1][0] == 129:
                require(pending is not None and pending <= at and latest >= 244 and f == latest-129,
                        'Expected a fresh F114 request and the first live D2 slot')
                if not replies and pending < cutoff:
                    queued = pending
                pending = None
            require(115 <= f <= 129 and (not replies or replies[-1][0] == 129 or f == replies[-1][0]+1),
                    'Invalid live suffix order')
            replies.append((f, at))
    require((post is not None or queued is not None) and (not replies or replies[-1][0] == 129),
            'Missing retry or incomplete live suffix')
    return post, queued, replies


def audit(folder):
    load = read(folder/'load.json')
    delay, matches = load.get('delay', 2), load.get('matches', 1)
    transport = load.get('transport', 'Redundant')
    require(transport in ('Reliable', 'Redundant'), 'Invalid transport')
    require(delay in (0, 2, 4, 8) and 1 <= matches <= 50, 'Invalid settings')
    if 'assemblies' in load:
        require(load.get('sameAssemblies') and set(load['assemblies']) == {'NewKOF.dll', 'NewKOF.BattleCore.dll'}
                and all(re.fullmatch('[0-9a-f]{64}', h) for h in load['assemblies'].values()), 'Build changed')
    rounds = {i: 1150 for i in range(1, matches * 2 + 1)}
    raw, expected, inputs, normalized = frames(folder, rounds, matches)
    wires = {seat: wire(folder/seat, expected, inputs, rounds, delay, transport) for seat in SEATS}
    hz = int(next(rows(folder/'p1/ticks.csv'))['qpcHz'])
    require(load['relayExit'] == 0 and load['elapsed'] > 0, 'Failed relay or invalid CPU sample')
    shaper = read(folder/'shaper.json') if (folder/'shaper.json').exists() else {}
    background = folder/'background/shaper.json'
    if load.get('backgroundJitter'):
        require(load['profile'] in ('hold', 'retry') and load['relayExits'] == [0, 0], 'Expected two clean relay exits')
        check_network(read(background), 'jitter')
    else:
        require(not background.exists(), 'Unexpected background shaping')
    if load['profile'] in ('once', 'hold', 'retry'):
        require(shaper.get('profile') == 'hash-' + load['profile'] and shaper['done'] and
                shaper['ackObserved'] and shaper['targets'], 'Missing intervention or ACK')
    elif load['profile'] in ('loss', 'jitter'):
        check_network(shaper, load['profile'])
    elif load['profile'] == 'step':
        require(load.get('recordEnet'), 'Missing pre-shaping ENet trace')
    elif load['profile'] == 'burst':
        burst = shaper.get('burst', {})
        require(burst.get('dropped', 0) and burst.get('hashBlocked', 0), 'Burst did not hit its target')
    else:
        require(load['profile'] == 'clean' and not shaper, 'Unexpected relay')
    seats = {}
    version = read(folder/"p1/report.json").get("wireVersion", 2)
    for i, seat in enumerate(SEATS):
        base = folder/seat
        report = read(base/'report.json')
        require(version in (2, 3) and report.get("wireVersion", 2) == version, 'Wire version mismatch')
        if version == 3:
            require(all(r['reliable'] == r['verified'] for r in report['rounds']), 'Reliable prefix missing at seal')
        p = report['profile']
        require(report['Seat'] == i and report['witness'] == (bool(i) and load.get('witness', True))
                and report['trace'] and report['snapshotProtocol'] == 2 and
                report['Delay'] == delay and report['Window'] == 8 and report['transport'] == transport and
                report['matches'] == matches and report['confirmed'] == p['hashMs']['count'] == 2300*matches and
                p['witnessMs']['count'] == 2300*matches*int(report['witness']) and report['events'] == 114*matches,
                f'{base}: wrong configuration or missing commits')
        seals = [(s['match'], s['round'], s['verified'], s['events'], s['P1Wins'], s['P2Wins'],
                  s['reason'], s['hash']) for s in report['rounds']]
        require(seals == [((rd+1)//2, rd, n, 57, 1+(rd-1)%2, 0, 'Knockout', expected[rd, n-1])
                          for rd, n in rounds.items()],
                f'{base}: incorrect round result')
        samples(base, report, load.get('keyProbe', False), inputs, rounds)
        local, counts, received_inputs = wires[seat]
        remote, _, sent_inputs = wires[SEATS[1-i]]
        if transport == 'Redundant':
            ch = report['channels']
            require(counts['InputBundleTx'] == ch['UnreliableSent'] and counts['InputTx'] == ch['RepairsSent'] and
                    counts['InputBundleRx'] == ch['RedundantReceived'] + ch['StaleBundles'] and
                    counts['InputRx'] == ch['RepairsReceived'], f'{base}: input delivery totals differ')
        for key, at in local['rx'].items():
            require(remote['tx'].get(key, float('inf')) <= at, f'{base}: unmatched or noncausal {key}')
        build, = [f & 0xffffffff for op, _, f, _ in local['tx'] if op == 'Hello']
        require(build == L7_BUILD and all((f & 0xffffffff) == build for op, _, f, _ in local['rx'] if op == 'Hello'),
                f'{base}: build mismatch')
        def transit(key):
            return (local['rx'][key]-remote['tx'][key])*1000/hz
        hit, via, frame = received_inputs['rx'][1, 769]
        source_time = sent_inputs['tx'][1, 769][0]
        first_input = dict(op=via, frame=frame, ms=round((hit-source_time)*1000/hz, 4))
        if load['profile'] == 'burst' and seat == 'p1':
            check_burst(folder, burst, via, frame, hit, hz)
            first_input['refreshVerified'] = True
        f2 = 1, 2, int(expected[1, 2], 16)
        copy = local['rx'].get(('HashCopy', *f2))
        target = shaper.get('targets', {}).get(str(i + 1))
        proof = None
        if target:
            rd, f = shaper['round'], shaper['frame']
            k = rd, f, int(expected[rd, f], 16)
            send = remote['tx']['Hash', *k]
            reliable = local['rx']['Hash', *k]
            shadow = local['rx'].get(('HashCopy', *k))
            request = local['tx'].get(('HashRequest', rd, f, 0))
            require(target['hash'] == expected[rd, f] and target['version'] == version
                    and send/hz <= target['firstS'] <= reliable/hz
                    and (reliable/hz - target['firstS'])*1000 >= shaper['holdMs'],
                    f'{base}: target or relay timestamps differ')
            if target.get('copiesDropped'):
                require(shadow is None and not any(k[0] == 'HashCopy' and k[1] == rd for k in local['rx']),
                        f'{base}: copy leaked through negative control')
            def offset(at):
                return round((at-send)*1000/hz, 4) if at is not None else None
            proof = dict(round=rd, frame=f, wireVersion=target['version'], holdMs=shaper['holdMs'], delayMs=shaper['delayMs'],
                         attempts=len(target['attempts']), copiesDropped=target.get('copiesDropped', 0), reliableMs=offset(reliable),
                         requestMs=offset(request), copyMs=offset(shadow))
            if shadow is not None:
                # An older gap may place the target inside a 16-frame reply.
                # Show the eligible starts separately. First observations of
                # a repeated request cannot identify which datagram arrived.
                copied = remote['tx']['HashCopy', *k]
                covering = []
                for start in range(max(0, f-15), f+1):
                    token = 'HashRequest', rd, start, 0
                    accepted = remote['rx'].get(token)
                    if accepted is not None and accepted <= copied:
                        issued = local['tx'].get(token)
                        require(issued and issued <= accepted, f'{base}: noncausal request for F{f}')
                        covering.append(dict(first=start, last=start+15, txMs=offset(issued), rxMs=offset(accepted)))
                require(covering and send <= copied <= shadow, f'{base}: no request covering F{f}')
                proof.update(coveringRequests=covering, copyTxMs=offset(copied))
            if shaper.get('partialReply'):
                gate_frame = shaper.get('resumeFrame', 200)
                require(gate_frame in (200, 244), f'{base}: invalid partial reply gate')
                cutoff = remote['tx']['Hash', rd, gate_frame, int(expected[rd, gate_frame], 16)]
                opened = round(target['resumeS']*hz)
                extra = local['rx'].get(('HashCopy', rd, 115, int(expected[rd, 115], 16)))
                require(target['clipped'] > 0 and target['firstS'] <= target['clipS'] < target['resumeS'] and
                        cutoff <= opened < reliable and
                        all(at >= opened for (op, r, frame, _), at in local['rx'].items()
                            if op == 'HashCopy' and r == rd and frame >= 115),
                        f'{base}: incomplete partial reply control')
                proof.update(clipped=target['clipped'], resumeFrame=gate_frame,
                             resumeMs=offset(opened), copy115Ms=offset(extra))
                if gate_frame == 244:
                    # Include a pending request that predates the commit.
                    # A copy emitted earlier consumes its own request.
                    trace = [(r['dir'], r['op'], int(r['frame']), int(r['qpc']))
                             for r in rows(folder/SEATS[1-i]/'wire.csv')
                             if int(r['round']) == rd and int(r['qpc']) < reliable]
                    retry, queued, replies = live_suffix(trace, cutoff)
                    if queued is not None:
                        proof.update(queuedRequestMs=offset(queued))
                    proof.update(retryMs=offset(retry), replied=[f for f, at in replies],
                                 replyMs=offset(replies[0][1]) if replies else None)
            gate = shaper.get('requestsAfter')
            if gate is not None:
                on_wire = remote['tx']['Hash', rd, gate, int(expected[rd, gate], 16)]
                accepted = remote['rx']['HashRequest', rd, f, 0]
                require(target['requestsDropped'] > 0 and request and request < on_wire and
                        on_wire/hz <= target['gateS'] <= target['requestS'] <= accepted/hz and
                        accepted < reliable and (not shadow or accepted <= remote['tx']['HashCopy', *k] <= shadow),
                        f'{base}: invalid request gate chronology')
                proof.update(requestsAfter=gate, requestsDropped=target['requestsDropped'],
                             acceptedMs=offset(accepted), gateFrameTxMs=offset(on_wire),
                             acceptedQpc=accepted, reliableQpc=reliable, copyQpc=shadow)
        seats[seat] = dict(targetFromOriginalTx=proof, firstInput769=first_input,
                           debug=report['debugBuild'], witness=report['witness'], cpuCorePercent=report['cpuCorePercent'],
                           logicalCpus=report['logicalCpus'], elapsedSeconds=report['elapsed'],
                           reconciliationYields=report['channels'].get('ReconciliationYields'),
                           txBytesSec=report['txBytesSec'], repairsSent=report['channels']['RepairsSent'],
                           trackWaitMs=p['waitMs'], totalWaitMs=p['totalWaitMs'], waits=waits(base, report), wire=dict(counts),
                           reliablePeakMs=round(max(transit(k) for k in local['rx'] if k[0] == 'Hash'), 4),
                           f2ReliableMs=round(transit(('Hash', *f2)), 4),
                           f2CopyFromOriginalMs=round((copy-remote['tx']['Hash', *f2])*1000/hz, 4) if copy else None,
                           **timing(base, expected, local['rx'], hz, rounds, proof))
    display = load.get('display', 'headless')
    require(display in ('headless', 'x11'), 'Unknown display')
    if display == 'x11':
        require(all(s['missingTerminalPostDraw'] == 0 for s in seats.values()), 'Missing terminal PostDraw')
    result = dict(scope='Linux ' + display + ' loopback', terminalPostDrawVerified=display == 'x11',
                  run=folder.name, load=load, wireVersion=version, gameBuild=f'{build:08X}', snapshotProtocol=2,
                  delay=delay, window=8, matches=matches, framesPerSeat=2300*matches, eventsPerSeat=114*matches,
                  seals=seals, sha256=sha256(raw).hexdigest(), crlfSha256=normalized, l7ReferenceMatched=True,
                  perMatchReference=L7, seats=seats)
    if load.get('recordEnet'):
        from rollback_l9_route import inspect
        result['route'] = inspect(folder, result)
    if any(k in load for k in ('ackLosses', 'ackDelayMs', 'ackDropCopies')) or 'ackLosses' in shaper or 'earlyHash' in shaper:
        from rollback_l9_ack import inspect
        result['earlyAck'] = inspect(folder, result, shaper, wires, hz)
    if (load.get('recordOrdered') or load['profile'] == 'retry' or load.get('deferStats') or shaper.get('deferStats')
            or (folder/'background/ordered.json').exists() or (folder/'background/ordered.csv').exists()):
        from rollback_l9_ordered import inspect
        require(load.get('recordOrdered'), 'Missing ordered observation')
        result['ordered'] = inspect(folder, result, wires, hz)
    if ('stallSenderFps' in load or 'stallSenderFps' in shaper or 'sweepInput' in load or 'sweepInput' in shaper or
            any('inputCovers' in t or 'sweepMarker' in t for t in shaper.get('targets', {}).values())):
        from rollback_l9_stall import inspect
        result['stallInput'] = inspect(folder, result, shaper, hz)
    return raw, result


def check_recovery(baseline, result, negative):
    # The single-direction experiment targets one Hash. The two controls
    # must actually stop at the verification guard, not at the input window.
    builds = result['load'].get('assemblies')
    require(builds and builds == negative['load'].get('assemblies') and
            baseline['load'].get('assemblies') != builds,
            'Candidate and copy-loss control need identical binaries, distinct from L7')
    jitter = result['load'].get('backgroundJitter', False)
    profile, matches = result['load']['profile'], result['matches']
    retry = profile == 'retry'
    ack = profile == 'once' and 'earlyAck' in result
    fixtures = {(False, 1): (1, 2, 2265), (True, 3): (5, 2, 2225),
                (True, 6): (11, 536, 2100), (True, 10): (5, 2, 2225)}
    reverse = result['seats']['p1']['targetFromOriginalTx'] is not None
    receiver, other = ('p1', 'p2') if reverse else ('p2', 'p1')
    target = result['seats'][receiver]['targetFromOriginalTx']
    if retry:
        from rollback_l8_relay import RETRY_TARGETS
        require(target, 'Missing retry target')
        fixture = (target['round'], target['frame'])
        require(jitter and result['load'].get('recordOrdered') and
                RETRY_TARGETS.get(fixture) == (matches, receiver[-1]), 'Wrong retry fixture')
        fixtures[True, matches] = (*fixture, 0)
    elif reverse:
        # P2 -> P1 R2 F328 stalled before the R5 F2 intervention.
        from rollback_l9_ordered import HOLDS
        require(profile == 'hold' and jitter and result['load'].get('recordOrdered') and
                HOLDS.get((matches, 2, 328, 3175)) == '1', 'Wrong reverse hold fixture')
        fixtures[True, matches] = (2, 328, 3175)
    # A non-targeted R4 F722 delay before an R5 control crossed 33 steps.
    elif profile == 'hold' and target and target['round'] == 4:
        require(result['load'].get('recordOrdered'), 'R4 F722 needs a recorded second relay')
        fixtures[True, 3] = (4, 722, 2625)
    # A non-targeted R12 F460 loss in the R11 comparison required four
    # transmissions. Replay its 3200 ms retry horizon in a separate trial.
    elif profile == 'hold' and target and target['round'] == 12:
        fixtures[True, 6] = (12, 460, 3200)
    if ack:
        rd, frame, hold, delay = 2, 178, 0, result['load']['ackDelayMs']
    else:
        require((jitter, matches) in fixtures and
                (profile == 'hold' or (retry and matches in (3, 6))), 'Unexpected control length')
        rd, frame, hold = fixtures[jitter, matches]
        delay = 0
    limit = frame + 128
    for case in (baseline, result, negative):
        seat = case['seats'][receiver]
        target = seat['targetFromOriginalTx']
        load = case['load']
        if ack:
            prior = case.get('earlyAck', {})
            require(prior.get('ackLosses') == 5 and prior['fifthAckToF178Ms'] > delay and
                    prior['sameDatagram'] and prior['ackLeadMs'] < 0,
                    'Expected the joint retry after five missing ACKs and a later single loss')
        require(case['scope'] == result['scope'] and case['sha256'] == result['sha256'] and case['delay'] == 2 and
                case['matches'] == result['matches'] and load.get('backgroundJitter', False) == jitter and
                load.get('recordOrdered', False) == result['load'].get('recordOrdered', False) and
                load['profile'] == profile and load.get('sameAssemblies') and
                (not retry or len(case['ordered'][receiver].get('droppedAtFirstRelayMs', [])) ==
                 load.get('retryLosses', 3) == result['load'].get('retryLosses', 3)) and
                load['transport'] == 'Redundant' and load['witness'] and not load['keyProbe'] and
                not load['jitDump'] and not load['observer'] and
                case['wireVersion'] == (2 if case is baseline else 3) and
                case['seats'][other]['targetFromOriginalTx'] is None and target and
                target.get('requestsAfter') is None and
                (target['round'], target['frame'], target['holdMs'], target['delayMs']) == (rd, frame, hold, delay),
                'Expected identical one-way verification fixtures')
        if case is result:
            require(not any(g['round'] == rd for g in seat['hashGuards']) and not target['copiesDropped'] and
                    seat['waits'] is not None and not any(w['round'] == rd and w['mask'] & 2 for w in seat['waits']) and
                    target['verifiedEarly'] and target['recoveredBeforeTarget'] >= 16 and
                    target['copyMs'] is not None and target['requestMs'] is not None and
                    0 < target['requestMs'] <= target['copyMs'] < target['reliableMs'],
                    'Missing early copies or an observed verification wait')
            # No recorded hash wait is insufficient. An earlier input stall
            # can keep us below the guard until after the original arrives.
            require(target.get('nextBeforeOriginal', 0) > limit and
                    (target.get('guardAdvanceLeadMs') or 0) > 0,
                    'Early copies did not advance past the guard before the original')
        else:
            require(target['copyMs'] is None and not target['verifiedEarly'] and target['earlyInRound'] == 0 and
                    target.get('nextBeforeOriginal') == limit and (target.get('guardAdvanceLeadMs') or 0) < 0 and
                    any(g['round'] == rd and g['next'] == limit and g['entryVerified'] == frame-1 and
                        g['entries'] > 1 and g['pollEndSpanMs'] and g['pollEndSpanMs'] > 0 for g in seat['hashGuards']),
                    'Control did not reproduce the expected wait')
    rejected = negative['seats'][receiver]
    require(rejected['targetFromOriginalTx']['copiesDropped'] > 0 and
            any(w['round'] == rd and w['next'] == limit and w['verified'] == frame-1 and w['mask'] == 2 and w['ms'] > 0
                for w in rejected['waits'] or ()), 'Negative control did not restore a measured hash-only wait')


def check_late(control, result):
    before, after = (case['load'].get('assemblies') for case in (control, result))
    if before or after:
        require(before and after and before['NewKOF.BattleCore.dll'] != after['NewKOF.BattleCore.dll'],
                'Late-request comparison needs distinct Core builds')
    for case in (control, result):
        seat = case['seats']['p2']
        load = case['load']
        t = seat['targetFromOriginalTx']
        require(case['scope'] == result['scope'] and case['sha256'] == result['sha256'] and
                case['wireVersion'] == 3 and case['matches'] == 1 and case['delay'] == 2 and
                load['profile'] == 'hold' and load.get('transport', 'Redundant') == 'Redundant' and
                load.get('witness', True) and not any(load.get(k) for k in
                    ('keyProbe', 'jitDump', 'observer', 'backgroundJitter')) and
                case['seats']['p1']['targetFromOriginalTx'] is None and t and
                (t['round'], t['frame'], t['holdMs'], t['delayMs'], t.get('requestsAfter')) == (1, 2, 3200, 0, 131),
                'Expected the D2 F131 late-request fixture')
        require(seat['hashGuards'], 'The late request did not reach the guard')
        g = seat['hashGuards'][0]
        require((g['round'], g['next'], g['entryVerified']) == (1, 130, 1) and g['entries'] > 1 and
                g['pollEndSpanMs'] and g['pollEndSpanMs'] > 0 and g['firstEntry'] <= t['acceptedQpc'],
                'First delivered request must follow the verification stop')
        if case is result:
            require(t['copyQpc'] and t['copyQpc'] <= g['lastPoll'] < t['reliableQpc'] and
                    g['exitVerified'] >= 17 and t['recoveredBeforeTarget'] >= 16,
                    'Missing early recovery from the oldest copy')
        else:
            require(not t['copyQpc'] and t['reliableQpc'] <= g['lastPoll'] and seat['verifiedBeforeReliableRx'] == 0,
                    'L8 control unexpectedly recovered before the original')


def check_partial(control, result):
    before, after = (x['load']['assemblies'] for x in (control, result))
    require(before['NewKOF.dll'] == after['NewKOF.dll'] and before['NewKOF.BattleCore.dll'] != after['NewKOF.BattleCore.dll'],
            'Expected the same game assembly and a different pre-fix Core')
    gate = result['seats']['p2']['targetFromOriginalTx']['resumeFrame']
    hold = {200: 4500, 244: 5000}[gate]
    for case, last in ((control, 114), (result, 129)):
        seat, load = case['seats']['p2'], case['load']
        t = seat['targetFromOriginalTx']
        require(case['scope'] == result['scope'] and case['wireVersion'] == 3 and
                case['matches'] == 1 and case['delay'] == 2 and load['transport'] == 'Redundant' and
                load['profile'] == 'hold' and load['witness'] and
                not any(load.get(k) for k in ('keyProbe', 'jitDump', 'observer', 'backgroundJitter')) and
                case['seats']['p1']['targetFromOriginalTx'] is None and t and t.get('clipped', 0) > 0 and
                (t['round'], t['frame'], t['holdMs'], t['delayMs'], t.get('resumeFrame')) == (1, 2, hold, 0, gate),
                'Expected matching F2 holds with partial replies')
        require(t['verifiedEarly'] and t['recoveredBeforeTarget'] == last-1 and
                any(g['round'] == 1 and g['next'] == last+129 and g['entryVerified'] == last and
                    g['entries'] > 1 and g['pollEndSpanMs'] and g['pollEndSpanMs'] > 0 for g in seat['hashGuards']) and
                any(w['round'] == 1 and w['next'] == last+129 and w['verified'] == last and w['mask'] & 2
                    for w in seat['waits'] or ()), 'Did not exhaust the expected receipt range at the 128-frame guard')
        copy = t['copy115Ms']
        if case is result:
            require(copy and t['resumeMs'] <= copy < t['reliableMs'], 'F115 did not recover in the remaining slots')
        else:
            require(not copy or copy >= t['reliableMs'], 'Unexpected early F115 in the pre-fix control')
        if gate == 244:
            if case is result:
                request = t.get('queuedRequestMs', t['retryMs'])
                require(request is not None and t['replied'][:15] == list(range(115, 130)) and
                        request <= t['replyMs'] <= copy, 'Missing the live F115-129 response')
            else:
                require(not t['replied'], 'Pre-fix control unexpectedly answered a retired start')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('run', type=Path)
    parser.add_argument('--baseline', type=Path)
    parser.add_argument('--without-copies', type=Path)
    parser.add_argument('--late-control', type=Path, help='Compare the D2 F131 gate with the unmodified L8 sender')
    parser.add_argument('--partial-control', type=Path, help='Compare the F115 cut with the previous request logic')
    parser.add_argument('--require-thread-cpu', action='store_true')
    parser.add_argument('--require-waits', action='store_true', help='Require measured post-Poll waits and matching totals')
    parser.add_argument('--check-first-jit', action='store_true',
                        help='Require less than one 60 Hz period in main-thread JIT at each first step')
    parser.add_argument('--out', type=Path)
    args = parser.parse_args()
    raw, result = audit(args.run)
    if args.require_waits:
        require(all(s['waits'] is not None for s in result['seats'].values()), 'Missing post-Poll wait trace')
    if args.require_thread_cpu:
        for name, seat in result['seats'].items():
            require(seat['cpuSamples'] == seat['updatesMs']['n'] and seat['firstStep']['threadCpuMs'] is not None,
                    f'{name}: missing main thread CPU timing')
    if args.check_first_jit:
        for name, seat in result['seats'].items():
            ms = seat['firstStep']['jitMs']
            require(ms is not None and 0 <= ms < 1000/60, f'{name}: first-step JIT {ms} ms')
    result.update(strictIdleVerified=False, baselineBytesMatched=None)
    if args.baseline:
        prior, baseline = audit(args.baseline)
        require(args.baseline.resolve() != args.run.resolve() and baseline['gameBuild'] == f'{L7_BUILD:08X}' and
                baseline['wireVersion'] == 2 and result['wireVersion'] == 3 and
                baseline['scope'] == result['scope'] and prior == raw, 'Expected a distinct L7 control with byte-identical frames')
        for seat in SEATS:
            require(all(result['seats'][seat][k] == baseline['seats'][seat][k] for k in ('debug', 'witness')),
                    f'{seat}: control and candidate peer settings differ')
        result.update(baselineBytesMatched=True, baseline=baseline)
    if args.without_copies:
        require(args.baseline, 'A negative control also needs an L7 baseline')
        _, negative = audit(args.without_copies)
        check_recovery(baseline, result, negative)
        result.update(negativeControl=negative, recoveryVerified=True)
    if args.late_control:
        prior, control = audit(args.late_control)
        require(prior == raw, 'Late control differs from candidate')
        check_late(control, result)
        result.update(lateControl=control, lateRecoveryVerified=True)
    if args.partial_control:
        prior, control = audit(args.partial_control)
        require(prior == raw, 'Partial reply control differs from candidate')
        check_partial(control, result)
        result.update(partialControl=control, partialRecoveryVerified=True)
    text = json.dumps(result, indent=2, allow_nan=False)
    if args.out:
        with args.out.open('x', encoding='utf8') as stream:
            print(text, file=stream)
    print(text)
