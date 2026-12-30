"""Reviewed one-hit controllers through the combat CLI and Godot .NET Boot."""
import argparse
import json
from pathlib import Path
import re
import subprocess
import sys
from tempfile import TemporaryDirectory

from owner_count_duel import play
from removal_duel import IMPORTER, check

from independent_fixture import independent_fixture


def actors(folder, ticks, retain):
    cmd, air, policy, _ = independent_fixture(folder, ticks, retain)
    for side in (0, 1):
        out = folder / f'actor{side}'
        subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat',
                        '--source', cmd, '--air', air, '--policy', policy,
                        '--fighter-id', f'WaveProbe{side}', '--visual-id', f'wave-probe-{side}',
                        '--output', out], cwd=IMPORTER, timeout=60, check=True)
        report = json.loads((out / 'import-report.json').read_text(encoding='utf8'))
        check(not report['gaps'] and not report['releaseAccepted'], 'unexpected import status')
        yield f"--p{side+1}-fighter-file={out / 'fighter.json'}"


def verify(log, ticks, path, seat):
    states = {int(f): rows for f, rows in re.findall(
        r'^\[EntityAudit\] .*?state=(\d+) .*?projectiles=(.*)$', log, re.M)}
    payments = [(int(f), int(side), int(power)) for f, side, power in re.findall(
        r'^\[PowerAudit\] logic=(\d+) fighter=(\d+) .*?delta=(-?\d+)', log, re.M)]
    events = [(int(f), kind, int(src), int(dst), move, int(value))
              for f, kind, src, dst, move, value in re.findall(
                  r'Frame = (\d+), EventId = \d+, Type = Projectile(\w+), SourceFighterId = (\d+), '
                  r'TargetFighterId = (\d+), MoveId = (\w+), Amount = (\d+)', log)]
    hp = {int(f): [int(a), int(b)] for f, a, b in re.findall(
        r'^\[VisualAudit\] .*?frame=(\d+) p1=(\d+),.*? p2=(\d+),', log, re.M)}
    # Logic 19 starts one move. Logic 24 sees both new actors in the
    # simultaneous case. Only the first can pay on that tick.
    touches = (24, 25) if len(ticks) == 2 else (24, 26, 29)
    expected, meter, loss = [], [(19, seat, 20)], {}
    for i, f in enumerate(touches):
        blocked = path == 'retained' or (path == 'default' and i == 0)
        damage = 2 + i if blocked else 45 + i*5
        loss[f] = damage
        # ProjectileBlocked.Amount carries stun, chip is checked against HP.
        expected.append((f, 'Blocked' if blocked else 'Hit', seat, 1-seat,
                         f'WaveProbe{seat}Projectile{9+i}', 8 if blocked else damage))
        meter.extend([(f, seat, 10 if blocked else 30), (f, 1-seat, 8 if blocked else 12)])
    check(events == expected, f'events {events} vs {expected}')
    check(payments == sorted(meter), f'payments {payments}')
    sign = 1 - seat*2
    life = [1000, 1000]
    for f in range(19, 90):
        life[1-seat] -= loss.get(f, 0)
        check(hp.get(f) == life, f'HP at {f} {hp.get(f)} vs {life}')
        rows = []
        for i, tick in enumerate(ticks):
            age = f - 19 - tick
            if age >= 0 and f <= touches[i]:
                x = (5 + 6*age)*sign
                ttl = (12, 15, 9)[i] - age
                rows.append(f'{i+1},{seat},WaveProbe{seat}Projectile{9+i},WaveProbe{seat}State200,'
                            f'{x*65536},{60*65536},{sign*6*65536},0,{ttl}')
        check(states.get(f+1) == ';'.join(rows), f'state {f+1} {states.get(f+1)} vs {rows}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--binary', type=Path, required=True)
    parser.add_argument('--project', type=Path, required=True, help='Built Debug project')
    options = parser.parse_args()
    for ticks in ((5, 5), (5, 7, 10)):
        for path in ('hit', 'default', 'retained'):
            with TemporaryDirectory(prefix='independent-boot-') as temp:
                folder = Path(temp)
                args = list(actors(folder, ticks, path == 'retained'))
                for seat in (0, 1):
                    log = play(options.binary.resolve(), options.project.resolve(), folder, args,
                               (seat,), 'hit' if path == 'hit' else 'block')
                    verify(log, ticks, path, seat)
                    print(f'PASS {ticks} {path} seat={seat}', flush=True)


if __name__ == '__main__':
    main()
