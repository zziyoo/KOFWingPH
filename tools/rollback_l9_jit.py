"""Linux x64 .NET 8 jitdump probe. Count main-thread load records, not compile durations."""
import argparse
import json
from pathlib import Path
import struct

from rollback_l3_summary import require, rows

# Only methods the startup path deliberately runs before Ready.
PREPARED = ('MatchSession::OnFrameCommitted(', 'MatchSession::StepExact(', 'FighterVisual::ObserveFrame(',
            'ProjectileVisualLayer::Observe(', 'BattleScene::ObserveConfirmedPose(',
            'BattleScene::ObserveBodies(', 'TickTrace::Write(', 'String::JoinCore(',
            'Number::FormatFixed(')


def loads(path, pid):
    data = path.read_bytes()
    magic, version, offset, machine, _, owner = struct.unpack_from('<IIIIII', data)
    require((magic, version, machine, owner) == (0x4a695444, 1, 62, pid), f'Unexpected jitdump header in {path}')
    while offset < len(data):
        op, size, timestamp = struct.unpack_from('<IIQ', data, offset)
        end = offset + size
        require(size >= 16 and end <= len(data), 'Truncated record')
        if op == 0:  # JIT_CODE_LOAD, including runtime stubs
            process, thread = struct.unpack_from('<II', data, offset + 16)
            if process == thread == pid:
                start = offset + 56
                yield timestamp, data[start:data.index(b'\0', start, end)].decode()
        offset = end


def examine(folder, check, verbose):
    for seat, role in (('p1', 'host'), ('p2', 'join')):
        pid = int((folder/(role+'.pid')).read_text())
        entries = list(loads(folder/f'jit-{pid}.dump', pid))
        samples = list(rows(folder/seat/'ticks.csv'))
        first = next(i for i, t in enumerate(samples) if int(t['next']) > 0)
        require(entries and first + 1 < len(samples), 'Incomplete startup trace')
        # A truncated dump with a single early record would otherwise pass
        # simply because it has no names in either measured interval.
        start = int(samples[first]['qpc'])
        second = samples[first+1]
        end = int(second['qpc']) + round(float(second['updateMs'])*10**6)
        require(min(ts for ts, _ in entries) < start < end < max(ts for ts, _ in entries),
                f'{seat}: main-thread loads do not bracket the measured updates')
        if check:
            witness = json.loads((folder/seat/'report.json').read_text(encoding='utf-8-sig'))['witness']
            expected = [m for m in PREPARED if witness or not m.startswith('MatchSession::StepExact(')]
            absent = [m for m in expected if not any(ts < start and m in n for ts, n in entries)]
            require(not absent, f'{seat}: no earlier main-thread load for {absent}')
        for t in samples[first:first+2]:
            require(int(t['qpcHz']) == 10**9 and t['round'] == '1', 'Unexpected trace clock or round')
            start = int(t['qpc'])
            end = start + round(float(t['updateMs'])*10**6)
            names = [name for ts, name in entries if start <= ts <= end]
            missed = [m for m in PREPARED if any(m in n for n in names)]
            print(folder.name, seat, 'entry', t['entryNext'], 'loads', len(names),
                  'mainJitMs', t['jitMs'], 'late', ','.join(missed) or '-')
            if verbose:
                for name in names:
                    print(' ', name)
            if check:
                require(not missed, f'{seat}: first-use work left in the measured update: {missed}')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('run', type=Path)
    parser.add_argument('--check', action='store_true', help='Require earlier loads and reject late loads of selected methods')
    parser.add_argument('--verbose', action='store_true')
    args = parser.parse_args()
    examine(args.run, args.check, args.verbose)
