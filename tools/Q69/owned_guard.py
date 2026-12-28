"""Compile the standing human guard and guarded ground-hit path of an owned CNS."""
import re

from owned_receiver import compile_receiver, collision_boxes, parse_expression, require


def _site(row):
    fields, groups, all_ = {}, {}, []
    for key, text in row['entries']:
        if key == 'triggerall':
            require(not groups, 'late guard triggerall')
            all_.append(parse_expression(text).document())
        elif re.fullmatch(r'trigger[1-9][0-9]*', key):
            n = int(key[7:])
            require(n in (len(groups), len(groups)+1), 'unordered guard trigger')
            groups.setdefault(n, []).append(parse_expression(text).document())
        else:
            require(key not in fields, 'duplicate guard parameter')
            fields[key] = text
    kind = fields.pop('type', '').lower()
    require(kind == row['type'] and groups, 'invalid guard controller')
    if kind == 'statetypeset':
        require(set(fields) in ({'physics'}, {'physics', 'statetype'}) and
                fields['physics'] in ('S', 'C') and fields.get('statetype', fields['physics']) == fields['physics'],
                'unproved guard posture')
        effect = fields
    elif kind == 'forcefeedback':
        require(set(fields) == {'waveform', 'time'} and fields['waveform'] == 'square', 'unproved guard feedback')
        effect = dict(waveform=fields['waveform'], time=parse_expression(fields['time']).document())
    else:
        keys = {'hitvelset': {'x'}, 'velset': {'x'}, 'ctrlset': {'value'}, 'changeanim': {'value'},
                'changestate': {'value', 'ctrl'}}
        require(kind in keys and (set(fields) == keys[kind] or kind == 'changestate' and set(fields) == {'value'}),
                'unknown guard effect')
        effect = {k: parse_expression(v).document() for k, v in fields.items()}
    return dict(kind=kind, line=row['line'], all=all_, groups=list(groups.values()), effect=effect)


def _air(ir, number):
    items = [a for a in ir['actions'] if a['action'] == number]
    require(len(items) == 1 and items[0]['loop_start'] is None, 'unproved guard AIR')
    a, = items
    times = [f['time'] for f in a['frames']]
    require(times and (times == [-1] if number in (130, 150) else all(0 < t <= 3600 for t in times))
            and all(not f['x'] and not f['y'] and not f['flip'] for f in a['frames']), 'guard AIR transform or time')
    attack, hurt = (collision_boxes(a, i, normalize_edges=True) for i in (1, 2))
    require(all(hurt) and any(attack) == (number == 200), 'unproved guard collision boxes')
    return dict(action=number, durations=times, boxes=attack if number == 200 else hurt)


def compile_guard(ir, prov, engine):
    """Positive guard only. Command recognition, previous threat, payment and
    moving, crouching, airborne or AI trajectories are outside this library.
    """
    receiver = compile_receiver(ir, prov, engine)
    owner = prov['dependencies']['stcommon']
    headers = {120: dict(type='U', physics='U', ctrl='0'),
               130: dict(type='S', physics='S', ctrl='0'),
               140: dict(type='U', physics='U', ctrl='1'),
               150: dict(type='S', physics='N', movetype='H', velset='0,0'),
               151: dict(type='S', physics='S', movetype='H', anim='150')}
    states = []
    for number, expected in headers.items():
        items = [s for s in ir['states'] if s['number'] == number]
        require(len(items) == 1 and items[0]['file'] == owner, 'ambiguous guard state')
        s, = items
        lines = [c['line'] for c in s['controllers']]
        require(dict(s['entries']) == expected and len(s['entries']) == len(expected) and
                lines and lines[0] > s['line'] and lines == sorted(set(lines)) and
                all(c['file'] == owner for c in s['controllers']), 'unproved guard schedule')
        states.append(dict(state=number, line=s['line'], header=dict(s['entries']),
                           controllers=[_site(c) for c in s['controllers']]))
    return dict(scope='owned-human-standing-guard-v1', archiveSha256=receiver['archiveSha256'],
                definitionSha256=receiver['definitionSha256'], ownerSha256=receiver['ownerSha256'],
                engine=receiver['engine'], friction=receiver['friction'], airSha256=receiver['airSha256'],
                states=states, animations=[_air(ir, n) for n in (120, 130, 140, 150, 200)],
                dependencyClosed=False, finalLinked=False)
