"""Loopback-only ordered retry control, R2 F2 and F178 in one NewKOF pair.

The first hash is delivered normally. Remove just its first four or five
ACK commands, then compare a single later Hash loss on an otherwise fixed
path. No timed releases, echoes, fabricated ACKs or modified payloads.
"""
from rollback_l3_summary import require, rows


def settings(a):
    require(a.to == '2' and a.round == 2 and a.frame == 178 and
            a.ack_losses in (4, 5) and 50 <= a.delay_ms <= 90 and
            not a.stall_input and not a.sweep_input and
            a.requests_after is None and not a.partial_reply,
            'Use ACK comparison only with P1 -> P2 R2 F178 and 50..90 ms per direction')


class EarlierHash:
    def __init__(self, losses):
        self.losses = losses
        self.record = dict(transmissions=[], acks=[])
        self.forward, self.pending = [], {}

    def enqueued(self, serial):
        if self.forward:
            self.pending[serial], self.forward = self.forward, []

    def drop(self, seat, header, cmd, now, number):
        data = self.record
        if (seat == 2 and len(cmd) == 23 and cmd[:2] == b'\x86\x00' and cmd[6:8] == b'NK' and
                cmd[8] in (2, 3) and cmd[9:11] == b'\x06\x02' and int.from_bytes(cmd[11:15], 'little') == 2):
            identity = dict(sequence=int.from_bytes(cmd[2:4], 'big'), version=cmd[8],
                            value=int.from_bytes(cmd[15:], 'little'))
            if not data['transmissions']:
                data.update(identity)
            require(len(header) == 4 and all(data[k] == v for k, v in identity.items()),
                    'Expected one reliable R2 F2 command')
            event = dict(at=now, datagram=number, stamp=int.from_bytes(header[2:4], 'big'))
            data['transmissions'].append(event)
            self.forward.append(event)
        if (seat == 1 and cmd[:2] == b'\x01\x00' and
                int.from_bytes(cmd[4:6], 'big') == data.get('sequence')):
            drop = len(data['acks']) < self.losses
            event = dict(at=now, datagram=number, sequence=int.from_bytes(cmd[4:6], 'big'),
                         stamp=int.from_bytes(cmd[6:8], 'big'), dropped=drop)
            data['acks'].append(event)
            if not drop:
                self.forward.append(event)
            return drop
        return False


def inspect(folder, result, shaper, wires, hz):
    load = result['load']
    losses = load.get('ackLosses')
    require(shaper.get('ackLosses') == losses and losses in (4, 5) and 'earlyHash' in shaper and
            result['delay'] == 2 and result['matches'] == 1 and load['witness'] and
            load['transport'] == 'Redundant' and load['relayExits'] == [0] and load['display'] == 'headless' and
            not any(load.get(k) for k in ('observer', 'keyProbe', 'jitDump', 'recordEnet', 'recordOrdered',
                                          'backgroundJitter', 'stallSenderFps', 'sweepInput')) and
            not shaper['partialReply'] and shaper['requestsAfter'] is None and
            load['profile'] == 'once' and shaper['profile'] == 'hash-once' and
            (shaper['round'], shaper['frame']) == (2, 178) and set(shaper['targets']) == {'2'} and
            shaper['holdMs'] == 0 and 50 <= shaper['delayMs'] <= 90 and
            shaper['delayMs'] == load.get('ackDelayMs') and
            load.get('ackDropCopies') is bool(shaper['targets']['2'].get('copiesDropped')),
            'Missing or mixed ACK comparison')
    tx, rx = wires['p1'][0]['tx'], wires['p2'][0]['rx']
    data, target = shaper['earlyHash'], shaper['targets']['2']
    packets, acks = data['transmissions'], data['acks']
    early = 'Hash', 2, 2, data['value']
    late = 'Hash', 2, 178, int(target['hash'], 16)
    delay = shaper['delayMs']/1000
    attempts = target['attempts']
    def forwarded(event, at='at'):
        return event[at]+delay <= event.get('beforeSend', -1) <= event.get('sent', -1)
    def removed(event):
        return 'beforeSend' not in event and 'sent' not in event
    require(early in tx and early in rx and data['version'] == result['wireVersion'] and
            0 < data['sequence'] < target['sequence'] and len(packets) == len(acks) > losses and
            all(forwarded(p) for p in packets) and
            tx[early]/hz <= packets[0]['at'] and packets[0]['beforeSend'] <= rx[early]/hz < tx[late]/hz,
            'Expected R2 F2 to arrive before the F178 submission')
    require(all(a['datagram'] < b['datagram'] and a['at'] < b['at']
                for stream in (packets, acks) for a, b in zip(stream, stream[1:])) and
            all(a['stamp'] == b['stamp'] and a['beforeSend'] <= b['at'] and b['sequence'] == data['sequence'] and
                b['dropped'] is (i < losses) and (removed(b) if i < losses else forwarded(b))
                for i, (a, b) in enumerate(zip(packets, acks))),
            'Early ACK identity, order or discard count changed')
    require(len(attempts) >= 2 and [e['action'] for e in attempts] == ['drop'] + ['pass']*(len(attempts)-1)
            and target['firstS'] == attempts[0]['arrivalS'] < target['passS'] == attempts[1]['arrivalS']
            and all(a['datagram'] < b['datagram'] and a['arrivalS'] < b['arrivalS'] for a, b in zip(attempts, attempts[1:]))
            and removed(attempts[0]) and all(forwarded(e, 'arrivalS') for e in attempts[1:])
            and attempts[1]['beforeSend'] <= min(rx[late]/hz, target['ackS']),
            'Need exactly one lost F178 transmission and a real retry')
    zero = packets[0]['at']
    def ms(t):
        return round(1000*(t-zero), 4)
    fifth = packets[4]
    second = attempts[1]
    lag = target['firstS']-acks[4]['at']
    retry = target['passS']-target['firstS']
    marker = f"enet6 ch0 #{data['sequence']} v{data['version']} op6 R2 F2"
    for e in attempts:
        same = [p for p in packets if p['datagram'] == e['datagram']]
        require(bool(same) == (marker in e['coalesced']) and all(p['at'] == e['arrivalS'] for p in same),
                'Inconsistent F2 and F178 datagram records')
    joint = any(e['datagram'] == second['datagram'] for e in packets[5:])
    ticks = [r for r in rows(folder/'p1/ticks.csv') if r['round'] == '2' and
             int(r['qpc']) <= tx[late] <= int(r['qpc']) + (float(r['updateMs'])+.0001)*hz/1000]
    require(len(ticks) == 1, 'Expected one update submitting F178')
    return dict(ackLosses=losses, firstHashMs=round(1000*(rx[early]-tx[early])/hz, 4),
                earlySendMs=[ms(x['at']) for x in packets], earlyAckMs=[ms(x['at']) for x in acks],
                firstAckForwardMs=ms(acks[losses]['sent']),
                ackLeadMs=round(1000*(target['firstS']-acks[losses]['sent']), 4),
                fifthAckToF178Ms=round(1000*lag, 4), sameDatagram=joint, rttMs=float(ticks[0]['rttMs']),
                lateSentMs=ms(target['firstS']), lateRetryMs=ms(target['passS']), retryGapMs=round(1000*retry, 4),
                afterFifthMs=round(1000*(target['passS']-fifth['at']), 4))
