"""Private selected-state trials. Only initial conditions and external inputs are admitted."""
import json
from math import isfinite
from pathlib import Path
import re


def require(value, reason):
    if not value:
        raise ValueError(reason)


def integer(value):
    return type(value) is int and -2**31 <= value < 2**31


def ground_matrix():
    """Uniform input-only survey. No tables of names, expected destinations or owner-specific paths."""
    for seat in (0, 1):
        face = 1 if not seat else -1
        forward = 8 if not seat else 4

        def case(name, keys, gap, previous=0):
            return dict(name=f'P{seat+1}/{name}', keys=keys, seat=seat, previous=previous, facing=face,
                        gap=gap, ticks=90)

        for button, bit in (('a', 16), ('b', 32), ('x', 128), ('y', 256)):
            yield case('near-'+button, [bit], 40)
            yield case('far-'+button, [bit], 120)
            yield case('crouch-'+button, [2]*8+[2 | bit], 55, 11)
        for button, bit in (('a', 16), ('x', 128)):
            yield case('motion-'+button, [2, 2, 2 | forward, forward, forward | bit], 100)
        yield case('motion-direct-x', [2, 2, 2 | forward, forward | 128], 100)
        yield case('simultaneous-a-x', [16 | 128], 55)


def physical_trial(template, profile):
    """The final physical sample must cause the first selection. No state or command-name oracle."""
    allowed = {'name', 'keys', 'ticks', 'previous', 'seat', 'facing', 'gap', 'power', 'seed', 'variables', 'floats'}
    require(type(template) is dict and {'name', 'keys'} <= template.keys() <= allowed,
            'physical case requires name and keys only with initial conditions')
    raw = template.copy()
    seat = raw.pop('seat', 0)
    require(integer(seat) and seat in (0, 1), 'invalid seat')
    keys = raw.pop('keys')
    require(type(keys) is list and 1 <= len(keys) <= 600 and all(integer(k) and 0 <= k < 16384 for k in keys),
            'invalid physical key tape')
    initial = trial(dict(raw, state=raw.get('previous', 0)), profile)
    return dict(initial=initial, keys=keys, seat=seat)


def scalar(value):
    return type(value) in (int, float) and abs(value) <= 3.4e38 and isfinite(value)


def selection_cases(path: Path):
    def unique(rows):
        result = dict(rows)
        require(len(rows) == len(result), 'duplicate key in trial data')
        return result

    data = json.loads(path.read_bytes(), object_pairs_hook=unique)
    require(type(data) is list and len(data) > 0, 'no selected action owners')
    for owner in data:
        required = {'archive', 'commandSource', 'cases'}
        require(type(owner) is dict and required <= owner.keys() <= required | {'definition', 'definitionSource'},
                'malformed selection owner')
        for k in ('archive', 'commandSource', 'definitionSource'):
            if k in owner:
                require(isinstance(owner[k], str) and re.fullmatch('[0-9a-f]{64}', owner[k]), 'invalid ' + k)
        if 'definition' in owner:
            require(isinstance(owner['definition'], str) and owner['definition'], 'expected selected DEF')
        require(type(owner['cases']) is list and owner['cases'], 'no selected action trials')
    return data


def trial(template, profile):
    allowed = {'name', 'state', 'animation', 'control', 'variableWrites', 'ticks', 'previous', 'facing',
               'velocity', 'initialY', 'initialVy', 'gap', 'power', 'seed', 'variables', 'floats', 'tape'}
    require(type(template) is dict and {'name', 'state'} <= template.keys() <= allowed,
            'trial requires a state and name, with no trajectory fields')
    q = dict(previous=0, facing=1, gap=70, ticks=20, seed=314159, power=min(500, profile['maxPower']))
    q.update(template)
    q.update(profile)
    require(isinstance(q['name'], str) and 0 < len(q['name']) <= 256, 'invalid trial name')
    require(all(integer(q[k]) for k in ('previous', 'facing', 'ticks', 'state', 'seed', 'power'))
            and q['previous'] in (0, 11) and q['facing'] in (1, -1) and 1 <= q['ticks'] <= 3600
            and q['state'] >= 0 and 0 <= q['power'] <= profile['maxPower'], 'invalid trial parameters')
    require(q.get('control') is None or type(q['control']) is bool, 'invalid control override')
    require(q.get('animation') is None or integer(q['animation']), 'invalid animation override')
    require(all(scalar(q.get(k, 0)) for k in ('gap', 'velocity', 'initialY', 'initialVy')), 'invalid initial motion')
    writes = q.get('variableWrites', {})
    require(type(writes) is dict and all(re.fullmatch(r'0|[1-9]|[1-5][0-9]', k) and integer(v)
            for k, v in writes.items()), 'invalid selection register writes')
    for k, n, check in (('variables', 60, integer), ('floats', 40, scalar)):
        if k in q:
            require(type(q[k]) is list and len(q[k]) == n and all(map(check, q[k])), 'invalid initial ' + k)
    require(type(q.get('tape', [])) is list, 'invalid external input tape')
    at = -1
    for row in q.get('tape', []):
        require(type(row) is dict and {'tickNo'} <= row.keys() <=
                {'tickNo', 'hitPause', 'hit', 'guarded', 'reversed', 'commands', 'counts'}, 'unknown external input field')
        require(integer(row['tickNo']) and at < row['tickNo'] < q['ticks'], 'unordered or repeated external input')
        at = row['tickNo']
        for k in ('hitPause', 'hit', 'guarded', 'reversed'):
            require(integer(row.get(k, 0)) and row.get(k, 0) >= 0, 'invalid contact or pause time')
        require(sum(row.get(k, 0) > 0 for k in ('hit', 'guarded', 'reversed')) <= 1, 'competing contact types')
        if 'counts' in row:
            counts = row['counts']
            require(type(counts) is dict and counts.keys() == {'hits', 'uniqueHits', 'guards'} and
                    all(integer(v) and v >= 0 for v in counts.values()), 'invalid external hit counters')
        commands = row.get('commands', [])
        require(type(commands) is list and all(isinstance(c, str) and c for c in commands), 'invalid commands')
    return q
