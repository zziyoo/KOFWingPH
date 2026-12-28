"""Private source, geometry and mutation checks. Writes no products."""
from argparse import ArgumentParser
from copy import deepcopy
from hashlib import sha256
from pathlib import Path

from duel_contact import (PACKS, TARGET, _air, _peer_hit, archive_inputs, build_ir, compile_contact,
                          compile_near, require, select)
from owned_root import encode
from round_session import inputs

DIGEST = '55919aa8a1a6fcadfb6431b3c2a9ada4833cb8663694ee83f2b91c8da1b9debe'


def _frame(air, tick):
    # Expand committed ticks independently of the Core's subtractive clock.
    frames = [i for i, n in enumerate(air['durations']) for _ in range(max(0, n))]
    if tick > len(frames) and air['durations'][-1] == -1:
        return len(air['durations']) - 1
    require(1 <= tick <= len(frames), 'unproved test AIR clock')
    return frames[tick-1]


def _touch(attack, hurt, facing, distance):
    # Place the attacker at a nonzero fractional origin, flip each side
    # separately, and include edge contacts on both world axes.
    def world(box, x, f):
        l, t, r, b = box
        return (x + min(l*f, r*f), t, x + max(l*f, r*f), b)
    for a in attack:
        l, t, r, b = world(a, 7.25, facing)
        for h in hurt:
            x, y, z, w = world(h, 7.25 + distance*facing, -facing)
            if min(r, z) >= max(l, x) and min(b, w) >= max(t, y):
                return True
    return False


def _check_tracks(product):
    # Literal review points provide an independent oracle for real attack
    # clocks, low-profile misses, exact horizontal edges and held reactions.
    profiles = (
        ('owned', 200, 4, 7, {0:112, 11:None, 12:127, 20:113, 120:120, 130:120, 131:None,
                              150:120, 151:None, 5000:118, 5005:118}),
        ('owned', 205, 4, 7, {0:112, 121:None, 130:120, 131:None, 5005:118}),
        ('peer', 200, 3, 7, {0:95, 20:92, 120:(85,84), 121:83, 130:84, 131:84, 151:84, 5000:88, 5005:86}),
        ('peer', 201, 3, 6, {0:68, 120:(58,57), 130:57, 131:57, 151:57, 5005:59}),
    )
    cases = contacts = 0
    for side, state, first, last, expected in profiles:
        other = 'peer' if side == 'owned' else 'owned'
        move, = [n for n in product[side]['normals'] if n['state'] == state]
        action = int(move['header']['anim']) if side == 'owned' else move['animation']
        attack, = [a for a in product[side]['animations'] if a['action'] == action]
        for number, edge in expected.items():
            target, = [a for a in product[other]['animations'] if a['action'] == number]
            held = target['durations'][-1] == -1
            clocks = range(1, 13 if held else sum(target['durations']) + 1)
            for t in clocks:
                index = _frame(target, t)
                if number == 5005 and other == 'peer':
                    require(index == int(t > 3), 'lost held AIR lead-in')
                boxes = target['hurt'][index]
                limit = edge[index] if isinstance(edge, tuple) else edge
                distances = (34, 80, 110) if limit is None else (34, limit, limit + 0.25)
                for tick in range(1, sum(attack['durations']) + 1):
                    hit = attack['attack'][_frame(attack, tick)]
                    for facing in (-1, 1):
                        for gap in distances:
                            actual = _touch(hit, boxes, facing, gap)
                            require(actual == (first <= tick <= last and limit is not None and gap <= limit),
                                    f'contact drift {side} {state} {tick} vs {number} {t} gap {gap}')
                            cases += 1
                            contacts += int(actual)
    return cases, contacts


def _change(row, key, value):
    index, = [i for i, (k, _) in enumerate(row['entries']) if k == key]
    require(row['entries'][index][1] != value, 'ineffective private mutation')
    row['entries'][index] = (key, value)


def _mutations(product, own, peer, prov):
    refused = changed = 0

    def reject(label, run):
        nonlocal refused
        try:
            run()
        except ValueError:
            refused += 1
            return
        raise AssertionError('unsupported source admitted: ' + label)

    def replace(side, group, index, item):
        # Syntactically valid changes must compile to a different product.
        # Do not count them as structural parser refusals.
        nonlocal changed
        altered = deepcopy(product)
        altered[side][group][index] = item
        require(sha256(encode(altered)).hexdigest() != DIGEST, 'unbound changed source field')
        changed += 1

    base = dict(own, states=[r for r in own['states'] if r['number'] in (200, 205)])
    require(compile_near(base) == product['owned']['normals'][1], 'wrong near owner')
    for kind in ('juggle', 'velocity', 'reordered', 'foreign', 'duplicate', 'guard', 'spark', 'damage'):
        test = dict(base, states=deepcopy(base['states']))
        body, = [s for s in test['states'] if s['number'] == 205]
        rows = body['controllers']
        hit, = [c for c in rows if c['type'] == 'hitdef']
        if kind == 'juggle':
            _change(body, 'juggle', '0')
        elif kind == 'velocity':
            _change(body, 'velset', '1,0')
        elif kind == 'reordered':
            rows[0], rows[1] = rows[1], rows[0]
        elif kind == 'foreign':
            hit['file'] = own['sourceInfo']['commandMember']
        elif kind == 'duplicate':
            test['states'].append(deepcopy(body))
        elif kind == 'guard':
            _change(hit, 'guardflag', 'A')
        else:
            _change(hit, 'sparkxy' if kind == 'spark' else 'damage', '0,0' if kind == 'spark' else '1')
            replace('owned', 'normals', 1, compile_near(test))
            continue
        reject('near ' + kind, lambda: compile_near(test))

    for i, number in enumerate((200, 201)):
        body = select(peer, prov, number)
        air = _air(peer, number)
        witness = product['peer']['normals'][i]
        owner = witness['ownerSha256']
        require(dict(_peer_hit(body, air), ownerSha256=owner) == witness, 'wrong peer normal')
        for kind in ('clock', 'guard', 'extra', 'return', 'sound', 'damage', 'pause'):
            test = deepcopy(body)
            hit, leave = test['controllers']
            if kind == 'clock':
                _change(hit, 'trigger1', 'AnimElem = 3')
            elif kind == 'guard':
                _change(hit, 'guardflag', 'A')
            elif kind == 'extra':
                hit['entries'].append(('hitonce', '1'))
            elif kind == 'return':
                _change(leave, 'value', '20')
            elif kind == 'sound':
                _change(hit, 'hitsound', 'F1,0')
            else:
                _change(hit, 'damage' if kind == 'damage' else 'pausetime', '31' if kind == 'damage' else '8,8')
                replace('peer', 'normals', i, dict(_peer_hit(test, air), ownerSha256=owner))
                continue
            reject('peer ' + kind, lambda: _peer_hit(test, air))

    for side, ir in (('owned', own), ('peer', peer)):
        for number, kind in ((200,'clock'), (200,'boxes'), (120,'flip'), (131,'loop'), (5005,'held'), (200,'shift')):
            row, = [a for a in ir['actions'] if a['action'] == number]
            bad = deepcopy(row)
            if kind == 'clock':
                bad['frames'][0]['time'] = 0
            elif kind == 'boxes':
                bad['collisions'].pop()
            elif kind == 'flip':
                bad['frames'][0]['flip'] = 'H'
            elif kind == 'loop':
                bad['loop_start'] = 0
            elif kind == 'held':
                bad['frames'][-1]['time'] = -2
            else:
                bad['frames'][0]['time'] += 1
                index, = [i for i, r in enumerate(product[side]['animations']) if r['action'] == number]
                replace(side, 'animations', index, _air(dict(actions=[bad]), number))
                continue
            reject('air ' + kind, lambda: _air(dict(actions=[bad]), number))
        inputs(ir)
        for name, token in (('holdback', '/$F'), ('holddown', '/$U'), ('x', 'y')):
            test = dict(ir, commands=deepcopy(ir['commands']))
            command, = [c for c in test['commands'] if dict(c['entries'])['name'].strip('"') == name]
            _change(command, 'command', token)
            reject('command ' + name, lambda: inputs(test))
    return refused, changed


def run(archives, engine):
    product = compile_contact(archives, engine)
    require(sha256(encode(product)).hexdigest() == DIGEST, 'unexpected duel contact product')
    paths = {sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    src, air, missing, _ = archive_inputs(paths[PACKS['CloneZero2000']])
    require(not missing, 'missing owned source')
    own = build_ir(src, air)
    src, air, missing, prov = archive_inputs(paths[TARGET], ikemen_root=engine)
    require(not missing, 'missing peer source')
    peer = build_ir(src, air)
    cases, contacts = _check_tracks(product)
    refused, changed = _mutations(product, own, peer, prov)
    print(f'private AIR probes={cases} overlaps={contacts} structural rejects={refused} digest changes={changed}')


if __name__ == '__main__':
    parser = ArgumentParser()
    for name in ('archives', 'engine'):
        parser.add_argument('--' + name, type=Path, required=True)
    args = parser.parse_args()
    run(args.archives, args.engine)
