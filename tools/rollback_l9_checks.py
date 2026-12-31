"""Check fail-closed cases and challenge the auditor on disposable copies of an actual run."""
import argparse
from copy import deepcopy
import csv
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory

from rollback_l3_summary import require, rows
from rollback_l8_audit import SEATS, audit, check_recovery


def challenge_controls(receipt):
    """A causal comparison must use the very same candidate for the copy-loss control."""
    case = json.loads(receipt.read_text())
    baseline, negative = case['baseline'], case['negativeControl']
    check_recovery(baseline, case, negative)
    for label, alter in (
            ('assembly', lambda c: c['load']['assemblies'].update({'NewKOF.dll': '0' * 64})),
            ('profile', lambda c: c['load'].update(profile='clean')),
            ('wait cause', lambda c: c['seats']['p2']['waits'].clear())):
        altered = deepcopy(negative)
        alter(altered)
        try:
            check_recovery(baseline, case, altered)
        except ValueError as exc:
            print('rejected control', label, exc)
        else:
            raise ValueError(f'Accepted mismatched negative control: {label}')


def no_seal(folder):
    for seat in SEATS:
        base = folder/seat
        require(not (base/'report.json').exists() and not any(t['op'] == 'Seal' for t in rows(base/'wire.csv')),
                f'{base}: failed session sealed or reported success')


def mixed_versions(folder):
    no_seal(folder)
    for seat, log in zip(SEATS, ('host.txt', 'join.txt')):
        require('Incompatible wire version.' in (folder/log).read_text() and
                not list(rows(folder/seat/'frames.csv')), f'{folder}: missing version rejection')


def bad_copy(folder):
    no_seal(folder)
    wire = list(rows(folder/'p1/wire.csv'))
    incoming = [r for r in wire if r['dir'] == 'rx' and r['round'] == '1' and
                r['frame'] == '48' and r['op'] in ('HashCopy', 'Hash')]
    require([(r['op'], r['channel']) for r in incoming] == [('HashCopy', '1')], 'Unexpected F48 receipt')
    local, = [r['value'] for r in wire if r['dir'] == 'tx' and r['op'] == 'Hash' and r['frame'] == '48']
    peer = incoming[0]['value']
    require(int(local, 16) ^ int(peer, 16) == 1 and
            f'Desync at frame 48: local {local}, peer {peer}.' in (folder/'host.txt').read_text(),
            'Expected the deliberate one-bit mismatch on the copy')


def challenge(source):
    # A successful hold must include an early copy and at least one replay.
    _, reference = audit(source)
    require(reference['wireVersion'] == 3 and reference['seats']['p2']['verifiedBeforeReliableRx'] > 0,
            'Use a candidate P1 -> P2 hold with early recovery')
    with TemporaryDirectory() as d:
        target = Path(d)/'proof'
        shutil.copytree(source, target, ignore=shutil.ignore_patterns('*.dump', '*.map', '*.log', '*.txt'))
        def reject(seat, file, predicate, why, mutate=None):
            name = f'{seat}/{file}.csv'
            path = target/name
            data = list(rows(path))
            idx = next(i for i, row in enumerate(data) if predicate(row))
            columns = list(data[0])
            if mutate:
                mutate(data[idx])
            else:
                data.pop(idx)
            with path.open('w', encoding='utf8', newline='') as f:
                writer = csv.DictWriter(f, fieldnames=columns, lineterminator='\n')
                writer.writeheader()
                writer.writerows(data)
            try:
                audit(target)
            except ValueError as exc:
                require(why in str(exc), f'{name}: wrong rejection: {exc}')
            else:
                raise ValueError(f'{name}: altered trace accepted')
            finally:
                shutil.copyfile(source/name, path)
            print('rejected', name, why)

        def flip(row):
            row['value'] = f"{int(row['value'], 16)^1:016X}"
        reject('p2', 'wire', lambda r: r['op'] == 'HashCopy' and r['dir'] == 'rx', 'wrong copy', flip)
        reject('p1', 'wire', lambda r: r['op'] == 'InputBundle' and r['dir'] == 'tx', 'incorrect input', flip)
        reject('p2', 'wire', lambda r: r['op'] == 'Hash' and r['dir'] == 'rx', 'incomplete or reordered controls')
        reject('p1', 'advances', lambda r: r['sample'] == '20', 'mistimed advance')
        reject('p2', 'commits', lambda r: r['frame'] == '48', 'missing confirmation calls')
        reject('p1', 'feedback', lambda r: True, 'Edge count mismatch')
        reject('p1', 'ticks', lambda r: r['entryNext'] == '20' or int(r['next']) > 20, 'invalid post-poll wait',
               lambda r: r.update(waitMask='2'))
        seat = next(s for s in SEATS if list(rows(source/s/'batches.csv')))
        reject(seat, 'batches', lambda r: True, 'bad replay span')
        audit(target)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('hold', type=Path)
    parser.add_argument('bad_copy', type=Path)
    parser.add_argument('mixed_versions', type=Path)
    parser.add_argument('--controls', type=Path, help='JSON result of a successful three-way audit')
    args = parser.parse_args()
    if args.controls:
        challenge_controls(args.controls)
    mixed_versions(args.mixed_versions)
    bad_copy(args.bad_copy)
    challenge(args.hold)
    print('Mixed versions, bad F48 copy and eight evidence mutations rejected')
