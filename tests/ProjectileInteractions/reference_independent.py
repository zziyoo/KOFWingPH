"""Multiple independent, single-contact waves. No character-specific state mapping."""
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json

from independent_fixture import KEY, TIMINGS, fixture, source_digest
from reference_multicontact import GUARD, before, replace, scenario
from reference_owner_counts import sample
from reference_p1 import FIXTURE, check, main, run_case


def actors(side, delay=0, mode='ground', same=False, observe=False, ttl=12, count=2):
    active = mode in ('locked', 'lift', 'release', 'fallNoF')
    fire, texts, air = scenario(side, hits=1, gap=0, variant='pairSame' if same else 'pair',
                                fall=active, air_start=mode == 'air', flag='MA' if mode == 'fallNoF' else 'MAF',
                                observe=observe)
    a, b = texts[side], texts[1-side]
    # Keep every controller independent even if the source IDs coincide.
    marker = '[State 200, wave]'
    start = a.rindex(marker)
    second = replace(a[start:], 'trigger1 = animelem = 2', f'trigger1 = Time = {5+delay}')
    second = replace(second, 'projremovetime = 12', f'projremovetime = {ttl}')
    if count == 3:
        end = second.index('[State 200,', len(marker))
        third = replace(second[:end], 'damage = 17,1', 'damage = 11,2')
        third = replace(third, f'Time = {5+delay}', f'Time = {5+2*delay}')
        if not same:
            third = replace(third, 'projid = 10', 'projid = 11')
        second = second[:end] + third + second[end:]
    a = a[:start] + second
    if observe:
        b = before(b, -1, 'type = VarSet\ntrigger1 = 1\nvar(0) = StateNo')
        b = before(b, -1, 'type = VarSet\ntrigger1 = 1\nvar(1) = GameTime')
    if active:
        # Synthetic recipient only. Both lifted states have the same move
        # type, air type, velocity and boxes. One opts into NotHitBy.
        entry = 5031 if mode == 'lift' else 5030
        b = before(b, -1, f'type = ChangeState\ntrigger1 = StateNo = 5000\nvalue = {entry}\nctrl = 0')
        lift = '[State 5030, lift]\ntype = HitVelSet\ntrigger1 = Time = 0\ny = 1\n'
        leave = ('[State 5030, exit]\ntype = ChangeState\ntrigger1 = Time = 3\nvalue = 5031\nctrl = 0\n'
                 if mode == 'release' else '')
        lock = ('[State 5030, only this reaction]\ntype = NotHitBy\ntrigger1 = StateNo = 5030\n'
                'value = , SP\ntime = 1\n' if mode != 'fallNoF' else '')
        if observe:
            lift += ('[State 5030, see]\ntype = VarSet\ntrigger1 = 1\nvar(2) = StateNo\n'
                     '[State 5030, when]\ntype = VarSet\ntrigger1 = 1\nvar(3) = GameTime\n')
        b = replace(b, '[Statedef 5050]', lift + leave + lock +
                    '[Statedef 5031]\ntype = A\nmovetype = H\nphysics = N\nanim = 0\nctrl = 0\n' +
                    lift.replace('5030', '5031') + '[Statedef 5050]')
    texts[side], texts[1-side] = a, b
    return fire, texts, air


def play(binary, env, side, settings, observe):
    source = actors(side, **settings, observe=observe)
    guard = 'full' if settings['mode'] == 'guard' else ''
    samples = run_case(binary, dict(env, GUARD=guard), *source, multi=True)
    return [(samples[t, side], samples[t, 1-side]) for t in range(43)]


def cases():
    for mode in ('ground', 'guard', 'air', 'lift', 'locked', 'release', 'fallNoF'):
        for delay in (0, 3):
            # Expected contact frames in controller order. None means
            # the independent shot expires before any eligible contact.
            follow = (6, 7) if not delay else (8, 11)
            if mode in ('locked', 'fallNoF'):
                follow = (None, None)
            if mode == 'release':
                follow = (9, 10 if not delay else 11)
            for count in (2, 3):
                for same in (False, True):
                    yield dict(mode=mode, count=count, same=same, delay=delay), (5, *follow)[:count]
    # Switch the second shot's TTL by one tick on either side of eligibility.
    for mode, end in (('ground', 6), ('release', 9)):
        for plus in (0, 1):
            yield dict(mode=mode, count=2, same=False, delay=0, ttl=end-5+plus), (5, end if plus else None)


def counts(ids):
    return [len(ids), ids.count(9), ids.count(10)]


def verify(side, settings, frames, rows):
    mode = settings['mode']
    guard = mode == 'guard'
    ids = [9 if settings['same'] else 9+i for i in range(len(frames))]
    births = [5+i*settings['delay'] for i in range(len(frames))]
    amounts = (3, 1, 2) if guard else (40, 17, 11)
    previous = []
    for f, (a, b) in enumerate(rows):
        def expect(ok, why):
            check(ok, f'F{f} {why}')

        # Negative and positive CNS reads precede collision and TTL cleanup.
        v = a['values']
        new = [pid for pid, start in zip(ids, births) if f == start]
        expect(v[:3] == counts(previous) and v[4] == f+5, 'negative read')
        if f <= 17:
            expect(v[5:8] == counts(previous) and v[10:13] == counts(previous + new)
                   and v[8:10] == v[13:15] == [f, f+5], 'launch order')

        active, expected = [], []
        for i, (pid, start, hit) in enumerate(zip(ids, births, frames)):
            if f < start:
                continue
            expiry = start + (settings.get('ttl', 12) if i else 12)
            if hit is not None and f >= hit:
                if f <= hit+3:
                    expected.append((pid, 0, 1, 300 if f == hit else 301))
            elif f >= expiry:
                if f < expiry+2:
                    expected.append((pid, 1, 3, 302))
            else:
                active.append(pid)
                expected.append((pid, 1, 0, 300))
        actual = [(p['id'], p['hits'], p['status'], p['action']) for p in a['shots']]
        expect(actual == expected, 'physical rows including inert endings')
        expect(all(p['owner'] == a['root'] and p['side'] == side and p['initial'] == 1
                   and p['points'] == 2 and p['wait'] == 0 and p['active'] == (p['status'] == 0)
                   and p['pos'] == [40*(1-2*side), -30, 0] for p in a['shots']), 'single-contact identity')
        expect(a['post'] == counts(active) and not b['shots'], 'post-collision counts')
        previous = active

        paid = [i for i, t in enumerate(frames) if t is not None and t < f]
        expect(b['life'] == 1000 - sum(amounts[i] for i in paid) and a['life'] == 1000, 'life')
        expect(a['power'] == 20 + len(paid)*(10 if guard else 30)
               and b['power'] == len(paid)*(8 if guard else 12), 'one payment per shot')
        if f in frames:
            i = frames.index(f)
            expect(b['pending'] == amounts[i] and b['guard'] == guard and b['via'] == a['last'] == ids[i]
                   and b['attacker'] == a['root'], 'contact owner and damage')
            expect((a['hit'], a['blocked']) == ((-1, -1) if ids[i] != 9 else (-1, 0) if guard else (0, -1)),
                   'filtered hit and guard')
        else:
            expect(not b['pending'] and a['other'] != 0 and a['contact'] != 0, 'duplicate contact')

        if f >= 5:
            expect(b['values'][:2] == [rows[f-1][1]['state'], f+5], 'receiver pre-state')
        if f == 6:
            if mode in ('ground', 'guard', 'air'):
                number = {'ground': 5000, 'guard': 150, 'air': 5020}[mode]
                expect(b['state'] == number and b['hurt'] and b['kind'] == 1 and b['stun'] > 0
                       and b['air'] == (mode == 'air') and not b['fall'], 'ordinary reaction')
            else:
                expect(b['air'] and b['kind'] == 2 and b['fall'] and b['pos'][1] == -1, 'lifted target')
                expect(b['values'][2:4] == [5031 if mode == 'lift' else 5030, 11], 'initial lift state')
        if mode in ('locked', 'fallNoF') and 6 <= f < max(births)+12:
            expect(b['state'] == 5030 and b['air'] and b['pos'][1] == 5-f, 'target still in range')
        if mode == 'release' and f == 9:
            expect(b['values'][:4] == [5030, 14, 5031, 14] and b['air'] and b['kind'] == 2 and
                   b['pos'][1] == -4, 'state changed before collision')


def observe_pair(play_one):
    control, observed = play_one(False), play_one(True)
    for tick, (raw, pair) in enumerate(zip(control, observed, strict=True)):
        for a, b in zip(raw, pair, strict=True):
            check({**a, 'values': b['values']} == b, f'observers changed tick {tick}')
    return observed


def moving_cases(binary, env):
    """Use the exact moving attacks consumed by independent_duel.py."""
    digest = sha256()
    sources = []
    for ticks in TIMINGS:
        text, air, policy, _ = fixture(ticks)
        sources.append(policy[KEY]['reviewedSourceSha256'])
        for side in (0, 1):
            for wide in (False, True):
                for guard in (False, True):
                    def once(observe):
                        actor = text
                        if observe:
                            for anchor, state, start in [('[State -1, wave]', -1, 0),
                                                         ('[State 200, wave]', 200, 5),
                                                         ('[State 200, finish]', 200, 10)]:
                                actor = actor.replace(anchor, sample(state, start) + anchor, 1)
                        actors = [text + GUARD] * 2
                        actors[side] = actor
                        raw = run_case(binary, dict(env, GUARD='full' if guard else ''),
                                       ('10', '01')[side], actors, air, multi=True, wide_receiver=wide)
                        return [(raw[f, side], raw[f, 1-side]) for f in range(43)]

                    rows = observe_pair(once)
                    verify_moving(side, ticks, guard, wide, rows[5:])
                    data = [sources[-1], side, wide, guard, rows]
                    digest.update(sha256(json.dumps(data, sort_keys=True, separators=(',', ':')).encode()).digest())
    check(len(set(sources)) == 2, 'moving source coverage')
    return dict(sources=sources, pairedCases=16, runs=32, matrixSha256=digest.hexdigest())


def verify_moving(side, ticks, guard, wide, rows):
    touches = (5, 6) if len(ticks) == 2 else (5, 7, 10)
    if not wide:
        touches = tuple(f+2 for f in touches)
    amounts = (2, 3, 4) if guard else (45, 50, 55)
    active = []
    for f, (a, b) in enumerate(rows):
        v = a['values']
        born = [9+i for i, tick in enumerate(ticks) if f == tick]
        check(v[:3] == counts(active) and v[4] == f+5, f'pre-action F{f}')
        if f < 17:
            check(v[5:8] == counts(active) and v[10:13] == counts(active + born)
                  and v[8:10] == v[13:15] == [f, f+5], f'birth order F{f}')
        active, expected = [], []
        for i, (tick, hit) in enumerate(zip(ticks, touches, strict=True)):
            age = f - tick
            if age >= 0 and f <= hit:
                if f < hit:
                    active.append(9+i)
                x = (5 + age*6) * (1-2*side)
                expected.append((9+i, [x, -60, 0], (12, 15, 9)[i]-age-1, int(f < hit), int(f == hit)))
        physical = [(p['id'], p['pos'], p['ttl'], p['hits'], p['status']) for p in a['shots']]
        check(physical == expected and a['post'] == counts(active) and not b['shots'], f'flight F{f}')
        paid = sum(t < f for t in touches)
        check(b['life'] == 1000-sum(amounts[:paid]) and a['life'] == 1000
              and a['power'] == 20+paid*(10 if guard else 30) and b['power'] == paid*(8 if guard else 12),
              f'payment F{f}')
        if f in touches:
            i = touches.index(f)
            check(b['pending'] == amounts[i] and b['via'] == a['last'] == 9+i and b['guard'] == guard
                  and b['attacker'] == a['root'] and b['state'] == (150 if guard else 5000),
                  f'contact F{f}')
        else:
            check(not b['pending'], f'unexpected payment F{f}')


def suite(binary, env):
    base, air = [(FIXTURE / f'shot.{ext}').read_text(encoding='utf8') for ext in ('cns', 'air')]
    fingerprint = source_digest({'shot.cns': base}, air)
    spec = json.loads((FIXTURE / 'policy.json').read_bytes())[KEY]
    check(fingerprint == spec['reviewedSourceSha256'], 'unexpected public source')

    def run(task):
        side, settings, frames = task
        try:
            observed = observe_pair(lambda observe: play(binary, env, side, settings, observe))
            verify(side, settings, frames, observed[5:])
            material = [side, settings, actors(side, **settings), observed]
            return sha256(json.dumps(material, sort_keys=True, separators=(',', ':')).encode()).digest()
        except Exception as exc:
            raise ValueError(f'P{side+1} {settings}: {exc}') from exc

    matrix = list(cases())
    check(len(matrix) == 60 and len({tuple(v.items()) for v, _ in matrix}) == 60, 'missing cases')
    tasks = [(s, options, frames) for options, frames in matrix for s in (0, 1)]
    digest = sha256()
    with ThreadPoolExecutor(max_workers=3) as pool:
        for data in pool.map(run, tasks):
            digest.update(data)
    fixed = dict(fixtureSha256=fingerprint, cases=len(matrix), pairedCases=len(tasks), runs=2*len(tasks),
                 launchesPerSeat=sum(len(frames) for _, frames in matrix),
                 contactsPerSeat=sum(t is not None for _, frames in matrix for t in frames),
                 matrixSha256=digest.hexdigest())
    moving = moving_cases(binary, env)
    return dict(stationary=fixed, moving=moving, pairedCases=fixed['pairedCases'] + moving['pairedCases'],
                runs=fixed['runs'] + moving['runs'])


if __name__ == '__main__':
    main(__doc__, suite, multi=True)
