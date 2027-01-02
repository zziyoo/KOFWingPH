"""Loopback-only loss fixture for uncompressed, checksum-free Godot ENet.

Host listens on PORT and guest joins PORT+1. Start with an empty evidence
directory, wait for shaper.json, then touch finish after both peers stop.
By default isolate P1 -> P2 R1 F2 ch0 reliable Hash until 2265 ms after
first observation. Drop earlier copies and release the newest original
command with its original ENet timestamp. --once drops only the first copy.
--retry N drops the first N attempts. Only a real ENet retry can fill the gap.
--ack-losses N also removes N F2 ACKs in the isolated R2 F178 --once comparison.
--outage removes every reliable R1 F2 attempt to exercise an expected timeout.
--delay-ms adds fixed delay to both directions, including the release.
--requests-after F drops reverse HashRequest commands until observing the
ordered Hash for frame F. Other commands in the same datagram still pass.
--partial-reply [F] clips HashCopy from F115 until observing ordered
F200 (in flight) or F244 (the overlapping F114 has left the sender).
--stall-input FPS also removes the first six unsequenced input bundles
covering F200 or F1074. FPS records the sender cap set by the pair driver.
--sweep-input removes F886 covers through the datagram containing F905.
Times are local perf_counter seconds. A relay send is not a peer receipt.
"""
import argparse
import heapq
import json
from pathlib import Path
import select
import socket
import struct
import sys
from time import perf_counter

# ENet protocol command header + fixed fields, then any variable payload.
SIZE = (0, 8, 48, 44, 8, 4, 6, 8, 24, 8, 12, 16, 24)
LENGTH_OFFSET = {6: 4, 7: 6, 8: 6, 9: 6, 12: 6}
LOOPBACK = '127.0.0.1'
# Observed loss controls only. (round, frame) -> (matches, receiver).
RETRY_TARGETS = {(5, 2): (3, '2'), (11, 536): (6, '2'), (5, 284): (3, '1')}


def commands(data):
    if len(data) < 2 or data[0] & 0x40:
        raise ValueError('Short or compressed ENet datagram')
    pos = 4 if data[0] & 0x80 else 2
    if pos >= len(data):
        raise ValueError('Empty ENet datagram')
    header, parts = data[:pos], []
    while pos < len(data):
        op = data[pos] & 15
        if not 0 < op < len(SIZE) or pos + SIZE[op] > len(data):
            raise ValueError(f'Unknown or short ENet command {op} at {pos}')
        end = pos + SIZE[op]
        if op in LENGTH_OFFSET:
            end += struct.unpack_from('!H', data, pos + LENGTH_OFFSET[op])[0]
        if end > len(data):
            raise ValueError('Short ENet payload')
        parts.append(data[pos:end])
        pos = end
    return header, parts


def describe(cmd):
    op, channel, seq = struct.unpack_from('!BBH', cmd)
    op &= 15
    if op == 1:
        return f'ack ch{channel} #{int.from_bytes(cmd[4:6], "big")}'
    payload = cmd[SIZE[op]:]
    label = f'enet{op} ch{channel} #{seq}'
    if len(payload) >= 9 and payload[:2] == b'NK':
        frame = int.from_bytes(payload[5:9], 'little')
        label += f' v{payload[2]} op{payload[3]} R{payload[4]} F{frame}'
    return label


class Relay:
    def __init__(self, args):
        self.a = args
        self.targets = {seat: dict(attempts=[]) for seat in (1, 2)
                        if args.to in ('both', str(seat))}
        self.counts = {seat: dict(received=0, forwarded=0, split=0, dropped=0) for seat in (1, 2)}
        self.flight = []
        self.pending = {}
        self.serial = 0
        self.early = None
        self.outage = getattr(args, 'outage', False)
        if getattr(args, 'ack_losses', None):
            from rollback_l9_ack import EarlierHash
            self.early = EarlierHash(args.ack_losses)

    def queue(self, due, seat, data):
        self.serial += 1
        heapq.heappush(self.flight, (due, self.serial, seat, data))
        if self.early:
            self.early.enqueued(self.serial)

    def receive(self, seat, data, now):
        counts = self.counts[seat]
        counts['received'] += 1
        header, parts = commands(data)
        kept = []
        for cmd in parts:
            if self.early and self.early.drop(seat, header, cmd, now, counts['received']):
                continue
            other = self.targets.get(3 - seat)
            if cmd[:2] == b'\x01\x00' and other and other.get('sequence') == int.from_bytes(cmd[4:6], 'big'):
                other.setdefault('ackS', now)
            if self.a.requests_after is not None:
                if (seat in self.targets and len(cmd) == 23 and cmd[:2] == b'\x86\x00'
                        and cmd[6:10] == b'NK\x03\x06' and cmd[10] == self.a.round
                        and int.from_bytes(cmd[11:15], 'little') == self.a.requests_after):
                    self.targets[seat].setdefault('gateS', now)
                if (other and len(cmd) == 17 and cmd[:2] == b'\x49\x01'
                        and cmd[8:12] == b'NK\x03\x0a' and cmd[12] == self.a.round):
                    if 'gateS' not in other:
                        other['requestsDropped'] = other.get('requestsDropped', 0) + 1
                        continue
                    other.setdefault('requestS', now)
            if (self.a.partial_reply and seat in self.targets and len(cmd) == 23 and
                    cmd[:2] == b'\x86\x00' and cmd[6:10] == b'NK\x03\x06' and cmd[10] == self.a.round and
                    int.from_bytes(cmd[11:15], 'little') == self.a.partial_reply):
                self.targets[seat].setdefault('resumeS', now)
            # Suppress only unsequenced HashCopy, never inputs. For the
            # partial-reply control deliver through F114, then resume on
            # observing the selected ordered command from this sender.
            if (seat in self.targets and len(cmd) == 25 and
                    cmd[:2] == b'\x49\x01' and cmd[8:12] == b'NK\x03\x0b' and cmd[12] == self.a.round):
                target = self.targets[seat]
                if self.a.drop_copies:
                    target['copiesDropped'] = target.get('copiesDropped', 0) + 1
                    continue
                if self.a.partial_reply and 'resumeS' not in target and int.from_bytes(cmd[13:17], 'little') >= 115:
                    target['clipped'] = target.get('clipped', 0) + 1
                    target.setdefault('clipS', now)
                    continue
            if ((self.a.stall_input or self.a.sweep_input) and seat in self.targets and len(cmd) == 25 and
                    cmd[:2] == b'\x49\x01' and cmd[8:10] == b'NK' and cmd[10] in (2, 3)
                    and cmd[11] == 9 and cmd[12] == self.a.round):
                frame = int.from_bytes(cmd[13:17], 'little')
                target = self.targets[seat]
                if self.a.sweep_input and frame == 905:
                    # With D2 and both W8 windows exhausted at F886 the
                    # sender can produce inputs through F905. Let that
                    # command pass. Resume F886 covers from the NEXT packet.
                    target.setdefault('sweepMarker', dict(at=now, datagram=counts['received'],
                                      group=int.from_bytes(cmd[4:6], 'big'), bits=int.from_bytes(cmd[17:], 'little')))
                if self.a.frame <= frame < self.a.frame + 4:
                    covers = target.setdefault('inputCovers', [])
                    if self.a.sweep_input:
                        drop = 'sweepMarker' not in target or target['sweepMarker']['datagram'] == counts['received']
                    else:
                        drop = len(covers) < 6
                    covers.append(dict(at=now, frame=frame, dropped=drop, datagram=counts['received'],
                                       version=cmd[10], group=int.from_bytes(cmd[4:6], 'big'),
                                       bits=int.from_bytes(cmd[17:], 'little')))
                    if drop:
                        continue
            # Match only SEND_RELIABLE | ACKNOWLEDGE, ch0, 17-byte NK Hash.
            if (seat not in self.targets or len(cmd) != 23 or cmd[:2] != b'\x86\x00'
                    or cmd[6:8] != b'NK' or cmd[8] not in (2, 3) or cmd[9] != 6
                    or cmd[10] != self.a.round or int.from_bytes(cmd[11:15], 'little') != self.a.frame):
                kept.append(cmd)
                continue
            target = self.targets[seat]
            seq = int.from_bytes(cmd[2:4], 'big')
            value = f'{int.from_bytes(cmd[15:], "little"):016X}'
            if not target['attempts']:
                target.update(sequence=seq, hash=value, version=cmd[8], firstS=now)
            if (target['sequence'], target['hash'], target['version']) != (seq, value, cmd[8]):
                raise ValueError('Conflicting reliable Hash identity')
            event = dict(datagram=counts['received'], arrivalS=now, bytes=len(data),
                         coalesced=[describe(c) for c in parts if c is not cmd])
            target['attempts'].append(event)
            deadline = target['firstS'] + self.a.hold_ms / 1000
            losses = self.a.retry or int(self.a.once)
            if self.outage or len(target['attempts']) <= losses:
                event['action'] = 'drop'
            elif not losses and now < deadline:
                if seat not in self.pending:
                    self.queue(deadline + self.a.delay_ms / 1000, seat, None)
                else:
                    self.pending[seat][1]['action'] = 'drop'
                event['action'] = 'hold'
                self.pending[seat] = header + cmd, event
            else:
                event['action'] = 'pass'
                target.setdefault('passS', now)
                if self.early:
                    self.early.forward.append(event)
                kept.append(cmd)
        # Original command bytes, ordering and ACKs survive even on aggregates.
        if kept:
            counts['split'] += int(len(kept) != len(parts))
            self.queue(now + self.a.delay_ms / 1000, seat,
                       data if len(kept) == len(parts) else header + b''.join(kept))
        else:
            counts['dropped'] += 1

    def drain(self, now, send):
        while self.flight and self.flight[0][0] <= now:
            due, serial, seat, data = heapq.heappop(self.flight)
            if data is None:
                data, event = self.pending.pop(seat)
                event.update(action='release', dueS=due, releaseS=now)
            records = self.early.pending.pop(serial, None) if self.early else None
            if records:
                start = perf_counter()
            send(seat, data)
            if records:
                end = perf_counter()
                for record in records:
                    record.update(beforeSend=start, sent=end)
            self.counts[seat]['forwarded'] += 1

    def save(self, done):
        a = self.a
        verified = all('ackS' in t and ('passS' in t or any(e['action'] == 'release' for e in t['attempts']))
                       for t in self.targets.values())
        mode = 'retry' if a.retry else 'once' if a.once else 'hold'
        if self.outage:
            mode = 'outage'
        info = dict(profile='hash-' + mode, round=a.round, frame=a.frame, requestsAfter=a.requests_after,
                    partialReply=bool(a.partial_reply), resumeFrame=a.partial_reply,
                    holdMs=a.hold_ms if mode == 'hold' else 0, delayMs=a.delay_ms, targets=self.targets,
                    toHost=self.counts[1], toGuest=self.counts[2], done=done, ackObserved=verified)
        if a.stall_input:
            info['stallSenderFps'] = a.stall_input
        if a.sweep_input:
            info['sweepInput'] = True
        if a.retry:
            info['retryLosses'] = a.retry
        if self.early:
            info.update(earlyHash=self.early.record, ackLosses=self.early.losses)
        (a.folder / 'shaper.json').write_text(json.dumps(info, indent=2) + '\n', encoding='utf8')
        if done and a.drop_copies and not all(t.get('copiesDropped') for t in self.targets.values()):
            raise ValueError('No fallback copies dropped')
        if done and a.partial_reply and not all(t.get('clipped') and 'resumeS' in t and
                                               t['firstS'] <= t['clipS'] < t['resumeS'] for t in self.targets.values()):
            raise ValueError('Incomplete partial reply intervention')
        if done and a.requests_after is not None and not all(
                t.get('requestsDropped') and 'requestS' in t and t['firstS'] <= t['gateS'] <= t['requestS']
                for t in self.targets.values()):
            raise ValueError('Request gate did not both block and admit requests')
        if done and self.outage:
            t = self.targets[2]
            if 'ackS' in t or len(t['attempts']) < 2 or any(e['action'] != 'drop' for e in t['attempts']):
                raise ValueError('Expected an unacknowledged R1 F2 outage with retries')
        elif done and not verified:
            raise ValueError('Target or corresponding ENet ACK missing. See shaper.json')


def run(a):
    a.folder.mkdir(parents=True, exist_ok=True)
    stop = a.folder / 'finish'
    if stop.exists() or (a.folder / 'shaper.json').exists():
        raise ValueError('Use a fresh evidence directory')
    r = Relay(a)
    address = {1: (LOOPBACK, a.port)}
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as udp:
        udp.bind((LOOPBACK, a.port + 1))
        udp.setblocking(False)
        r.save(False)
        check = perf_counter()
        while True:
            now = perf_counter()
            if now >= check:
                if stop.exists():
                    break
                check = now + .1
            r.drain(now, lambda seat, data: udp.sendto(data, address[seat]))
            timeout = min(.05, max(0., r.flight[0][0] - now)) if r.flight else .05
            if not select.select([udp], [], [], timeout)[0]:
                continue
            try:
                data, source = udp.recvfrom(65535)
            except (ConnectionResetError, BlockingIOError):
                continue
            if source[0] != LOOPBACK:
                continue
            if source != address[1]:
                address.setdefault(2, source)
            if len(address) == 2 and source in address.values():
                r.receive(2 if source == address[1] else 1, data, perf_counter())
        r.save(True)


def self_test():
    # A fake Hash marker inside a different payload and the actual secondary
    # Hash must both pass. The original ACK must not be replayed on release.
    h = b'\x80\x00\x02\x90'
    ack = bytes.fromhex('0100001000100290')
    for version in (2, 3):
        body = struct.pack('<2sBBBIQ', b'NK', version, 6, 1, 2, 123)
        hashed = bytes.fromhex('860000100011') + body
        backup = bytes.fromhex('860100100011') + body
        other = bytes.fromhex('4901000000060012') + b'0' + body
        args = argparse.Namespace(to='both', frame=2, round=1, hold_ms=2400, delay_ms=0, once=False,
                                  drop_copies=False, requests_after=None, partial_reply=False,
                                  stall_input=None, sweep_input=False, retry=False)
        r, sent = Relay(args), []
        def send(seat, data):
            sent.append((seat, data))
        r.receive(2, h + ack + hashed + other + backup, 0.)
        r.receive(1, h + hashed, .1)
        retry = b'\x80\x00\x03\x01' + hashed
        r.receive(2, retry, 1.)
        r.drain(2.399, send)
        assert sent == [(2, h + ack + other + backup)]
        r.drain(2.5, send)
        assert sent[1:] == [(2, retry), (1, h + hashed)]
        r.receive(1, b'\x00\x00' + ack, 2.6)
        assert r.targets[2]['ackS'] == 2.6
        args.once = True
        r, sent = Relay(args), []
        r.receive(2, h + hashed, 0.)
        r.receive(2, retry, .2)
        r.drain(.2, send)
        assert sent == [(2, retry)]
        for losses in (3, 4):
            args.once, args.retry = False, losses
            r, sent = Relay(args), []
            times = (0., .2, .6, 1.4, 2.8, 4.8)
            for now in times[:losses+2]:
                r.receive(2, h + ack + hashed + other, now)
                r.drain(now, send)
            assert sent == [(2, h + ack + other)]*losses + [(2, h + ack + hashed + other)]*2
            assert [a['action'] for a in r.targets[2]['attempts']] == ['drop']*losses+['pass']*2
            assert not r.pending and r.targets[2]['passS'] == times[losses]
            # An actual R5 F284 gap was in the other direction. The
            # paired command and the opposite stream must survive.
            rev = argparse.Namespace(**vars(args))
            rev.to, rev.round, rev.frame = '1', 5, 284
            r, sent = Relay(rev), []
            f284 = hashed[:6] + struct.pack('<2sBBBIQ', b'NK', version, 6, 5, 284, 123)
            for now in times[:losses+1]:
                r.receive(2, h + f284, now)
                r.receive(1, h + f284 + hashed, now)
                r.drain(now, send)
            assert sent == [(2, h + f284), (1, h + hashed)]*losses + [(2, h + f284), (1, h + f284 + hashed)]
            assert not r.pending and set(r.targets) == {1} and r.targets[1]['passS'] == times[losses]
        # Long after the normal timed release, a permanent outage must
        # still drop only the chosen command. Never drop its neighbours.
        cfg = argparse.Namespace(**vars(args))
        cfg.to, cfg.retry, cfg.outage = '2', False, True
        r, sent = Relay(cfg), []
        for i in range(10):
            r.receive(2, h + hashed + other, float(i))
            r.receive(1, h + hashed, float(i))
            r.drain(i+.1, send)
        assert sent == [(2, h + other), (1, h + hashed)] * 10
        assert not r.pending and all(e['action'] == 'drop' for e in r.targets[2]['attempts'])
        # The earlier hash and unrelated ACKs must survive. One packet
        # may carry both the old command and the later command's retry.
        for losses in (4, 5):
            cfg = argparse.Namespace(**vars(args))
            cfg.to, cfg.retry, cfg.once, cfg.ack_losses = '2', None, True, losses
            cfg.round, cfg.frame, cfg.delay_ms = 2, 178, 65
            r, sent = Relay(cfg), []
            early = hashed[:10] + bytes([2]) + hashed[11:]
            late = bytes.fromhex('860000C00011') + struct.pack('<2sBBBIQ', b'NK', version, 6, 2, 178, 321)
            unrelated = bytes.fromhex('0100000F000F0290')
            for i in range(losses):
                r.receive(2, h + early + (late if not i else b''), i)
                r.receive(1, h + ack + (unrelated if i else b''), i+.1)
            r.receive(2, h + early + late, losses)
            r.receive(1, h + ack + unrelated, losses+.1)
            r.drain(.064, send)
            assert not sent
            r.drain(losses+.2, send)
            assert sent == ([(2, h + early)] + [(2, h + early), (1, h + unrelated)]*(losses-1) +
                            [(2, h + early + late), (1, h + ack + unrelated)])
            assert not r.early.pending and [a['dropped'] for a in r.early.record['acks']] == [True]*losses+[False]
            assert 'sent' not in r.targets[2]['attempts'][0]
            assert r.targets[2]['attempts'][1]['sent'] == r.early.record['transmissions'][-1]['sent']
    args.retry, args.once, args.drop_copies = False, True, True
    r, sent = Relay(args), []
    copy = bytes.fromhex('4901000000060011') + body[:3] + bytes([11]) + body[4:]
    r.receive(2, h + copy + ack + other, .1)
    r.drain(.2, send)
    assert sent == [(2, h + ack + other)] and r.targets[2]['copiesDropped'] == 1
    # Do not drop the input or the ACK bundled with the blocked request.
    # A same-frame hash on the wrong channel cannot open the gate.
    args.to, args.once, args.drop_copies, args.requests_after = '2', False, False, 131
    r, sent = Relay(args), []
    request = bytes.fromhex('4901000000060009') + struct.pack('<2sBBBI', b'NK', 3, 10, 1, 2)
    bundle = bytes.fromhex('4901000000070011') + body[:3] + bytes([9]) + body[4:]
    gate = bytes.fromhex('860000920011') + struct.pack('<2sBBBIQ', b'NK', 3, 6, 1, 131, 123)
    r.receive(2, h + hashed, 0.)
    r.receive(1, h + ack + request + bundle, .1)
    r.receive(2, h + gate[:1] + b'\x01' + gate[2:], .2)
    r.receive(1, h + request, .3)
    r.receive(2, h + gate, .4)
    r.receive(1, h + request + bundle, .5)
    r.drain(.6, send)
    assert [data for seat, data in sent if seat == 1] == [h + ack + bundle, h + request + bundle]
    assert r.targets[2]['requestsDropped'] == 2 and r.targets[2]['gateS'] == .4
    assert r.targets[2]['requestS'] == .5
    args.requests_after = None
    def at(command, f):
        return command[:-12] + f.to_bytes(4, 'little') + command[-8:]
    partial = at(copy, 114) + at(copy, 115) + at(copy, 129)
    for resume in (200, 244):
        args.partial_reply = resume
        r, sent = Relay(args), []
        r.receive(2, h + partial + bundle + ack, .1)
        r.receive(2, h + at(hashed, resume-1) + at(copy, 115), .2)
        r.receive(2, h + at(hashed, resume) + at(copy, 115), .3)
        r.drain(.4, send)
        assert sent == [(2, h + at(copy, 114) + bundle + ack), (2, h + at(hashed, resume-1)),
                        (2, h + at(hashed, resume) + at(copy, 115))]
        assert r.targets[2]['clipped'] == 3 and r.targets[2]['resumeS'] == .3
    args.partial_reply, args.stall_input = None, 15
    r, sent = Relay(args), []
    near = at(bundle, 1) + at(bundle, 6) + copy + request + ack
    missing = b''.join(at(bundle, f) for f in (2, 3, 4, 5, 3, 5))
    r.receive(1, h + bundle, .1)
    r.receive(2, h + near + missing + bundle, .2)
    r.drain(.3, send)
    assert sent == [(1, h + bundle), (2, h + near + bundle)]
    assert [c['dropped'] for c in r.targets[2]['inputCovers']] == [True]*6 + [False]
    args.stall_input, args.sweep_input, args.frame, args.to = None, True, 886, '1'
    r, sent = Relay(args), []
    gap, last = at(bundle, 886), at(bundle, 905)
    r.receive(1, h + gap + ack, .1)
    r.receive(2, h + last + gap, .2)
    r.receive(1, h + gap + last + gap + copy, .3)
    r.receive(1, h + gap + last, .4)
    r.drain(.5, send)
    assert sent == [(1, h + ack), (2, h + last + gap), (1, h + last + copy), (1, h + gap + last)]
    assert r.targets[1]['sweepMarker']['datagram'] == 2
    assert [c['dropped'] for c in r.targets[1]['inputCovers']] == [True, True, True, False]
    print('PASS v2/v3 direction, aggregation, ACK, retry, backup, 3/4 losses, 4/5 ACKs, outage, request, reply and input controls')


if __name__ == '__main__':
    if sys.argv[1:] == ['--self-test']:
        self_test()
    else:
        p = argparse.ArgumentParser(description=__doc__)
        p.add_argument('port', type=int)
        p.add_argument('folder', type=Path)
        p.add_argument('--round', type=int, default=1)
        p.add_argument('--frame', type=int, default=2)
        p.add_argument('--to', choices=['1', '2', 'both'], default='2')
        p.add_argument('--delay-ms', type=float, default=0)
        p.add_argument('--drop-copies', action='store_true')
        p.add_argument('--ack-losses', type=int, choices=(4, 5))
        p.add_argument('--stall-input', type=int, choices=(12, 15, 60))
        p.add_argument('--sweep-input', action='store_true')
        p.add_argument('--requests-after', type=int)
        p.add_argument('--partial-reply', type=int, nargs='?', choices=(200, 244), const=200)
        mode = p.add_mutually_exclusive_group()
        mode.add_argument('--hold-ms', type=float, default=2265)
        mode.add_argument('--once', action='store_true')
        mode.add_argument('--outage', action='store_true')
        mode.add_argument('--retry', type=int, choices=(3, 4))
        args = p.parse_args()
        if args.outage and ((args.to, args.round, args.frame, args.delay_ms) != ('2', 1, 2, 0) or
                            args.stall_input or args.sweep_input or args.requests_after is not None or args.partial_reply):
            p.error('Use --outage only for P1 to P2 R1 F2')
        if args.ack_losses:
            from rollback_l9_ack import settings
            if not args.once:
                p.error('Use --ack-losses with --once only')
            settings(args)
        if args.retry and (RETRY_TARGETS.get((args.round, args.frame), (0, None))[1] != args.to
                           or args.delay_ms or args.stall_input or args.sweep_input
                           or args.requests_after is not None or args.partial_reply):
            p.error('Use --retry only for P1 to P2 R5 F2 or R11 F536, or P2 to P1 R5 F284')
        if not (1024 <= args.port < 65535 and 1 <= args.round <= 250 and 0 <= args.frame <= 1000000
                and 0 <= args.hold_ms <= 8000 and 0 <= args.delay_ms <= 500):
            p.error('Invalid loopback fixture settings')
        if args.requests_after is not None and (args.once or args.drop_copies or args.to == 'both'
                or not args.frame < args.requests_after <= 1000000):
            p.error('Use the request gate with a single direction, later frame and held originals')
        if args.partial_reply and (args.once or args.drop_copies or args.requests_after is not None or
                (args.to, args.round, args.frame, args.delay_ms) != ('2', 1, 2, 0) or
                args.hold_ms != {200: 4500, 244: 5000}[args.partial_reply]):
            p.error('Use a one-way R1 F2 hold of 4500 ms (F200) or 5000 ms (F244)')
        if args.stall_input or args.sweep_input:
            from rollback_l9_stall import settings
            settings(args)
        run(args)
