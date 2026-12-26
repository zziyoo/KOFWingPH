"""Offline State 9001 evidence gate. Run python tools/CloneZero/state9001/gate.py."""
import hashlib
import json
from pathlib import Path

import fixture

DOC = Path(__file__).resolve().parents[3] / 'docs/clone-zero-import/state9001-native.json'
ROOT = 'id st tm x y f lf pw hp sh ghd gvx gvy v5 fv1 ha pz'.split()
HELPER = 'id p parentId st tm x y f lf pw hp sh ghd pz'.split()
CONTACT = 'id st an ha hd ghd sh gvx gvy'.split()
SCHEMA = {
    'setup': 'Stage x=-110/+110. p1/p2 suffix is Zero seat. Fixture clock 21 fires SP, repeat also fires at 23. Strike clocks 32/38 are S,NA. Miss uses AP immunity.',
    'fields': 'st state, tm state time, f facing, lf life, pw power, hp hitpause, sh hitshake, ghd pending damage, gvx/gvy GetHitVar velocity, ha HitDef attr, hd damage, pz pauseBool.',
    'frame': 'rel p1Keys p2Keys pause zero opponent helpers observer helperObserver projectiles'.split(),
    'zero/opponent': ROOT,
    'helpers': HELPER,
    'observer': ('gameTime opponentId zeroId opponentNumProj zeroNumProj '
                 'opponentHitByProj opponentHitById zeroHitByProj zeroHitById '
                 'opponentProjHitTime8100 zeroProjHitTime9001').split(),
    'helperObserver': 'id st hitByProj hitById numProj'.split(),
    'projectiles': 'ownerId projId teamSide facing x y localVx vy time hits'.split(),
    'contacts': ['rel', *CONTACT],
    'phases': {
        'frame': 'before-command, rel 0 = first RoundState 2. Excludes ambient helper 8000.',
        'observer': 'opponent -2 before firing. clock 1 = rel 0. GetHitVar persists after contact.',
        'projectiles': 'active NumProj/ProjVar for each root. x is camera-relative. World vx = facing * localVx.',
        'contacts': 'after-collision, ghd != 0 or strike state 8101',
        'events': 'native sequence, [rel,kind,actorId,...] including intra-tick changes',
    },
    'events': {
        'state_change': ['from', 'to'],
        'helper_create': ['id', 'state', 'parentId'],
        'destroyself_call': ['state', 'time', 'accepted', 'self'],
        'char_remove': ['state'],
        'hitby_apply': ['attr', 'not', 'applied'],
    },
}


def require(condition, description):
    if not condition:
        raise ValueError(description)


def digest(data):
    return hashlib.sha256(json.dumps(data, sort_keys=True, separators=(',', ':'),
                                     allow_nan=False).encode()).hexdigest()



def check_case(case, mode, seat):
    scenario = fixture.scenario(mode, seat)
    name = scenario['name']

    def check(condition, label):
        require(condition, f'{name} {label}')

    check(case['scenario'] == scenario and case['rs2'] == 123, 'scenario')
    cns = fixture.windows_bytes(fixture.states(mode))
    check(case['fixtureSha256'] == hashlib.sha256(cns).hexdigest(), 'fixture')
    frames = case['frames']
    check([f[0] for f in frames] == list(range(107)), 'missing or reordered ticks')
    z, d = frames[0][4][0], frames[0][5][0]
    sign = 1 if seat == 1 else -1
    events = case['events']
    created = [e for e in events if e[1] == 'helper_create']
    check(len(created) == 1, 'helper count')
    h = created[0][3]
    check(len({z, d, h}) == 3 and created[0] == [25, 'helper_create', z, h, 9000, z],
          'helper ownership')
    reflected = mode not in ('strike', 'strike_late')
    frozen = 4 if mode == 'pause' else 0
    hit = reflected and mode != 'miss'
    impact = 43 + frozen
    changes = [e for e in events if e[1] == 'state_change' and e[2] == h]
    expected = [[25, 'state_change', h, 0, 9000]]
    if reflected:
        expected += [[31, 'state_change', h, 9000, 5000], [31, 'state_change', h, 5000, 9001]]
    check(changes == expected, 'HitOverride path')
    check([e for e in events if e[1] == 'state_change' and e[-1] == 9001] ==
          (expected[-1:] if reflected else []), 'duplicate 9001')
    destroy = [e for e in events if e[1] == 'destroyself_call' and e[2] == h]
    check(len(destroy) == 1 and destroy[0][-2:] == [True, True], 'DestroySelf')
    end = destroy[0][0]
    state = 9001 if reflected else 9000
    check([e for e in events if e[1] == 'char_remove' and e[2] == h] ==
          [[end, 'char_remove', h, state]], 'removal')
    if reflected:
        check(destroy[0][:5] == [35 + frozen, 'destroyself_call', h, 9001, 3],
              '9001 lifetime')
        check(frames[32][8] == [h, 9001, 8100, d, 0], 'helper GetHitVar')
        check(frames[32][4][13:15] == [0, 1], 'parent damage context')
    elif mode == 'strike':
        check(end == 48, 'idle expiry')

    filters = [e for e in events if e[1] == 'hitby_apply']
    ap_end = 31 if reflected else end
    masks = [[t, 'hitby_apply', h, 18695, False, True] for t in range(25, ap_end + 1)]
    if reflected:
        masks += [[t, 'hitby_apply', h, 32711, True, True]
                  for t in (32, 33, 34 + frozen, 35 + frozen)]
    check(filters == masks, 'AP filter / immunity')
    check([(f[0], f[3]) for f in frames if f[3]] ==
          ([(34, 4), (35, 3), (36, 2), (37, 1)] if frozen else []), 'pause')
    if frozen:
        check(all(f[4][2] == 22 and f[6][0][4] == 2 for f in frames[34:39])
              and all(f[4][-1] and f[6][0][-1] for f in frames[35:39]), 'paused clocks')
    damage_tick = {'repeat': 40, 'strike_late': 39}.get(mode)
    for f in frames:
        t, k1, k2, _, zero, dummy, helpers, obs, witness, shots = f
        keys = ['', '']
        for key in scenario['inputs']:
            if 0 <= t - key['startRS2'] < key['lenRS2']:
                keys[key['seat']] = ''.join(key['buttons'])
        check([k1, k2] == keys, f'input {t}')
        check(len(zero) == len(dummy) == len(ROOT) and zero[0] == z and dummy[0] == d,
              f'root identity {t}')
        check(obs[:3] == [125 + t, d, z], f'fixture clock/actors {t}')
        check(obs[3:5] == [sum(p[0] == owner for p in shots) for owner in (d, z)],
              f'NumProj {t}')
        check(zero[7] == (208 if t >= 13 else 0), f'Zero power {t}')
        check(dummy[6:8] == ([889, 20] if hit and t >= impact + 2 else [1000, 0]),
              f'fixture life/power {t}')
        check(zero[6] == (1457 if damage_tick and t >= damage_tick else 1500),
              f'Zero life {t}')
        if damage_tick is None or t < damage_tick - 1:
            check(obs[7:9] == [-1, -1], f'self hit {t}')
        if t == 13:
            check(zero[1:3] == [1000, 1] and zero[3:6] == [-110 * sign, 0, sign]
                  and dummy[3:6] == [110 * sign, 0, -sign], 'entry/position')
        if t >= 25:
            check(len(helpers) == int(26 <= t <= end), f'helper presence {t}')
            if helpers:
                helper = helpers[0]
                check(helper[:4] == [h, seat, z, 9001 if reflected and t >= 32 else 9000],
                      f'helper identity {t}')
                if witness:
                    check(witness[:2] == [h, helper[3]] and witness[-1] == 0,
                          f'helper observer {t}')
        if not reflected:
            check(not shots and obs[5:7] == [-1, -1], f'strike spawned projectile {t}')
        if hit and t == impact + 1:
            check(obs[5:7] == [9001, z] and dummy[1:3] == [5000, 0] and
                  dummy[9:13] == [3, 111, 7 * sign, -9], 'recipient/knockback')

    contacts = case['contacts']
    check(bool(contacts), 'empty collision channel')
    if reflected:
        check(len(contacts) == 1 + int(hit) + int(mode == 'repeat'), 'collision count')
        check(contacts[0] == [31, h, 9000, 9000, 0, 0, 43, 2, -2 * sign, 0],
              'incoming collision')
        check(frames[32][7][-2] == 0 and frames[32][6][0][10:13] == [0, 2, 43],
              'incoming contact clock')
        if hit:
            check(contacts[-1] == [impact, d, 0, 0, 0, 0, 111, 3, 7 * sign, -9],
                  'return collision')
            check([f[5][9] for f in frames[impact + 1:impact + 5]] == [3, 2, 1, 0],
                  'recipient hitshake')
        else:
            check(len(contacts) == 1 and all(f[7][5:7] == [-1, -1] for f in frames),
                  'unexpected return contact')
    else:
        swing = 31 if mode == 'strike' else 37
        check([swing, d, 8101, 8101, 65, 43, 0, 0, 0, 0] in contacts,
              'missing active S,NA')
        if mode == 'strike':
            check(all(c[1] == d for c in contacts), 'early strike connected')
        else:
            check(end == 38 and frames[swing + 1][7][7:9] == [-1, d] and
                  frames[swing + 2][4][6] == 1457, 'late strike target')
        return

    # Match both root and TeamSide, and trace the two distinct projectile IDs.
    by_id = {8100: [], 8102: [], 9001: []}
    for frame in frames:
        for shot in frame[-1]:
            owner, pid, team, facing, x, y, vx, vy, age, hits = shot
            returning = pid == 9001
            check(pid in by_id, 'unexpected projectile')
            check((owner, team) == ((z, seat) if returning else (d, 3 - seat)),
                  'projectile ownership')
            check((facing, vx, vy, y, hits) ==
                  ((sign, 12, 0, -65, 1) if returning else (-sign, 10, 0, -65, 1)),
                  'projectile velocity/facing')
            # ProjVar reports a 0.5 screen-space offset on the last two recoil ticks.
            shift = 0.5 if mode == 'repeat' and frame[0] >= 42 else 0
            check(sign * x - shift == (-55 + 12 * age if returning else 95 - 10 * age),
                  'projectile displacement')
            by_id[pid].append((frame[0], age))
    check(by_id[8100] == [(20 + a, a) for a in range(1, 12)], 'incoming lifetime')
    if mode != 'repeat':
        check(not by_id[8102], 'unexpected second shot')
    else:
        check(by_id[8102] == [(22 + a, a) for a in range(1, 17)], 'repeat lifetime')
        check(frames[33][8] == [h, 9001, 8100, d, 0] and
              frames[39][7][7:9] == [8102, d] and frames[39][4][1] == 5000 and
              contacts[1][0:3] == [38, z, 1000], 'second shot hit wrong entity')
    last = impact if hit else 55
    flight = [(t, t - 32 - min(frozen, max(0, t - 34))) for t in range(33, last + 1)]
    check(by_id[9001] == flight, 'return spawn, pause or removal')


# Canonical SHA-256 includes the source/runtime pins, every raw trace digest,
# fixture hashes, scenario inputs, console observations and all event rows.
PIN = '2d76c9062a43201f882fff87f2b400cc8b502e7b49995fe3b583d6077a19bc89'


def validate(data):
    require(data['schema'] == SCHEMA, 'trace schema')
    pins = json.loads((DOC.parent / 'native-probe.json').read_text(encoding='utf8'))['gate']
    for key in ('engineHash', 'probeSourceHash', 'rawSourceHash'):
        require(data['runtime'][key] == pins[key], key)
    require(data['runtime']['fixtureAnimSha256'] ==
            hashlib.sha256(fixture.ANIM.encode('ascii')).hexdigest(), 'fixture anim')
    for ext, content in [('def', fixture.DEFINITION), ('cmd', fixture.COMMAND)]:
        require(data['runtime']['dependencies'][f'chars/kfm/fixture.{ext}'] ==
                hashlib.sha256(fixture.windows_bytes(content)).hexdigest(), 'fixture ' + ext)
    expected = {f'{m}_p{s}' for m in fixture.MODES for s in (1, 2)}
    require(set(data['cases']) == expected, 'case matrix')
    for mode in fixture.MODES:
        for seat in (1, 2):
            check_case(data['cases'][f'{mode}_p{seat}'], mode, seat)
    require(digest(data) == PIN, 'native trace digest')


if __name__ == '__main__':
    trace = json.loads(DOC.read_text(encoding='utf8'))
    validate(trace)
    print(f"PASS State 9001, {len(trace['cases'])} native cases, both seats")
