"""Compile a stationary root-owned meter helper into a private request program."""
import re

from mugen_importer.common_states import require
from mugen_importer.expressions import parse_expression


def _positive(value):
    require(re.fullmatch(r'[1-9][0-9]{0,6}', value), 'expected a literal display ID')
    return int(value)


def _effect(kind, fields):
    if kind == 'assertspecial':
        require(fields == {'flag': 'NoShadow', 'flag2': 'Invisible'}, 'unproved display assertions')
        return dict(noShadow=True, invisible=True)
    identifier = _positive(fields.pop('id', ''))
    if kind == 'removeexplod':
        require(not fields, 'unproved display removal')
        return dict(id=identifier)
    if kind == 'modifyexplod':
        require(set(fields) == {'scale'}, 'unproved display modification')
        x, comma, y = fields['scale'].rpartition(',')
        require(comma and y.strip() == '1', 'unproved display scale')
        return dict(id=identifier, scale=[parse_expression(v).document() for v in (x, y)])
    require(kind == 'explod', 'unproved display operation')
    animation = _positive(fields.pop('anim', ''))
    anchor = fields.pop('postype', '').lower()
    position = fields.pop('pos', '')
    require(anchor in ('left', 'right') and re.fullmatch(r'-?[0-9]{1,3},-?[0-9]{1,3}', position),
            'unproved display position')
    lifetime = fields.pop('removetime', '')
    require(lifetime in ('-1', '-2'), 'unproved display duration')
    priority = fields.pop('sprpriority', None)
    on_top = fields.pop('ontop', None)
    require((priority, on_top) in (('5', None), (None, '1')), 'unproved display layer')
    require(fields == dict(bindtime='-1', facing='1', ownpal='1', supermovetime='2147483647',
                           pausemovetime='2147483647'), 'unproved display spawn')
    return dict(id=identifier, animation=animation, anchor=anchor, position=list(map(int, position.split(','))),
                removeTime=int(lifetime), spritePriority=int(priority) if priority else None,
                onTop=bool(on_top), bindTime=-1, facing=1, ownPal=True, pauseMoveTime=2147483647,
                superMoveTime=2147483647)


def _controller(row):
    guards, groups, fields = [], {}, {}
    for key, value in row['entries']:
        if key == 'triggerall':
            require(not groups, 'late display triggerall')
            guards.append(parse_expression(value).document())
        elif re.fullmatch(r'trigger[1-9][0-9]*', key):
            index = int(key[7:])
            require(index in (len(groups), len(groups) + 1), 'unordered display triggers')
            groups.setdefault(index, []).append(parse_expression(value).document())
        else:
            require(key not in fields, 'duplicate display parameter')
            fields[key] = value
    kind = row['type']
    require(fields.pop('type', '').lower() == kind and groups, 'unproved display controller order')
    persistent = fields.pop('persistent', '1')
    ignore = fields.pop('ignorehitpause', '0')
    require(persistent in ('0', '1') and ignore in ('0', '1'), 'unproved display modifiers')
    return dict(line=row['line'], kind=kind, all=guards, groups=list(groups.values()),
                persistent=int(persistent), ignoreHitPause=ignore == '1', effect=_effect(kind, fields))


def compile_display(ir):
    bodies = [s for s in ir['states'] if s['number'] == 8000]
    require(len(bodies) == 1 and bodies[0]['file'] in ir['sourceInfo']['stateCompilerMembers'],
            'missing or ambiguous display helper')
    body, = bodies
    header = dict(body['entries'])
    require(len(header) == len(body['entries']) and
            header == dict(type='A', ctrl='0', anim='8500', velset='0,0', movetype='I',
                           physics='N', sprpriority='10'), 'unproved display entry')
    controllers = [_controller(c) for c in body['controllers']]
    lines = [c['line'] for c in controllers]
    require(len(lines) == 69 and lines == sorted(set(lines)) and lines[0] > body['line'] and
            all(c['file'] == body['file'] for c in body['controllers']), 'unproved display schedule')
    spawns = [c['effect'] for c in controllers if c['kind'] == 'explod']
    ids = {e['id'] for e in spawns}
    require(len(ids) == len(spawns) == 36 and all(c['effect']['id'] in ids for c in controllers
            if c['kind'] in ('removeexplod', 'modifyexplod')), 'unowned display effect')
    animations = []
    for number in sorted({int(header['anim'])} | {e['animation'] for e in spawns}):
        matches = [a for a in ir['actions'] if a['action'] == number]
        require(len(matches) == 1 and not matches[0]['collisions'] and matches[0]['loop_start'] is None,
                'missing, ambiguous or interactive display AIR')
        action, = matches
        times = [f['time'] for f in action['frames']]
        require(times == [-1] or times and all(0 < n <= 3600 for n in times), 'unproved display AIR clock')
        animations.append(dict(action=number, durations=times))
    return dict(state=body['number'], line=body['line'], header=header, ownerSha256=ir['sourceFiles'][body['file']],
                controllers=controllers, animations=animations)
