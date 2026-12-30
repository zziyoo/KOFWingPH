"""Audit repeated contacts on the pinned public engine with blank, synthetic actors."""
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json

from reference_owner_counts import sample
from reference_p1 import FIXTURE, check, main, run_case
from reference_removal import Case, EXPLICIT, EXTRA

GUARD = ''.join(f'\n[Statedef {n}]\ntype = S\nmovetype = {"I" if n < 150 else "H"}'
                '\nphysics = N\nanim = 0\nctrl = 0\n' for n in (120, 130, 150, 151))
AIR = ''.join(f'\n[Statedef {n}]\ntype = A\nmovetype = {"I" if n == 700 else "H"}'
              '\nphysics = N\nanim = 0\nctrl = 0\n' for n in (700, 5020, 5030, 5050))
COUNTER = """
[Statedef 710]
type = S
movetype = A
physics = N
anim = 710
ctrl = 0
[State 710, counter]
trigger1 = Time = 0
"""
COUNTER_BOX = """
[Begin Action 710]
Clsn1Default: 1
Clsn1[0] = -18, -60, 18, 0
Clsn2Default: 1
Clsn2[0] = -10, -80, 10, 0
-1, 0, 0, 0, -1
"""
HELPER = """
[State 200, independent]
type = Helper
trigger1 = Time = 5
id = 19
stateno = 400
postype = p1
pos = 80,-30
keyctrl = 0
"""
ATTACK = """
[Statedef 400]
type = S
movetype = A
physics = N
anim = 300
ctrl = 0
[State 400, contact]
type = HitDef
trigger1 = Time = 0
attr = S, SP
hitonce = 0
damage = 17,1
guardflag = MA
pausetime = 0,0
guard.pausetime = 0,0
ground.hittime = 12
ground.velocity = 0
getpower = 7,2
givepower = 5,1
"""


def replace(text, old, new):
    check(text.count(old) == 1, 'fixture drift: ' + old)
    return text.replace(old, new)


def before(text, state, controller):
    label = f'[State {state}, wave]'
    return replace(text, label, f'[State {state}, test]\n{controller}\n' + label)


def change(text, frame, state):
    return before(text, -1, f'type = ChangeState\ntrigger1 = GameTime = {frame+5}\nvalue = {state}\nctrl = 0')


def scenario(seat, *, hits=3, gap=3, remove=1, ttl=12, flag='MAF', extra='', guard='',
             stop=0, shake=0, pause='', air_start=False, fall=False, variant='', again='', observe=False,
             counter='', trade=None, exit_at=None):
    base = (FIXTURE / 'shot.cns').read_text()
    air = (FIXTURE / 'shot.air').read_text() + EXTRA + COUNTER_BOX
    text = Case('hit', EXPLICIT).source(base)
    # Keep the same projectile in range. No callbacks or writes to engine slots.
    for old, new in [('projhits = 1', f'projhits = {hits}\nprojmisstime = {gap}\nhitflag = {flag}'),
                     ('projremove = 1', f'projremove = {remove}'),
                     ('projremovetime = 90', f'projremovetime = {ttl}'),
                     ('offset = 16,-60', 'offset = 80,-30'),
                     ('velocity = 8,0', 'velocity = 0,0'),
                     ('ground.velocity = -3', 'ground.velocity = 0'),
                     ('guard.velocity = -2', 'guard.velocity = 0'),
                     ('\npausetime = 0,0', f'\npausetime = {stop},{shake}'),
                     ('guard.pausetime = 0,0', f'guard.pausetime = {stop},{shake}')]:
        text = replace(text, old, new)
    if fall or air_start:
        extra += f'\nair.velocity = 0,-1\nfall = {int(fall)}\nair.fall = {int(fall)}'
        if fall and not air_start:
            text = replace(text, 'ground.velocity = 0', 'ground.velocity = 0,-1')
    if extra:
        text = replace(text, 'givepower = 12,8', 'givepower = 12,8\n' + extra)
    if again:
        text = replace(text, 'trigger1 = animelem = 2',
                       f'trigger1 = Time >= 5\ntrigger1 = Time < 17\ntrigger1 = {again} = 0')
    other = base + GUARD + AIR
    fire = ('10', '01')[seat]
    if air_start:
        other = replace(change(other, 1, 700), '[Statedef 5020]',
                        '[State 700, height]\ntype = PosSet\ntrigger1 = Time = 0\ny = -8\n[Statedef 5020]')
    if variant == 'launch':
        other = before(other, -1, 'type = ChangeState\ntrigger1 = StateNo = 5000\nvalue = 5030\nctrl = 0')
        other = replace(other, '[Statedef 5050]',
                        '[State 5030, lift]\ntype = HitVelSet\ntrigger1 = Time = 0\ny = 1\n[Statedef 5050]')
    if variant == 'release':
        other = before(other, -1, 'type = ChangeState\ntrigger1 = GameTime = 12\nvalue = 0\nctrl = 1')
    if pause:
        text = before(text, 200, f'type = {pause}\ntrigger1 = Time = 6\ntime = 3\nmovetime = 0\n' +
                      ('anim = -1\ndarken = 0\np2defmul = 1' if pause == 'SuperPause' else ''))
    if variant == 'default':
        text = replace(text, 'projmisstime = 3\n', '')
    if variant == 'doubleBox':
        air = replace(air, 'Clsn1Default: 1\nClsn1[0] = -14, -14, 14, 14',
                      'Clsn1Default: 2\nClsn1[0] = -14, -14, 14, 14\nClsn1[1] = -10,-10,10,10')
    if variant in ('pair', 'pairSame', 'reversePair', 'pairNP', 'pairHelper', 'helper', 'helperAgain'):
        wave = text[text.index('[State 200, wave]'):text.index('[State 200, finish]')]
        if variant in ('helper', 'helperAgain', 'pairHelper'):
            text = replace(text, wave, wave + HELPER if variant == 'pairHelper' else HELPER)
            text += ATTACK
            if variant == 'helperAgain':
                text = replace(text, 'trigger1 = Time = 0', 'trigger1 = Time = 0\ntrigger2 = Time = 3')
        else:
            second = replace(wave, 'damage = 40,3', 'damage = 17,1')
            if variant != 'pairSame':
                second = replace(second, 'projid = 9', 'projid = 10')
            if variant == 'pairNP':
                second = replace(second, 'attr = S, SP', 'attr = S, NP')
            text = replace(text, wave, second + wave if variant == 'reversePair' else wave + second)
    if counter in ('reverse', 'cancel', 'cancelLate'):
        controller = ('type = ReversalDef\nreversal.attr = SCA, AP\npausetime = 0,0\n'
                      if counter == 'reverse' else 'type = HitDef\nattr = S, NA\nhitflag = P\ndamage = 0\n')
        other = change(other, 6 if counter == 'cancelLate' else 1, 710) + COUNTER + controller
    if counter == 'immune':
        other = before(other, -1, 'type = NotHitBy\ntrigger1 = GameTime = 10\nvalue = , SP\ntime = 1')
    if trade:
        # Opposing pulse may arrive after the first root contact.
        n, points, at, offset, velocity = trade
        fire = '11'
        other = Case('hit', EXPLICIT).source(base)
        for old, new in [('projhits = 1', f'projhits = {n}'), ('projpriority = 2', f'projpriority = {points}'),
                         ('offset = 16,-60', f'offset = {offset},-30'), ('velocity = 8,0', f'velocity = {velocity},0')]:
            other = replace(other, old, new)
        text = replace(text, 'offset = 80,-30', f'offset = {at},-30')
    actors = [other, other]
    if observe:
        # Read once before commands, once before all launches and once after all.
        for marker, state, start in (('[State -1, wave]', -1, 0), ('velset = 0,0\n', 200, 5),
                                     ('[State 200, finish]', 200, 10)):
            reads = sample(state, start)
            text = replace(text, marker, marker + reads if start == 5 else reads + marker)
    actors[seat] = text
    return fire, actors, air


def play(binary, env, seat, options, observe):
    raw = run_case(binary, dict(env, GUARD=options.get('guard', '')), *scenario(seat, **options, observe=observe),
                   multi=True, hurt_exit=options.get('exit_at'))
    return [(raw[t, seat], raw[t, 1-seat]) for t in range(43)]


# Events describe independent expected contacts, not frames on which a trigger
# still returns zero, and not repeats of a pending debit during a pause.
# Map frame to (damage, power gained by launcher, power given, receiver projid).
HIT = (40, 30, 12, 9)
GUARD_HIT = (3, 10, 8, 9)
SECOND = (17, 30, 12, 10)
SAME_ID = (17, 30, 12, 9)
HELPER_HIT = (17, 7, 5, -1)
BOTH = (57, 37, 17, 9)


def contacts(*frames, value=HIT):
    return dict.fromkeys(frames, value)


def cases():
    normal = contacts(5, 8, 11)
    blocked = contacts(5, 8, 11, value=GUARD_HIT)
    for gap, frames in [(0, (5, 6, 7)), (1, (5, 6, 7)), (2, (5, 7, 9)), (3, (5, 8, 11)), (5, (5, 10, 15))]:
        for guard in ('', 'full'):
            yield f'gap{gap}' + ('Block' if guard else ''), dict(gap=gap, guard=guard), contacts(
                *frames, value=GUARD_HIT if guard else HIT)
    yield 'defaultGap', dict(variant='default'), contacts(5, 6, 7)
    yield 'single', dict(hits=1), contacts(5)
    yield 'numHits', dict(hits=1, extra='numhits = 3'), contacts(5)
    yield 'once', dict(extra='hitonce = 1'), normal
    yield 'boxes', dict(variant='doubleBox'), normal
    yield 'shake', dict(shake=4), normal
    yield 'stop0', dict(stop=2, gap=0), contacts(5, 7, 9)
    yield 'stop1', dict(stop=2, gap=1), normal
    yield 'stop3', dict(stop=2), contacts(5, 10, 15)
    yield 'stopGuard', dict(stop=2, guard='full'), contacts(5, 10, 15, value=GUARD_HIT)
    for pause in ('Pause', 'SuperPause'):
        yield pause, dict(pause=pause), contacts(5, 11, 14)
        yield pause+'Ready', dict(pause=pause, gap=2), contacts(5, 7, 12)
    yield 'early', dict(guard='early'), blocked
    yield 'release', dict(guard='early', variant='release'), {5: GUARD_HIT, 8: HIT, 11: HIT}
    yield 'ground', dict(flag='MA'), normal
    yield 'standingFall', dict(flag='MA', fall=True), contacts(5)
    yield 'standingF', dict(fall=True), normal
    yield 'air', dict(flag='MA', air_start=True), normal
    yield 'airNoA', dict(flag='MF', air_start=True), {}
    yield 'airFall', dict(flag='MA', air_start=True, fall=True), contacts(5)
    yield 'airF', dict(air_start=True, fall=True), normal
    yield 'launch', dict(variant='launch', fall=True, flag='MA'), contacts(5)
    yield 'launchF', dict(variant='launch', fall=True), normal
    yield 'minus', dict(flag='MAF-'), contacts(5)
    yield 'minusBlock', dict(flag='MAF-', guard='full'), contacts(5, value=GUARD_HIT)
    yield 'minusExit', dict(flag='MAF-', exit_at=1), normal
    yield 'exit0', dict(exit_at=0), normal
    yield 'exit1', dict(exit_at=1), normal
    yield 'last', dict(ttl=7), normal
    yield 'expired', dict(ttl=6), contacts(5, 8)
    for gate in ('NumProjID(9)', 'NumProj'):
        yield gate, dict(again=gate), contacts(5, 8, 11, 12, 15, 18)
    yield 'inert', dict(again='NumProj', remove=0), normal
    yield 'inertAgain', dict(again='NumProjID(9)', remove=0, hits=2, ttl=8), contacts(5, 8, 14, 17)
    yield 'expiresAgain', dict(again='NumProj', ttl=3), contacts(5, 9, 13)
    yield 'pair', dict(variant='pair', hits=1), {5: HIT, 6: SECOND}
    yield 'reversePair', dict(variant='reversePair', hits=1), {5: SECOND, 6: HIT}
    yield 'immune', dict(variant='pairNP', hits=1, counter='immune'), {5: SECOND, 6: HIT}
    yield 'sameId', dict(variant='pairSame', hits=1), {5: HIT, 6: SAME_ID}
    yield 'pair3', dict(variant='pair'), normal | contacts(6, 9, 12, value=SECOND)
    yield 'fastPair', dict(variant='pair', gap=0), contacts(5, 6, 7) | contacts(8, 9, 10, value=SECOND)
    yield 'helper', dict(variant='helper'), contacts(5, value=HELPER_HIT)
    yield 'helperAgain', dict(variant='helperAgain'), contacts(5, 8, value=HELPER_HIT)
    yield 'pairHelper', dict(variant='pairHelper', hits=1), contacts(5, value=BOTH)
    yield 'reversalHelper', dict(variant='helper', counter='reverse'), {}
    yield 'reversal', dict(counter='reverse'), normal
    yield 'floor', dict(extra='projreflection = 1'), normal
    yield 'cancel', dict(counter='cancel'), {}
    yield 'cancelLate', dict(counter='cancelLate'), contacts(5)
    yield 'trade', dict(trade=(3, 2, 40, 40, 0)), {}
    yield 'points', dict(trade=(1, 1, 80, 0, 0)), normal
    yield 'equal', dict(trade=(1, 2, 80, 0, 0)), contacts(5, 8)
    yield 'tradeWaiting', dict(trade=(1, 2, 80, -56, 22)), contacts(5, 8)


def pair(binary, env, side, options):
    control = play(binary, env, side, options, False)
    observed = play(binary, env, side, options, True)
    for t in range(43):
        for i in (0, 1):
            row = observed[t][i]
            check({**control[t][i], 'values': row['values']} == row, f'changed by observation at tick {t}')
    return observed


def check_payments(name, rows, schedule, both):
    # Last-contact triggers can stay at zero for several samples. Compare
    # pending and actual life/meter independently on every native tick.
    for f, (a, b) in enumerate(rows):
        def due(start):
            return 10 if name.endswith('Ready') and start == 7 else start + 1

        paid = sum(v[0] for t, v in schedule.items() if due(t) <= f and name not in ('exit0', 'cancelLate'))
        pending = sum(v[0] for t, v in schedule.items() if t <= f < due(t))
        event = schedule.get(f)
        meter = (20 + sum(v[1] for t, v in schedule.items() if t < f),
                 (20 if both else 0) + sum(v[2] for t, v in schedule.items() if t < f))
        check((a['life'], b['life'], b['pending']) == (1000, 1000-paid, pending), f'life/pending F{f}')
        check((a['power'], b['power']) == meter, f'meter F{f}')
        check(b['given'] == (event[2] if event else 0), f'pending meter F{f}')
        held = name.endswith('Ready') and f in (8, 9)
        projectile = event is not None and event != HELPER_HIT
        check((a['contact'] == 0 or a['other'] == 0) == (projectile or held), f'contact F{f}')
        if event:
            check(b['via'] == event[3] and b['guard'] == (event == GUARD_HIT), f'contact source F{f}')
            if projectile:
                check(a['last'] == event[3] and b['attacker'] == a['root'], f'contact attribution F{f}')
                if event[3] == 9:
                    check((a['hit'], a['blocked']) == ((-1, 0) if event == GUARD_HIT else (0, -1)),
                          f'hit/guard trigger F{f}')
                else:
                    check(a['other'] == 0 and a['contact'] == -1, f'last-contact ID filter F{f}')


def check_counts(name, side, rows, options):
    previous = [0, 0, 0]
    births = []
    for f, (a, b) in enumerate(rows):
        for owner in (a, b):
            ids = [s['id'] for s in owner['shots'] if s['status'] == 0]
            check(owner['post'] == [len(ids), ids.count(9), ids.count(10)], f'active count F{f}')
            check(all(s['side'] == owner['seat'] and s['owner'] == owner['root'] and
                      s['active'] == (s['status'] == 0) for s in owner['shots']), f'ownership F{f}')
        v = a['values']
        if not options.get('pause') or f <= 6:
            check(v[:3] == previous and v[4] == f+5, f'negative state F{f}')
            if f <= 17:
                check(v[5:8] == previous and v[8:10] == v[13:15] == [f, f+5], f'positive state F{f}')
                births.extend([f] * (v[10] - v[5]))
        previous = a['post']
        if not options.get('trade'):
            check(not b['shots'] and all(s['pos'] == [40*(1-2*side), -30, 0] and
                                         s['facing'] == 1-2*side for s in a['shots']), f'position F{f}')
    if 'again' not in options:
        variant = options.get('variant')
        number = (2 if variant in ('pair', 'reversePair', 'pairSame', 'pairNP')
                  else 0 if variant in ('helper', 'helperAgain') else 1)
        check(births == [5]*number, 'controller count')
    if 'again' in options:
        expected = {'inertAgain': [5, 14], 'inert': [5], 'expiresAgain': [5, 9, 13]}.get(name, [5, 12])
        check(births == expected, 'relaunch order')
        for f in expected[1:]:
            old, new = rows[f][0]['shots']
            check(old['id'] == new['id'] == 9 and not old['active'] and old['action'] in (301, 302)
                  and new['active'] and new['age'] == 1, 'ending beside new wave')
        if not options.get('remove', 1):
            for f in range(8 if name == 'inertAgain' else 11, 13 if name == 'inertAgain' else 17):
                shot, = rows[f][0]['shots']
                check(shot['active'] and shot['hits'] == 0, f'active but spent F{f}')


def check_single(name, rows, options, schedule):
    # Apply only to one stationary, removable Projectile. No trades, no
    # cancellation, no reissue, no helper and no second attack controller.
    hits, ttl = options.get('hits', 3), options.get('ttl', 12)
    gap = 0 if name == 'defaultGap' else options.get('gap', 3)
    stop = options.get('stop', 0)
    age = wait = hold = 0
    removed = None
    for f, (a, _) in enumerate(rows):
        shots = a['shots']
        if f < 5 or removed and f >= removed[0] + removed[2]:
            check(not shots, f'outside lifetime F{f}')
            continue
        p, = shots
        if removed and f >= removed[0]:
            check(not p['active'] and p['action'] == removed[1], f'ending F{f}')
            continue
        if ttl == age:
            removed = f, 302, 2
            check((p['action'], p['status'], p['hits']) == (302, 3, hits), 'expired before next contact')
            continue
        paused = bool(options.get('pause')) and 7 <= f <= 9
        if f in schedule:
            check(not hold and not wait and hits > 0, f'ineligible repeated hit F{f}')
            hits -= 1
            hold, wait = stop, gap
            if hits == 0:
                removed = f + max(1, stop), 301, 3
        if not paused:
            if hold:
                hold -= 1
            else:
                age += 1
                wait = max(0, wait-1)
        check((p['action'], p['hits'], p['status'], p['paused'], p['initial']) ==
              (300, hits, int(hits == 0), paused, options.get('hits', 3)), f'physical row F{f}')
        check((p['gap'], p['wait'], p['hold'], p['ttl'], p['age']) ==
              (gap, wait, hold, ttl-age, age), f'clocks F{f}')
    check(removed is not None, 'no ending')


def check_reaction(name, rows, options):
    a, b = rows[5]
    target = rows[7][1]
    if options.get('air_start'):
        check(rows[4][1]['air'] and target['air'] and target['pos'][1] == -8, 'static airborne box')
    if options.get('fall'):
        check(b['fall'] and not b['kind'] and target['kind'] == 2 and target['fall'], 'fall eligibility')
    if name in ('launch', 'launchF'):
        check(not b['air'] and target['state'] == 5030 and target['air'] and target['pos'][1] == -2,
              'receiver did not lift via HitVelSet')
    if name in ('standingFall', 'standingF'):
        check(not target['air'] and target['state'] == 5000, 'standing fall marker')
    if name in ('ground', 'air', 'minus', 'gap3', 'early', 'minusBlock'):
        check(target['hurt'] and target['stun'] > 0 and target['kind'] == 1 and not target['fall'], 'normal stun')
    if name in ('early', 'release'):
        check(b['state'] == 150 and target['state'] == (150 if name == 'early' else 0), 'guard transition')
    if name == 'numHits':
        check(b['combo'] == 3 and b['count'] == 1, 'combo display vs actual hits')
    if name == 'once':
        check(a['shots'][0]['once'] == 1, 'hitonce flag')
    if name == 'shake':
        check([r[1]['hold'] for r in rows[5:9]] == [4, 3, 2, 4], 'target shake')
    if options.get('counter') == 'reverse':
        check(rows[4][1]['state'] == 710 and not a['reversed'], 'reversal setup')
    if 'helper' in name.lower():
        h, = a['helpers']
        check(h['n'] == 19 and h['id'] != a['root'] and h['age'] == 1, 'helper spawn')
        if name == 'reversalHelper':
            check(h['rev'] == b['moveHit'] == 1 and h['once'] == -1, 'expected Helper reversal')
        else:
            check(h['hit'] == 1 and h['count'] == 1, 'helper first hit')
            if name == 'pairHelper':
                check(b['combo'] == 2 and len(a['shots']) == 1, 'same-tick helper + wave')
            else:
                later, = rows[8][0]['helpers']
                check(h['id'] == b['attacker'] == later['id'] and
                      later['count'] == (2 if name == 'helperAgain' else 1), 'helper hitdef renewal')


def check_clash(name, rows):
    if name in ('cancel', 'cancelLate'):
        f = 5 if name == 'cancel' else 6
        a = rows[f][0]
        shot, = a['shots']
        check(a['cancel'] == 0 and shot['status'] == 2 and shot['hits'] == 8-f and
              rows[f+1][0]['shots'][0]['action'] == 303, 'P cancellation')
    if name == 'trade':
        for f in range(5, 8):
            for a in rows[f]:
                p, = a['shots']
                check((p['hits'], p['points'], p['wait']) == (7-f, 2, 0) and
                      (a['cancel'] == 0) == (f == 7), 'three trades')
        check(all(r['shots'][0]['action'] == 303 for r in rows[8]), 'trade ending')
    if name in ('points', 'equal', 'tradeWaiting'):
        f = 6 if name == 'tradeWaiting' else 5
        a, b = rows[f]
        survivor, = a['shots']
        check(b['cancel'] == 0 and b['shots'][0]['hits'] == 0 and
              (survivor['hits'], survivor['points']) == ((2, 1) if name == 'points' else (1, 2)),
              'trade before player collision')
        if f == 6:
            check((rows[5][0]['shots'][0]['wait'], survivor['wait']) == (2, 1), 'trade during gap')


def verify(name, side, options, schedule, samples):
    rows = samples[5:]
    check_payments(name, rows, schedule, bool(options.get('trade')))
    check_counts(name, side, rows, options)
    check_reaction(name, rows, options)
    check_clash(name, rows)
    if (not options.get('trade') and not options.get('again')
            and not options.get('counter', '').startswith('cancel')
            and options.get('variant') in (None, 'default', 'doubleBox', 'release', 'launch')):
        check_single(name, rows, options, schedule)


def suite(binary, env):
    def packed(value):
        return json.dumps(value, sort_keys=True, separators=(',', ':'), ensure_ascii=False).encode()

    base = [(FIXTURE / f'shot.{ext}').read_text(encoding='utf8') for ext in ('cns', 'air')]
    fingerprint = sha256(packed(base)).hexdigest()
    review = json.loads((FIXTURE / 'policy.json').read_bytes())['projectileInteractions']
    check(fingerprint == review['reviewedSourceSha256'], 'unexpected public source')
    matrix = list(cases())
    check(len(matrix) == len({n for n, _, _ in matrix}) == 65, 'case coverage')
    digest = sha256()
    exits = {}

    def run(task):
        name, side, options, schedule = task
        try:
            rows = pair(binary, env, side, options)
            verify(name, side, options, schedule, rows)
            source = scenario(side, **options)
            data = packed([name, side, options, source, rows])
            return sha256(data).digest(), rows[:11] if name in ('exit0', 'exit1') else None
        except Exception as exc:
            raise ValueError(f'{name} P{side+1}: {exc}') from exc

    tasks = [(name, side, options, schedule) for name, options, schedule in matrix for side in (0, 1)]
    # Each process has fresh actors and data. Reduce strictly in matrix order.
    with ThreadPoolExecutor(max_workers=3) as pool:
        for (name, side, _, _), (data, prefix) in zip(tasks, pool.map(run, tasks), strict=True):
            digest.update(data)
            if prefix:
                exits[name, side] = prefix
    for side in (0, 1):
        check(exits['exit0', side] == exits['exit1', side], 'prepayment observations differ')
    return dict(fixtureSha256=fingerprint, cases=len(matrix), pairedCases=len(tasks), runs=2*len(tasks),
                contactFramesPerSeat=sum(len(events) for _, _, events in matrix),
                matrixSha256=digest.hexdigest())


if __name__ == '__main__':
    main(__doc__, suite, multi=True)
