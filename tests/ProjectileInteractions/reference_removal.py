"""Synthetic projectile removal on the pinned Ikemen GO build. No external actors."""
from dataclasses import dataclass
from hashlib import sha256
import json

from reference_p1 import FIXTURE, check, main, run_case


# Blank sprite cells. Consecutive elements let the probe observe which AIR
# element cueDraw selected, even though nothing is sent to a graphics backend.
EXTRA = """
[Begin Action 301]
-1, 0, 0, 0, 1
-1, 0, 0, 0, 2
[Begin Action 302]
-1, 0, 0, 0, 1
-1, 0, 0, 0, 1
[Begin Action 303]
-1, 0, 0, 0, 2
[Begin Action 304]
Clsn1Default: 1
Clsn1[0] = -60, -14, 60, 14
-1, 0, 0, 0, 3
[Begin Action 305]
Clsn2Default: 1
Clsn2[0] = -60, -14, 60, 14
-1, 0, 0, 0, 3
"""
ELEMENTS = {-1: (), 300: (0,) * 90, 301: (0, 1, 1), 302: (0, 1),
            303: (0, 0), 304: (0, 0, 0), 305: (0, 0, 0)}
BOXES = {300: [1, 1], 304: [1, 0], 305: [0, 1]}
NO_ANIM = (-1, -1, -1)
EXPLICIT = (301, 302, 303)


@dataclass(frozen=True)
class Case:
    path: str
    fields: tuple = (301,)
    zero_dist: bool = True
    inert: bool = False
    rem_speed: int = 0

    def source(self, base):
        names = ('projhitanim', 'projremanim', 'projcancelanim')
        lines = [f'{key} = {v}' for key, v in zip(names, self.fields) if v is not None]
        if self.zero_dist:
            lines.append('guard.dist = 0,0')
        if self.rem_speed:
            lines.append(f'remvelocity = {self.rem_speed},0')
        text = base.replace('projhitanim = -1', '\n'.join(lines))
        if self.inert:
            text = text.replace('movetype = A', 'movetype = I')
        if self.path == 'edge':
            text = text.replace('16,-60', '16,-120')
        if self.path == 'slow':
            text = text.replace('velocity = 8,0', 'velocity = 1,0')
        if self.path == 'delayed':
            text = text.replace('animelem = 2', 'Time = 9')
        return text.replace('projremovetime = 90', f'projremovetime = {self.ttl}')

    @property
    def ttl(self):
        return {'expire': 4, 'last': 5, 'slow': 20}.get(self.path, 90)

    @property
    def actions(self):
        hit, rem, cancel = (*self.fields, *([None] * (3 - len(self.fields))))
        hit = -1 if hit is None else hit
        rem = hit if rem is None else rem
        return [hit, rem, rem if cancel is None else cancel]


def cases():
    for path in ('hit', 'cancel', 'expire', 'edge'):
        yield path + '-off', Case(path, (-1,))
        yield path + '-inherited', Case(path)
        yield path + '-distinct', Case(path, EXPLICIT)
        # Isolate projectile guard distance from the root's attacking state.
        yield path + '-idle-root', Case(path, inert=True)
    for path in ('hit', 'cancel', 'expire'):
        yield path + '-same', Case(path, (300,))
    yield 'blocked', Case('block', EXPLICIT)
    yield 'blocked-off', Case('block', (-1,))
    yield 'last-hit', Case('last', EXPLICIT)
    yield 'no-fields', Case('expire', ())
    yield 'cancel-inherits-rem', Case('cancel', (None, 302))
    yield 'cancel-cleared', Case('cancel', (301, 302, -1))
    yield 'rem-cleared', Case('expire', (301, -1))
    yield 'cancel-inherits-cleared', Case('cancel', (301, -1))
    yield 'cancel-only', Case('cancel', (None, None, 303), zero_dist=False)
    yield 'hit-only', Case('hit', (301, -1), zero_dist=False)
    yield 'moving-hit', Case('hit', rem_speed=2)
    yield 'hit-box', Case('hit', (304,))
    yield 'cancel-box', Case('cancel', (304,))
    yield 'expiry-box-hit', Case('expire', (301, 304))
    yield 'expiry-box-trade', Case('expire', (301, 305))
    yield 'guard-default', Case('slow', zero_dist=False)
    yield 'guard-cleared', Case('slow', (-1,), zero_dist=False)
    yield 'guard-zero', Case('slow')
    yield 'guard-zero-idle-root', Case('slow', inert=True)


def verify(rows, name, seat, case):
    # Replay input at native tick 5. The projectile normally spawns at 10.
    # Hit/cancel keep action 300 on the event tick. TTL and bounds transition
    # before movement, so they first draw the replacement on that very tick.
    sign = 1 - 2 * seat
    start = 14 if case.path == 'delayed' else 10
    event = {'cancel': 10, 'slow': 30, 'edge': 39}.get(case.path, start + 4)
    block = case.path == 'block'
    hit = case.path in ('block', 'hit', 'last', 'delayed') or name == 'expiry-box-hit'
    cancel = case.path == 'cancel'
    removal = case.path in ('expire', 'slow', 'edge')
    first = event if removal else event + 1
    action = case.actions[1 if removal else 2 if cancel else 0]
    same = action == 300
    gone = start + 12 if same else first + len(ELEMENTS[action])
    speed = 1 if case.path == 'slow' else 8
    other = 1 - seat
    delayed = name == 'expiry-box-trade'

    for tick in range(43):
        owner, target = rows[tick, seat], rows[tick, other]

        def expect(ok, why):
            check(ok, f'{name}, seat {seat}, tick {tick}: {why}')

        # A second actor launches at tick 14 in the Clsn2 counterexample.
        # Its active wave must ignore the inactive slot and hit at tick 18.
        active = start <= tick < event
        expect(owner['count'] == owner['countID'] == int(active), 'NumProj or NumProjID')
        age = tick - event
        expect(owner['contact'] == (age if hit and age >= 0 else -1), 'contact clock')
        expect(owner['hit'] == (-1 if block else owner['contact']), 'hit clock')
        expect(owner['guarded'] == (owner['contact'] if block else -1), 'guard clock')
        if block and tick in (12, 15):
            expect(target['state'] == (120 if tick == 12 else 150), 'guard state')
        damage = 3 if block else 40
        expect(owner['cancel'] == (age if cancel and age >= 0 else -1), 'cancel clock')
        expect(target['pending'] == (damage if hit and tick == event else 0), 'pending damage')
        expect(target['life'] == (1000 - damage if hit and tick > event else 1000), 'settled damage')
        cast = 20 if tick >= 5 else 0
        dealt = hit and tick > event
        taken = delayed and case.path == 'expire' and tick > 18
        expect(owner['power'] == cast + (10 if block else 30) * dealt + 12 * taken, 'caster power')
        expect(target['power'] == (cast if cancel or delayed else 0) + (8 if block else 12) * dealt + 30 * taken, 'target power')
        if not cancel and not delayed:
            expect('shot' not in target and target['count'] == target['countID'] == 0, 'unexpected opponent')
        # The root attack itself causes guard proximity at ticks 5..21.
        if not delayed:
            guard = not case.inert and 5 <= tick < 22
            if not case.zero_dist and case.path == 'slow':
                guard |= start <= tick < gone
            expect(target['guard'] == guard, 'guard distance')

        expect(('shot' in owner) == ('draw' in owner) == (start <= tick < gone), 'slot lifetime')
        if 'shot' not in owner:
            continue
        p = owner['shot']
        status = 0 if active else 2 if cancel else 1 if hit else 3
        after = tick >= first
        current = action if after else 300
        elapsed = tick - (first if after and not same else start)
        element = ELEMENTS[current][elapsed]
        expect(p['status'] == status and p['active'] == active, 'active flag')
        expect(p['hits'] == int(status in (0, 3)), 'remaining contacts')
        expect(p['id'] == 9 and p['after'] == case.actions, 'identity or fallback')
        expect(p['ttl'] == max(0, case.ttl - (tick - start + 1)), 'lifetime')
        expect((p['dist'] == [0, 0]) == case.zero_dist, 'compiled guard distance')
        expect(p['removing'] == after and p['action'] == current, 'transition action')
        expect(p['boxes'] == BOXES.get(current, [0, 0]), 'collision data')
        expect(p['elapsed'] == elapsed and p['duration'] == (12 if same else len(ELEMENTS[current])), 'AIR clock')
        expect(p['element'] == element and owner['draw'] == [current, element, elapsed + 1], 'draw element')
        x = -24 + speed * (min(tick + 1, first) - start)
        if after:
            x += case.rem_speed * (elapsed + 1)
        expect(p['pos'] == [sign * x, -120 if case.path == 'edge' else -60, 0], 'position')
        expect(p['face'] == sign and p['v'] == [case.rem_speed if after else speed, 0, 0], 'facing or velocity')


def suite(binary, env):
    shot = (FIXTURE / 'shot.cns').read_text(encoding='utf8')
    base_air = (FIXTURE / 'shot.air').read_text(encoding='utf8')
    policy = json.loads((FIXTURE / 'policy.json').read_text(encoding='utf8'))
    digest = sha256(json.dumps([shot, base_air], ensure_ascii=False, separators=(',', ':')).encode()).hexdigest()
    check(policy['projectileInteractions']['reviewedSourceSha256'] == digest, 'Fixture not reviewed')
    air = base_air + EXTRA
    names = []
    for name, case in cases():
        names.append(name)
        for side in (0, 1):
            actors = [shot, shot]
            actors[side] = case.source(shot)
            fire = ('10', '01')[side]
            peer = None
            if case.path == 'cancel':
                peer = case
            elif name == 'expiry-box-trade':
                peer = Case('delayed', (-1,))
            if peer:
                fire = '11'
                actors[1 - side] = peer.source(shot)
            # The same action retains the flight clock. Shorten it to observe deletion.
            fixture = air.replace(', 90', ', 12') if 300 in case.actions else air
            block = case.path == 'block'
            if block:
                for n in (120, 130, 150, 151):
                    actors[1 - side] += (f'\n[Statedef {n}]\ntype = S\nmovetype = {"I" if n < 150 else "H"}'
                                         '\nphysics = N\nanim = 0\nctrl = 0\n')
            rows = run_case(binary, dict(env, GUARD=str(int(block))), fire, actors, fixture, removal=True)
            verify(rows, name, side, case)
            if peer:
                verify(rows, name, 1 - side, peer)
    return dict(cases=names, seats=2, runs=len(names) * 2, fixtureSha256=digest,
                airSha256=sha256(air.encode()).hexdigest())


if __name__ == '__main__':
    main(__doc__, suite, removal=True)
