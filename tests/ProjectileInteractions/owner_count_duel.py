"""Run the bounded owner count fixtures through the .NET Boot duel entry."""
import argparse
from pathlib import Path
import re
import subprocess
import sys
from tempfile import TemporaryDirectory

from owner_count_fixture import policy, source
from removal_duel import IMPORTER, check, run, write


def actors(folder, path, gate):
    text, air = source(path, gate)
    (folder / 'shot.cns').write_text(text, encoding='utf8')
    (folder / 'shot.air').write_text(air, encoding='utf8')
    write(folder / 'policy.json', policy(text, air))
    for side in (0, 1):
        out = folder / f'actor{side}'
        subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat',
                        '--source', folder / 'shot.cns', '--air', folder / 'shot.air',
                        '--policy', folder / 'policy.json', '--fighter-id', f'WaveProbe{side}',
                        '--visual-id', f'wave-probe-{side}', '--output', out],
                       cwd=IMPORTER, timeout=60, check=True)
        yield f"--p{side+1}-fighter-file={out / 'fighter.json'}"


def play(binary, project, folder, args, seats, path):
    keys = ['1:down:Key1', '5:down:J', '7:down:Comma', '9:down:Enter',
            '11:up:J', '11:up:Comma', '11:up:Enter']
    for side in seats:
        key = ('U', 'Slash')[side]
        keys.extend([f'28:down:{key}', f'30:up:{key}'])
    if path == 'block':
        for key in (('Down', 'Right') if seats[0] == 0 else ('S', 'A')):
            keys.extend([f'31:down:{key}', f'49:up:{key}'])
    return run(binary, project, [
        '--fixed-fps', '60', '--quit-after', '100', '--', '--frozen-default-bindings',
        '--capture-input-only', '--visual-audit', '--entity-audit', '--power=0', '--power-audit',
        '--projectile-contact-audit', '--projectile-box-audit', '--duel=40', '--stage-bounds=-160,160',
        f"--shot={folder / 'unused.png'}", '--shotframes=130', *args,
        *['--renderkey=' + key for key in keys]], folder / f'home-{seats[0]}')


def verify(log, path, seats):
    states = {int(f): rows for f, rows in re.findall(
        r'^\[EntityAudit\] .*?state=(\d+) .*?projectiles=(.*)$', log, re.M)}
    events = [(int(f), kind, int(s)) for f, kind, s in re.findall(
        r'Frame = (\d+), EventId = \d+, Type = Projectile(\w+), SourceFighterId = (\d+)', log)]
    payments = [(int(f), int(side), int(power)) for f, side, power in re.findall(
        r'^\[PowerAudit\] logic=(\d+) fighter=(\d+) .*?delta=(-?\d+)', log, re.M)]
    side = seats[0]
    sign = 1 - 2 * side
    # Boot accepts the one launch command at logic 19. State N+1 is
    # observed after logic N. A rejected retry never consumes an entity ID.
    starts = [(19, seat, 20) for seat in seats]
    expected_events = []
    contacts = []
    hp = [1000, 1000]
    if path == 'cancel':
        births, lifetime, live = (), 90, 0
        expected_events = [(tick, 'Clash', 0) for tick in range(24, 36)]
    elif path == 'edgeRepeat':
        births, lifetime, live = (25, 55), 90, 29
    elif path == 'expire':
        births, lifetime, live = (25, 30, 35), 4, 4
    else:
        births, lifetime, live = (25, 30, 35), 5 if path == 'last' else 90, 5
        block = path == 'block'
        for entity, tick in enumerate((28, 33, 38), 1):
            expected_events.append((tick, 'Blocked' if block else 'Hit', side))
            contacts.append((tick, side, entity, 4, 3 if block else 40))
            reward, received = (10, 8) if block else (30, 12)
            starts.extend((tick, i, reward if side == i else received) for i in (0, 1))
        hp[1-side] = 991 if block else 880
    check(events == expected_events, f'{path} events {events}')
    check(payments == starts, f'{path} payments {payments}')
    actual = [tuple(map(int, row)) for row in re.findall(
        r'^\[ProjectileContactAudit\] logic=(\d+) owner=(\d+) .*?id=(\d+) .*?age=(\d+) .*?damage=(\d+)', log, re.M)]
    check(actual == contacts, f'{path} contacts {actual}')
    # The first removal sample keeps the old ID. On cancellation it is
    # the final flight tick (300), followed by two inert ticks of 303.
    first = [tuple(map(int, row)) for row in re.findall(
        r'^\[ProjectileRemovalStep\] scope=1 logic=(\d+) id=(\d+) owner=(\d+) reason=\w+ action=30[012] age=0 ', log, re.M)]
    if path == 'cancel':
        removed = [(24 + k, 2*k + i + 1, i) for k in range(12) for i in seats]
    else:
        removed = [(start + live - 1, entity, side) for entity, start in enumerate(births, 1)]
    check(first == removed, f'{path} retirement {first}')
    final = re.findall(r'^\[VisualAudit\] .*?frame=89 p1=(\d+),.*? p2=(\d+),', log, re.M)
    check(final == [tuple(map(str, hp))], f'{path} final HP {final}')
    for state in range(19, 91):
        expected = ''
        for entity, start in enumerate(births, 1):
            age = state - start
            if 0 <= age < live:
                x = sign * (-16 + 8 * age)
                y = 120 if path == 'edgeRepeat' else 60
                expected = (f'{entity},{side},WaveProbe{side}Projectile9,WaveProbe{side}State200,'
                            f'{x*65536},{y*65536},{sign*8*65536},0,{lifetime-age}')
        check(states[state] == expected, f'{path} state {state}: {states[state]} vs {expected}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--binary', type=Path, required=True)
    parser.add_argument('--project', type=Path, required=True, help='Built Debug project')
    options = parser.parse_args()
    for gate in ('id', 'all'):
        for path in ('cancel', 'expire', 'edgeRepeat', 'last', 'hit', 'block'):
            with TemporaryDirectory(prefix='owner-boot-') as temp:
                folder = Path(temp)
                args = list(actors(folder, path, gate))
                for seats in ([(0, 1)] if path == 'cancel' else [(0,), (1,)]):
                    verify(play(options.binary.resolve(), options.project.resolve(), folder, args, seats, path), path, seats)
                    print(f'PASS {gate} {path} seats={seats}', flush=True)


if __name__ == '__main__':
    main()
