"""Owner trigger timing on a pinned public reference build, using only synthetic actors."""
from functools import partial
from hashlib import sha256
import json

from reference_p1 import FIXTURE, check, main, run_case
from reference_removal import Case, EXTRA, EXPLICIT


def reaction(text, original_velocity):
    # Native probe reactions 5000 and 150 are static. Do not claim that
    # Core's moving hurt/guard states will produce the same later contacts.
    if original_velocity:
        return text
    return (text.replace('ground.velocity = -3', 'ground.velocity = 0')
            .replace('guard.velocity = -2', 'guard.velocity = 0')
            .replace('ground.hittime = 12', 'ground.hittime = 1')
            .replace('guard.hittime = 8', 'guard.hittime = 1'))


def source(path, gate='id', *, bounded=True, endings=True, original_velocity=False):
    """The uninstrumented source pair, also usable by the importer test."""
    base = (FIXTURE / 'shot.cns').read_text(encoding='utf8')
    air = (FIXTURE / 'shot.air').read_text(encoding='utf8')
    duration = 37 if path == 'edgeRepeat' else 17
    text = Case('edge' if path == 'edgeRepeat' else path, EXPLICIT if endings else (-1,)).source(base)
    conditions = ['AnimElem = 2, >= 0']
    if bounded:
        conditions.append(f'Time < {duration}')
    conditions.append({'id': 'NumProjID(9)', 'all': 'NumProj'}[gate] + ' = 0')
    text = text.replace('trigger1 = animelem = 2', '\n'.join('trigger1 = ' + expr for expr in conditions))
    air = air.replace('-1, 0, 0, 0, 1\n-1, 0, 0, 0, 11\n', f'-1, 0, 0, 0, {duration - 5}\n')
    return reaction(text, original_velocity), air + EXTRA


def sample(state, start):
    return ''.join(f'[State {state}, observe]\ntype = VarSet\ntrigger1 = 1\nvar({i}) = {expr}\n'
                   for i, expr in enumerate(('NumProj', 'NumProjID(9)', 'NumProjID(10)', 'Time', 'GameTime'), start))


def instrument(text):
    for anchor, state, start in [('[State -1, wave]', -1, 0), ('[State 200, wave]', 200, 5),
                                 ('[State 200, finish]', 200, 10)]:
        text = text.replace(anchor, sample(state, start) + anchor)
    return text


def play(binary, env, seat, path, text, air, *, observe=True):
    actors = [text, text]
    if observe:
        actors[seat] = instrument(text)
    if path == 'block':
        for n in (120, 130, 150, 151):
            actors[1 - seat] += (f'\n[Statedef {n}]\ntype = S\nmovetype = {"I" if n < 150 else "H"}'
                                 '\nphysics = N\nanim = 0\nctrl = 0\n')
    fire = '11' if path == 'cancel' else ('10', '01')[seat]
    return run_case(binary, dict(env, GUARD=str(int(path == 'block'))), fire, actors, air, owner_counts=True)


# All frame numbers below are relative to the replay command. GameTime and
# the outer native loop start five ticks earlier. Prove that the register
# observers do not change either actor or the physical rows they inspect.
def observe(binary, env, seat, name, path, text, air, exit_frame=17):
    def run(observe):
        return play(binary, env, seat, path, text, air, observe=observe)

    controls = run(False)
    rows = run(True)
    previous = [0, 0, 0]
    result = []
    for tick in range(43):
        for side in (0, 1):
            raw = controls[tick, side]
            actual = rows[tick, side]
            check({**raw, 'values': actual['values']} == actual, f'{name} instrumentation changed {side}/{tick}')
        if tick < 5:
            continue
        frame = tick - 5
        row = rows[tick, seat]
        v = row['values']
        label = f'{name} P{seat+1} F{frame}'
        check(v[:3] == previous and v[4] == tick, f'{label} -1 read')
        if frame <= exit_frame:
            check(v[8:10] == v[13:15] == [frame, tick], f'{label} stale positive read')
        else:
            check(v[9] == v[14] == exit_frame + 5, f'{label} extra state controller')
        check(row['state'] == (200 if frame < exit_frame else 0), f'{label} state')
        result.append((v[5:8], v[10:13], row, rows[tick, 1-seat]))
        previous = row['post']
    return result


def expected_slots(frame, launches, path, endings):
    """Native slots can persist even after the owning controller reads zero."""
    slots = []
    for launch in launches:
        age = frame - launch
        if age < 0:
            continue
        end = {'edge': 29, 'cancel': 0}.get(path, 4)
        cause = {'edge': 3, 'expire': 3, 'cancel': 2}.get(path, 1)
        status = cause if age >= end else 0
        first = end if cause == 3 else end + 1
        if age < first:
            action, elapsed = 300, age
        elif endings and age < first + (3 if cause == 1 else 2):
            action, elapsed = {1: 301, 2: 303, 3: 302}[cause], age - first
        else:
            continue
        slots.append((9, status, status == 0, int(status in (0, 3)), action, elapsed,
                      max(0, Case(path).ttl - age - 1), -24 + 8 * min(age+1, first)))
    return sorted(slots)


def verify(samples, name, seat, path, launches, *, endings=True, exit_frame=17):
    sign = 1 - 2 * seat
    cancel, block = path == 'cancel', path == 'block'
    contacts = [f + 4 for f in launches] if path in ('hit', 'last', 'block') else []
    for frame, (before, after, row, target) in enumerate(samples):
        label = f'{name} P{seat+1} F{frame}'
        check(row['pos'] == [-40 * sign, 0, 0] and target['pos'] == [40 * sign, 0, 0],
              f'{label} moving actor')
        if block and frame in (7, 9):
            check(target['state'] == (120 if frame == 7 else 150), f'{label} guard state')
        if frame <= exit_frame:
            count = samples[frame-1][2]['post'][0] if frame else 0
            emitted = count + int(frame in launches)
            check(before == [count, count, 0] and after == [emitted, emitted, 0], f'{label} controller')
        slots = row['slots'] or []
        check(all(p['dist'] == [0, 0] and p['pos'][1:] == [-120 if path == 'edge' else -60, 0]
                  for p in slots), f'{label} guard distance or height')
        actual = sorted((p['id'], p['status'], p['active'], p['hits'], p['action'], p['age'], p['ttl'],
                         sign * p['pos'][0]) for p in slots)
        wanted = expected_slots(frame, launches, path, endings)
        check(actual == wanted, f'{label} physical rows {actual} vs {wanted}')
        active = sum(slot[2] for slot in wanted)
        check(row['post'] == [active, active, 0], f'{label} post-collision count')
        check(target['post'] == [0, 0, 0], f'{label} other owner')
        hit = max((f for f in contacts if f <= frame), default=None)
        trade = max((f for f in launches if cancel and f <= frame), default=None)
        elapsed = -1 if hit is None else frame - hit
        check(row['contact'] == elapsed and row['guarded'] == (elapsed if block else -1)
              and row['hit'] == (-1 if block else elapsed), f'{label} contact')
        check(row['cancel'] == (-1 if trade is None else frame - trade), f'{label} cancellation')
        settled = sum(f < frame for f in contacts)
        damage = 3 if block else 40
        check(target['pending'] == (damage if frame in contacts else 0)
              and target['life'] == 1000 - settled * damage and row['life'] == 1000, f'{label} damage')
        check(row['power'] == 20 + settled * (10 if block else 30)
              and target['power'] == (20 if cancel else 0) + settled * (8 if block else 12), f'{label} power')


def earlier(text, pid):
    # A separate, stationary controller runs before the observed one. This
    # intentionally breaks the one-controller proof used for the clean cases.
    first = text[text.index('[State 200, wave]'):text.index('[State 200, finish]')]
    first = first.replace('[State 200, wave]', '[State 200, earlier]').replace('projid = 9', f'projid = {pid}')
    first = first[:first.index('trigger1 =')] + 'trigger1 = Time = 5\n' + first[first.index('attr ='):]
    first = first.replace('16,-60', '16,-120').replace('velocity = 8,0', 'velocity = 0,0')
    return text.replace('[State 200, wave]', first + '[State 200, wave]')


def counterexamples(run, seat, make, base):
    # The owner still executes the positive controller on its return tick.
    for gate in ('id', 'all'):
        name = 'no-upper-' + gate
        rows = run(name, 'cancel', *make('cancel', gate, bounded=False))
        verify(rows, name, seat, 'cancel', range(5, 18))

    for pid, gate, pre, post in ((9, 'id', [1, 1, 0], [1, 1, 0]),
                                 (10, 'id', [1, 0, 1], [2, 1, 1]),
                                 (10, 'all', [1, 0, 1], [1, 0, 1])):
        text, air = make('hit', gate)
        rows = run(f'earlier-{pid}-{gate}', 'hit', earlier(text, pid), air)
        before, after, row, _ = rows[5]
        check(row['values'][:3] == [0, 0, 0] and before == pre and after == row['post'] == post,
              'Earlier controller vs frame start')
        check(rows[-1][3]['life'] == (880 if post[0] == 2 else 1000), 'Wrong gate after earlier wave')

    text, air = make('hit')
    rows = run('wrong-id', 'hit', text.replace('NumProjID(9)', 'NumProjID(10)'), air)
    before, after, row, _ = rows[10]
    check(before == row['post'] == [4, 4, 0] and after == [5, 5, 0] and len(row['slots']) == 6
          and rows[-1][3]['life'] == 520, 'Wrong ID cannot limit the count')

    rows = run('expiry-attack', 'expire', Case('expire', (301, 304, 303)).source(base), air)
    _, _, row, target = rows[9]
    check(row['post'] == [0, 0, 0] and row['contact'] == 0 and row['slots'][0]['action'] == 304
          and target['pending'] == 40 and rows[10][3]['life'] == 960, 'Expired attack still pays')
    for zero in (True, False):
        # An idle root isolates the wave's own proximity signal.
        text = Case('slow', EXPLICIT, zero_dist=zero, inert=True).source(base)
        rows = run('guard-' + ('zero' if zero else 'default'), 'slow', text, air)
        for frame, (_, _, row, target) in enumerate(rows):
            check(target['guard'] == (not zero and 5 <= frame <= 26), 'Guard proximity')
            if frame in (25, 26):
                check(row['post'] == [0, 0, 0] and row['slots'][0]['action'] == 302, 'Inactive guard row')


def matrix(binary, env, *, original_velocity):
    digest = sha256()
    fixture = [(FIXTURE / name).read_text(encoding='utf8') for name in ('shot.cns', 'shot.air')]
    fingerprint = sha256(json.dumps(fixture, ensure_ascii=False, separators=(',', ':')).encode()).hexdigest()
    policy = json.loads((FIXTURE / 'policy.json').read_text(encoding='utf8'))
    check(fingerprint == policy['projectileInteractions']['reviewedSourceSha256'], 'Unreviewed fixture')
    make = partial(source, original_velocity=original_velocity)
    cases = []
    for seat in (0, 1):
        def run(name, path, text, air, duration=17):
            cases.append((seat, name))
            rows = observe(binary, env, seat, name, path, text, air, duration)
            # Only a digest leaves the temporary environment. Include the actual
            # negative and positive state observations, contact clocks and slots.
            digest.update(json.dumps([seat, name, text, air, rows], sort_keys=True,
                                     separators=(',', ':')).encode())
            return rows

        for path in ('hit', 'last', 'block', 'expire', 'cancel', 'edge', 'edgeRepeat'):
            duration = 37 if path == 'edgeRepeat' else 17
            launches = {'cancel': range(5, 17), 'edge': [5], 'edgeRepeat': [5, 35]}.get(path, [5, 10, 15])
            for gate in ('id', 'all'):
                for endings in (True, False):
                    name = path + '-' + gate + ('-on' if endings else '-off')
                    rows = run(name, path, *make(path, gate, endings=endings), duration)
                    verify(rows, name, seat, 'edge' if path == 'edgeRepeat' else path,
                           launches, endings=endings, exit_frame=duration)
        counterexamples(run, seat, make, reaction(fixture[0], original_velocity))
    check(len(cases) == len(set(cases)) == 74, 'Incomplete case grid')
    return dict(fixtureSha256=fingerprint, seats=2, pairedCases=len(cases), runs=len(cases) * 2,
                ownerFramesPerCase=38, projectileMax=256, matrixSha256=digest.hexdigest())


def suite(binary, env):
    stationary = matrix(binary, env, original_velocity=False)
    control = matrix(binary, env, original_velocity=True)
    return dict(zeroVelocity=stationary, originalVelocity=control,
                runs=stationary['runs'] + control['runs'])


if __name__ == '__main__':
    main(__doc__, suite, owner_counts=True)
