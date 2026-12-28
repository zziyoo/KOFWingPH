"""Compile an owned standing normal and the receiver's idle AIR in the same library.

The enclosing product pins the archive, source compiler, AIR and native implementation.
This compiler rejects fields outside the stationary, unguarded single-hit contract.
"""
import re

from mugen_importer.common_states import require
from mugen_importer.expressions import parse_expression
from mugen_importer.state200 import collision_boxes


def _pair(text, *, sound=False):
    if sound:
        require(text[:1].lower() == 's', 'expected owned sound')
        text = text[1:]
    require(re.fullmatch(r'-?\d+\s*,\s*-?\d+', text), 'unproved normal pair')
    return [int(part) for part in text.split(',')]


def _hit(fields):
    # Keep the conditional numeric parameters as ASTs. In particular the
    # source distinguishes an idle entry from an immediate re-entry.
    literals = {'attr': 's,na', 'animtype': 'light', 'air.animtype': 'back', 'ground.type': 'high',
                'guardflag': 'm', 'hitflag': 'maf'}
    result = {}
    for k, expected in literals.items():
        actual = fields.pop(k, '').replace(' ', '').lower()
        require(actual == expected, 'unproved standing normal ' + k)
        result[k] = actual
    priority = fields.pop('priority', '').lower()
    require(re.fullmatch(r'[1-7],\s*hit', priority), 'unproved normal priority')
    result['priority'] = int(priority[0])
    for k in ('sparkno', 'guard.sparkno'):
        value = fields.pop(k, '')
        require(re.fullmatch(r'[sS]\d+', value), 'unproved owned normal spark')
        result[k] = int(value[1:])
    for k in ('sparkxy', 'hitsound', 'guardsound', 'pausetime', 'guard.pausetime',
              'air.velocity', 'getpower', 'givepower'):
        result[k] = _pair(fields.pop(k, ''), sound=k.endswith('sound'))
    numeric = ('damage', 'ground.slidetime', 'ground.hittime', 'guard.ctrltime', 'air.hittime',
               'ground.velocity', 'ground.cornerpush.veloff', 'air.cornerpush.veloff', 'yaccel', 'id')
    require(set(fields) == set(numeric), 'unproved normal HitDef inventory')
    for k in numeric:
        result[k] = parse_expression(fields[k]).document()
    return result


def _controller(row):
    kind = row['type']
    guards, group, fields = [], [], {}
    for k, v in row['entries']:
        if k == 'triggerall':
            require(not group, 'late normal triggerall')
            guards.append(parse_expression(v).document())
        elif k == 'trigger1':
            group.append(parse_expression(v).document())
        else:
            require(k not in fields, 'duplicate normal field')
            fields[k] = v
    require(fields.pop('type', '').lower() == kind and group, 'unproved normal controller')
    if kind == 'hitdef':
        effect = _hit(fields)
    elif kind == 'playsnd':
        require(set(fields) == {'value'}, 'unproved normal sound')
        effect = dict(sound=_pair(fields['value'], sound=True))
    else:
        allowed = {'velset': ({'x'}, {'y'}), 'attackdist': ({'value'},), 'turn': (set(),),
                   'ctrlset': ({'value'},), 'changestate': ({'value', 'ctrl'},)}
        require(set(fields) in allowed.get(kind, ()), 'unsupported normal controller')
        effect = {k: parse_expression(v).document() for k, v in fields.items()}
    return dict(line=row['line'], kind=kind, all=guards, group=group, effect=effect)


def _air(ir, action):
    rows = [a for a in ir['actions'] if a['action'] == action]
    require(len(rows) == 1 and rows[0]['loop_start'] is None, 'unproved normal AIR owner or loop')
    air, = rows
    times = [f['time'] for f in air['frames']]
    # The held reaction is a single -1 frame. It retains its collision
    # boxes as the receiver clock advances, without cycling through idle.
    clock = times == [-1] if action == 5005 else times and all(0 < n <= 600 for n in times)
    require(clock and
            all(not f['flip'] and not f['x'] and not f['y'] for f in air['frames']) and
            all(re.match('clsn[12]', c['source'], re.I) for c in air['collisions']),
            'unproved normal AIR transform, box or clock')
    attack, hurt = (collision_boxes(air, i, normalize_edges=True) for i in (1, 2))
    require(all(hurt) and any(attack) == (action == 200), 'unproved normal AIR contacts')
    return dict(action=action, durations=times, attack=attack, hurt=hurt)


def compile_normal(ir):
    info = ir['sourceInfo']
    bodies = [s for s in ir['states'] if s['number'] == 200]
    require(len(bodies) == 1 and bodies[0]['file'] in info['stateCompilerMembers'],
            'missing or ambiguous owned normal')
    state, = bodies
    header = dict(state['entries'])
    require(len(header) == len(state['entries']) and
            set(header) == {'type', 'movetype', 'physics', 'ctrl', 'anim', 'poweradd', 'sprpriority'} and
            header['type'] == header['physics'] == 'S' and header['movetype'] == 'A' and
            header['poweradd'] == header['ctrl'] == '0' and header['anim'] == str(state['number']) and
            re.fullmatch(r'-?[0-5]', header['sprpriority']), 'unproved normal state header')
    rows = [_controller(c) for c in state['controllers']]
    lines = [r['line'] for r in rows]
    require(lines == sorted(set(lines)) and lines[0] > state['line'] and
            all(c['file'] == state['file'] for c in state['controllers']) and
            [r['kind'] for r in rows] == ['velset', 'velset', 'attackdist', 'turn', 'playsnd', 'playsnd',
                                          'hitdef', 'ctrlset', 'changestate'], 'unproved normal schedule')
    sizes = [s for s in ir['otherSections'] if s['title'] == 'size' and s['file'] == info['characterCnsMember']]
    require(len(sizes) == 1, 'ambiguous normal constants')
    size = dict(sizes[0]['entries'])
    require(len(size) == len(sizes[0]['entries']) and size.get('xscale') == size.get('yscale') == '1'
            and size.get('draw.offset') == '0,0' and size.get('attack.dist', '').isdigit(),
            'unproved normal size transform')
    return dict(state=state['number'], line=state['line'], header=header, controllers=rows,
                ownerSha256=ir['sourceFiles'][state['file']], guardDistance=int(size['attack.dist']),
                animations=[_air(ir, n) for n in (0, int(header['anim']), 5000, 5005)])
