"""Pinned, blank two-player tests for projectile life, meter and KO timing."""
from hashlib import sha256
import json

from owner_count_fixture import policy, source
from reference_p1 import FIXTURE, check, main, run_case
from mugen_importer.combat import compile_character
from mugen_importer.projectile_interactions import KEY


def reads(state, base):
    # The EnemyNear reads distinguish individual character execution from a
    # global payment phase. IgnoreHitPause observes personal hitstop only.
    expressions = ('GameTime', 'Time', 'Life', 'Power', 'Alive', 'NumProj', 'NumProjID(9)',
                   'EnemyNear, Life', 'EnemyNear, Power', 'EnemyNear, Alive')
    return ''.join(f'[State {state}, observe]\ntype = VarSet\ntrigger1 = 1\n'
                   f'ignorehitpause = 1\nvar({i}) = {expr}\n'
                   for i, expr in enumerate(expressions, base))


def scenario(seat, path, variant, observe):
    text, air = source(path)
    if variant in ('hitstop', 'stopKO'):
        text = text.replace('pausetime = 0,0', 'pausetime = 0,3')
    if variant == 'waveStop':
        text = text.replace('pausetime = 0,0', 'pausetime = 3,0')
    if variant in ('Pause', 'SuperPause', 'pauseKO'):
        controller = 'Pause' if variant == 'pauseKO' else variant
        addition = (f'[State 200, stop]\ntype = {controller}\ntrigger1 = Time = 9\n'
                    'time = 3\nmovetime = 0\n')
        if controller == 'SuperPause':
            addition += 'anim = -1\ndarken = 0\np2defmul = 1\n'
        text = text.replace('[State 200, finish]', addition + '[State 200, finish]')
    actors = [text, text]
    if path == 'block':
        for n in (120, 130, 150, 151):
            actors[1-seat] += (f'\n[Statedef {n}]\ntype = S\nmovetype = {"I" if n < 150 else "H"}'
                               '\nphysics = N\nanim = 0\nctrl = 0\n')
    if variant in ('KO', 'overkill', 'stopKO', 'pauseKO', 'doubleKO', 'survive'):
        life = (3 if path == 'block' else 40) - int(variant == 'overkill') + int(variant == 'survive')
        control = f'[State -1, low life]\ntype = LifeSet\ntrigger1 = GameTime = 5\nvalue = {life}\n'
        actors[1-seat] = actors[1-seat].replace('[State -1, wave]', control + '[State -1, wave]')
    if variant in ('cross', 'doubleKO'):
        if variant == 'doubleKO':
            actors[seat] = actors[1-seat]
        # At birth the two collision boxes have already crossed. The two
        # attack boxes remain unchanged and can hit the opposing roots.
        air = air.replace('Clsn2[0] = -8, -8, 16, 8', 'Clsn2[0] = 30, -8, 32, 8')
    if variant == 'cap':
        for i in (seat, 1-seat):
            control = '[State -1, meter]\ntype = PowerSet\ntrigger1 = GameTime = 5\nvalue = 2997\n'
            actors[i] = actors[i].replace('[State -1, wave]', control + '[State -1, wave]')
    if observe:
        for anchor, state, start in [('[State -1, wave]', -1, 0), ('[State 200, wave]', 200, 10),
                                     ('[State 200, finish]', 200, 20)]:
            actors = [a.replace(anchor, reads(state, start) + anchor) for a in actors]
    return actors, air


def play(binary, env, seat, path, variant, observe):
    both = path == 'cancel' or variant in ('cross', 'doubleKO')
    fire = '11' if both else ('10', '01')[seat]
    limit = variant if variant in ('11', '12', '13') else ''
    return run_case(binary, dict(env, GUARD=str(int(path == 'block')), LIMIT=limit), fire,
                    *scenario(seat, path, variant, observe), payment=True,
                    hurt_exit={'exit0': 0, 'exit1': 1}.get(variant))


def pair(binary, env, seat, path, variant, digest):
    raw = play(binary, env, seat, path, variant, False)
    observed = play(binary, env, seat, path, variant, True)
    ordered = []
    for t in range(43):
        for side in (0, 1):
            row = observed[t, side]
            check({**raw[t, side], 'values': row['values']} == row,
                  f'{path}/{variant} at {t} changed under observation')
            ordered.append(row)
    digest.update(json.dumps([seat, path, variant, scenario(seat, path, variant, False), ordered],
                             separators=(',', ':'), sort_keys=True).encode())
    return [(observed[f+5, seat], observed[f+5, 1-seat]) for f in range(38)]


def balance(row):
    return row['life'], row['power'], row['pending'], row['earned'], row['received']


def zero(rows, path):
    clash = path == 'cancel'
    for frame, (a, b) in enumerate(rows):
        check(balance(a) == (1000, 20, 0, 0, 0) and balance(b) == (1000, 20 if clash else 0, 0, 0, 0),
              f'{path} paid without player contact at F{frame}')
        check(a['contact'] == b['contact'] == -1, 'unexpected contact')
        if clash:
            for owner in (a, b):
                check(owner['post'] == [0, 0, 0] and (owner['cancel'] == 0) == (5 <= frame <= 16),
                      f'expected both trades F{frame}')
    if not clash:
        end = 34 if path == 'edgeRepeat' else 9
        old, new = rows[end][0], rows[end+1][0]
        check(old['values'][15:17] == [1, 1] and old['post'][0] == 0 and
              old['slots'][0]['action'] == 302 and new['values'][15:17] == [0, 0] and
              new['post'][0] == 1, 'expected inert ending then re-emission')


def simultaneous(rows, lethal):
    life = 40 if lethal else 1000
    for side in (0, 1):
        before, paid, decision = (rows[f][side] for f in (9, 10, 11))
        check(before['hit'] == 0 and before['post'][0] == 0 and before['cancel'] == -1 and
              balance(before) == (life, 20, 40, 30, 12), 'crossing waves must hit both')
        check(balance(paid) == (life-40, 62, 0, 0, 0) and paid['alive'] == (not lethal) and
              paid['finish'] == 0 and decision['finish'] == (2 if lethal else 0) and
              decision['winner'] == -1, 'two-sided KO order')
        # Equal run priority. P2 observes the previous actionRun's Life and
        # Power changes, but the other Alive flag waits for actionFinish.
        check(paid['values'][2:5] == [life, 20, 1] and
              paid['values'][7:10] == ([life, 20, 1] if side == 0 else [life-40, 62, 1]),
              'cross-seat controller order')
        check(all(balance(r[side]) == balance(paid) for r in rows[11:]), 'duplicate debit')


def clock(rows, path, variant, seat):
    # These three limits reach zero at contact, commit or one tick later.
    # The early timeout can turn an attempted guard into a hit.
    end = int(variant) - 2
    guard = path == 'block' and end > 9
    damage, get, give = (3, 10, 8) if guard else (40, 30, 12)
    a, b = rows[9]
    check(a['contact'] == 0 and a['guarded'] == (0 if guard else -1) and
          balance(a) == (1000, 20, 0, get, 0) and balance(b) == (1000, 0, damage, 0, give),
          'timeout contact')
    for f in range(8, 13):
        a, b = rows[f]
        finish = (0, -1) if f < end else (4, -1) if f < 11 else (3, seat)
        check((a['finish'], a['winner']) == finish and a['clock'] == max(end-f, 0), 'timeout verdict')
        if f >= 10:
            check(balance(a) == (1000, 20+(get if end > 10 else 0), 0, 0, 0) and
                  balance(b) == (1000-damage, give if end > 10 else 0, 0, 0, 0),
                  'terminal power discard')
    check(rows[10][0]['post'][0] == int(end > 10), 'timeout re-emission')


def contact(rows, path, variant, seat):
    block = path == 'block'
    lethal = variant in ('KO', 'overkill', 'stopKO', 'pauseKO')
    pause = variant in ('Pause', 'SuperPause', 'pauseKO')
    shake = variant in ('hitstop', 'stopKO')
    cap = variant == 'cap'
    damage = 3 if block else 40
    life = 1000
    if lethal or variant == 'survive':
        life = damage + int(variant == 'survive') - int(variant == 'overkill')
    guard = block and not lethal
    get, give = (10, 8) if guard else (30, 12)
    first_power, second_power = (3000, 2997) if cap else (20, 0)
    total, received = min(first_power + get, 3000), min(second_power + give, 3000)
    commit = 13 if pause else 10
    loss = 0 if variant == 'exit0' else min(damage, life)
    on_entry = rows[0][0]['values']
    check(on_entry[3] == (2997 if cap else 0) and on_entry[13] == on_entry[23] == first_power,
          'StateDef entry power is immediate')
    a, b = rows[9]
    check(a['hit'] == (-1 if guard else 0) and a['guarded'] == (0 if guard else -1)
          and a['contact'] == 0 and b['guardedHit'] == guard and b['guardKO'] == (block and lethal)
          and b['state'] == (150 if guard else 5000),
          'wrong native hit branch')
    check(balance(a) == (1000, first_power, 0, get, 0) and
          balance(b) == (life, second_power, min(damage, life), 0, give) and b['alive'],
          'wrong contact liability')
    check(a['post'] == [0, 0, 0] and a['slots'][0]['action'] == 300 and
          a['values'][15:17] == [1, 1], 'contact count')
    for f in range(9, commit+2):
        a, b = rows[f]
        check((a['super'], a['pause']) == (
            (13-f if variant == 'SuperPause' and 10 <= f < 13 else 0),
            (13-f if variant in ('Pause', 'pauseKO') and 10 <= f < 13 else 0)), 'wrong stop timer')
        check(b['shake'] == (max(0, 12-f) if shake else 0) and b['hitPause'] == 0, 'hit shake')
        if f == 9:
            continue
        check(balance(a) == (1000, total, 0, 0, 0) and
              balance(b) == (life - (loss if f >= commit else 0), received,
                             min(damage, life) if f < commit else 0, 0, 0), 'life or power not settled once')
        check(b['alive'] == (not lethal or f < commit) and
              (a['finish'], a['winner']) == ((1, seat) if lethal and f > commit else (0, -1)), 'KO order')
        if f < commit:
            check(a['paused'] and b['paused'] and a['contact'] == 0 and a['post'][0] == 0 and
                  a['values'][0] == 14 and b['values'][0] == 14, 'paused controller advanced')
    a, b = rows[commit]
    check(a['values'][0] == b['values'][0] == commit+5 and a['values'][10:12] == [commit+5, 10]
          and a['values'][20:22] == [commit+5, 10], 'stale sample')
    check(a['values'][5:7] == a['values'][15:17] == [0, 0] and a['values'][25:27] == [1, 1]
          and a['post'] == [1, 1, 0] and a['hitPause'] == 0, 're-emission')
    if variant == 'waveStop':
        check([(rows[f][0]['slots'][0]['action'], rows[f][0]['slots'][0]['hold']) for f in range(9, 13)]
              == [(300, 2), (300, 1), (300, 0), (301, 0)] and len(a['slots']) == 2, 'wave hitpause')
    else:
        check(sorted(p['action'] for p in a['slots']) == [300, 301], 're-emission with old visual')
    # Attacking root acts first on either seat. Its own meter is credited
    # after the positive controller, before the defender's -1 executes.
    check(all(a['values'][i+3] == (total if pause else first_power) and
              a['values'][i+7:i+10] == [life, received if pause else second_power, 1]
              for i in (0, 10, 20)) and
          b['values'][2:5] == [life, received if pause else second_power, 1] and
          b['values'][7:10] == [1000, total, 1], 'actionRun visibility')
    if lethal:
        later, victim = rows[commit+4]
        check(later['hit'] == 0 and later['earned'] == 30 and victim['received'] == 12 and
              victim['pending'] == 0, 'post-KO collision missing')
        check(all((u['power'], v['power'], v['life']) == (total, received, 0)
                  for u, v in rows[commit:]), 'payment after KO')
    elif variant == 'survive':
        check(rows[14][1]['pending'] == 1 and rows[14][0]['hit'] == 0 and
              balance(rows[15][1]) == (0, received+12, 0, 0, 0) and rows[15][0]['power'] == total+30
              and rows[16][0]['finish'] == 1, 'second shot lethal boundary')
    else:
        for f, (u, v) in enumerate(rows):
            paid = sum(f >= commit+5*i for i in range(3))
            if f >= commit:
                check((u['power'], v['power'], v['life']) ==
                      (min(3000, first_power+get*paid), min(3000, second_power+give*paid), life-loss*paid),
                      f'unexpected cumulative payment at {f}')

def audited_source():
    # Prove that both neutral exits below use one real importer receipt.
    # The common reaction is supplied by the engine harness, outside it.
    text, air = source('hit')
    settings = policy(text, air)
    for seat in (0, 1):
        for variant in ('exit0', 'exit1'):
            check(scenario(seat, 'hit', variant, False) == ([text, text], air), 'different source pair')

    def compile_shot():
        return compile_character({'shot.cns': text}, air, settings, 'WaveProbe', 'wave-probe')

    fighter, _, report = compile_shot()
    check(not report['gaps'] and len(fighter['moves']) == 1 and
          report[KEY]['linked'][0]['countSource'] == 'ikemenP1Active' and
          'paymentSource' not in fighter['moves'][0]['projectiles'][0], 'unexpected baseline')
    settings[KEY]['projectiles'][0]['paymentSource'] = 'ikemenDeferred'
    fighter, binding, rejected = compile_shot()
    check(not fighter['moves'] and not binding and not rejected[KEY]['linked'] and
          not rejected['releaseAccepted'] and any('paymentSource' in gap['reason'] for gap in rejected['gaps']),
          'an unsupported payment request must fail closed')
    return settings[KEY]['reviewedSourceSha256']


def suite(binary, env):
    audited = audited_source()
    fixture = [(FIXTURE / name).read_text(encoding='utf8') for name in ('shot.cns', 'shot.air')]
    fingerprint = sha256(json.dumps(fixture, ensure_ascii=False, separators=(',', ':')).encode()).hexdigest()
    policy = json.loads((FIXTURE / 'policy.json').read_text(encoding='utf8'))
    check(fingerprint == policy['projectileInteractions']['reviewedSourceSha256'], 'Unreviewed source')
    digest = sha256()
    cases = set()

    def run(side, path, variant='base'):
        key = (side, path, variant)
        check(key not in cases, 'duplicate case')
        cases.add(key)
        try:
            rows = pair(binary, env, side, path, variant, digest)
            if path in ('expire', 'cancel', 'edgeRepeat'):
                zero(rows, path)
            elif variant in ('cross', 'doubleKO'):
                simultaneous(rows, variant == 'doubleKO')
            elif variant.isnumeric():
                clock(rows, path, variant, side)
            else:
                contact(rows, path, variant, side)
            return rows
        except ValueError as exc:
            raise ValueError(f'{key} {exc}') from exc

    # For both-fire inputs the same process checks P1 and P2.
    run(0, 'cancel')
    run(0, 'hit', 'cross')
    run(0, 'hit', 'doubleKO')
    for side in (0, 1):
        for path in ('last', 'expire', 'edgeRepeat'):
            run(side, path)
        for path in ('hit', 'block'):
            for variant in ('base', 'survive', 'KO', 'overkill', 'cap', 'hitstop', 'waveStop', 'stopKO',
                            'Pause', 'SuperPause', 'pauseKO', '11', '12', '13'):
                run(side, path, variant)
        # Identical audited inputs, command stream and all observations up
        # to contact. Only a receiver-side common state differs at execution.
        fast, slow = (run(side, 'hit', v) for v in ('exit0', 'exit1'))
        check(fast[:10] == slow[:10], 'receiver common state control failed')
        check(fast[10][1]['state'] == slow[11][1]['state'] == 0 and slow[10][1]['state'] == 5000 and
              (fast[10][1]['life'], slow[10][1]['life']) == (1000, 960), 'receiver ambiguity missing')
    check(len(cases) == 69, 'incomplete payment matrix')
    return dict(fixtureSha256=fingerprint, reviewedSourceSha256=audited, ownerFramesPerCase=38, pairedCases=len(cases),
                runs=2*len(cases), matrixSha256=digest.hexdigest())


if __name__ == '__main__':
    main(__doc__, suite, payment=True)
