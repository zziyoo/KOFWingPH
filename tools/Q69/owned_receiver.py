"""Standing, non-falling High/Light receipt in the receiver's own common CNS."""
from hashlib import sha256
from pathlib import Path
import re
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Q64'))
from owned_motion import PINS, bits, collision_boxes, parse_expression, require


def _controller(row):
    fields, groups, guards = {}, {}, []
    for key, value in row['entries']:
        if key == 'triggerall':
            require(not groups, 'late hit triggerall')
            guards.append(parse_expression(value).document())
        elif key.startswith('trigger'):
            require(re.fullmatch(r'trigger[1-9][0-9]*', key), 'invalid hit trigger')
            index = int(key[7:])
            require(index in (len(groups), len(groups) + 1), 'unordered hit trigger groups')
            groups.setdefault(index, []).append(parse_expression(value).document())
        else:
            require(key not in fields, 'duplicate hit parameter')
            fields[key] = value
    kind = row['type']
    require(fields.pop('type', '').lower() == kind and groups and
            sorted(groups) == list(range(1, len(groups) + 1)), 'unproved hit controller')
    pause = fields.pop('ignorehitpause', '0')
    persistent = fields.pop('persistent', '1')
    require(pause in ('0', '1') and persistent == ('0' if kind == 'forcefeedback' else '1'),
            'unknown hit repetition')
    effect = {}
    if kind == 'forcefeedback':
        require(set(fields) in ({'time', 'waveform'}, {'time', 'waveform', 'ampl'}) and
                fields['waveform'] in ('square', 'sinesquare'), 'unknown hit feedback')
        raw = fields['ampl'].split(',') if 'ampl' in fields else []
        effect.update(waveform=fields['waveform'], time=parse_expression(fields['time']).document(),
                      amplitude=[bits(x.strip(), row, 'ampl') for x in raw])
        require(len(effect['amplitude']) <= 3, 'unknown feedback amplitude')
    elif kind == 'statetypeset':
        require(fields == {'statetype': 'a'}, 'unknown hit air branch')
        effect = fields
    elif kind == 'velmul':
        require(set(fields) == {'x'}, 'unknown hit damping')
        effect['x'] = bits(fields['x'], row, 'x')
    else:
        allowed = {'destroyself': (), 'changeanim': ('value',), 'hitvelset': ('x',), 'velset': ('x',),
                   'defencemulset': ('value',), 'changestate': ('value', 'ctrl')}
        require(kind in allowed and (set(fields) == set(allowed[kind]) or
                kind == 'changestate' and set(fields) == {'value'}), 'unknown hit effect')
        effect = {k: parse_expression(v).document() for k, v in fields.items()}
    return dict(kind=kind, line=row['line'], all=guards, groups=[groups[i] for i in sorted(groups)],
                persistent=int(persistent), ignoreHitPause=pause == '1', effect=effect)


def compile_receiver(ir, prov, engine):
    """Bind two unambiguous receiver entries; keep unsupported branches explicit."""
    root = Path(engine).resolve()
    for name, digest in PINS.items():
        p = root / name
        require(p.resolve().is_relative_to(root) and p.is_file() and sha256(p.read_bytes()).hexdigest() == digest,
                'unproved receiver engine source')
    info = ir['sourceInfo']
    owner = prov['dependencies'].get('stcommon')
    cns = info['characterCnsMember']
    require(owner in info['stateCompilerMembers'] and cns == prov['dependencies']['cns'] and
            not ir['parseIssues'] and not info.get('coordinateScopeError') and
            not any(k in info for k in ('ikemenversion', 'localcoord', 'mugenversion')),
            'unproved receiver library')
    rows = []
    for number in (5000, 5001):
        matches = [s for s in ir['states'] if s['number'] == number]
        require(len(matches) == 1 and matches[0]['file'] == owner, 'ambiguous receiver state')
        state, = matches
        header = dict(state['entries'])
        expected = dict(type='S', movetype='H', physics='S')
        if number == 5000:
            expected.update(physics='N', velset='0,0')
        require(header == expected and len(header) == len(state['entries']), 'unproved receiver header')
        lines = [c['line'] for c in state['controllers']]
        require(lines and lines == sorted(set(lines)) and lines[0] > state['line'] and
                all(c['file'] == owner for c in state['controllers']), 'unproved receiver schedule')
        rows.append(dict(state=number, line=state['line'], header=header,
                         controllers=[_controller(c) for c in state['controllers']]))
    movement = [r for r in ir['otherSections'] if r['file'] == cns and r['title'] == 'movement']
    require(len(movement) == 1, 'missing receiver friction')
    friction = {}
    for name in ('stand.friction', 'crouch.friction'):
        values = [v for k, v in movement[0]['entries'] if k == name]
        require(len(values) == 1 and 0 < float(values[0]) <= 1, 'unproved receiver friction')
        friction[name] = bits(values[0], movement[0], name)
    animations = []
    for number in (5000, 5005):
        matches = [a for a in ir['actions'] if a['action'] == number]
        require(len(matches) == 1 and matches[0]['loop_start'] is None, 'unknown receiver clock')
        action, = matches
        durations = [f['time'] for f in action['frames']]
        require(durations and all(0 < t <= 3600 for t in durations[:-1]) and
                (durations[-1] == -1 if number == 5005 else 0 < durations[-1] <= 3600) and
                not any(collision_boxes(action, 1, normalize_edges=True)), 'unknown receiver AIR')
        animations.append(dict(action=number, durations=durations))
    # SelfAnimExist is evaluated even on the false side of the CNS conjunction.
    probes = [a for a in ir['actions'] if a['action'] == 5047]
    require(len(probes) <= 1, 'ambiguous queried hit animation')
    result = dict(scope='owned-standing-high-light-v1', archiveSha256=prov['zipSha256'],
                  definitionSha256=prov['definitionSha256'], ownerSha256=ir['sourceFiles'][owner],
                  cnsSha256=ir['sourceFiles'][cns], airSha256=prov['memberSha256'][prov['dependencies']['anim']],
                  engine=dict(PINS), states=rows, friction=friction, animations=animations,
                  selfAnim5047=bool(probes), dependencyClosed=False, finalLinked=False)
    return result
