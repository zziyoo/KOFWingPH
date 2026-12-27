"""Build a private, opt-in input for FighterDataLoader.LoadHiddenSequence."""
import argparse
import hashlib
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUTPUT = ROOT / 'build/state1000/Hidden.json'
LINK = HERE / 'State1000Route'
FIXTURE = ROOT / 'tests/BattleCore.Tests/Fixtures/ReflectionSource.json'


def read(path):
    return json.loads(path.read_text(encoding='utf8'))


def require(condition, reason):
    if not condition:
        raise ValueError('Unsupported hidden action: ' + reason)


def lower(rules):
    import build_clone_zero as builder
    from state9001 import convert

    states, actions = convert.read_package()
    reflection = convert.lower(states, actions)
    require(reflection == read(FIXTURE), 'reflection conversion changed')
    parent = states[1000]
    action = actions[int(parent['header']['anim'])]
    require([f['time'] for f in action['frames']] == rules['action']['durations'], 'parent clock')
    starts = builder.elem_starts(action)
    boxes = builder.frame_boxes(action)
    hits, increments, redirects = [], [], []
    for controller in parent['controllers']:
        # Duplicate trigger keys are conjunctive. Do not drop the var(9) guard.
        fields = controller['fields']
        values = {f['key']: f['value'] for f in fields}
        triggers = [f['value'] for f in fields if f['key'].startswith('trigger')]
        kind = values['type'].lower()
        if kind == 'hitdef':
            hits.append((values, triggers))
        elif kind == 'varadd' and values.get('var(6)') == '1' and values.get('persistent') == '0':
            increments.append(triggers)
        elif kind == 'targetstate':
            redirects.append((int(values['id']), int(values['value']), triggers))

    damage = rules['damage']
    pair = ','.join(f"Ceil(fvar(2)*fvar(1)*{n}/{damage['denominator']})" for n in damage['numerators'])
    active = set()
    for segment, (hit, triggers) in zip(rules['segments'], hits, strict=True):
        elem, offset = segment['element'], segment['offset']
        trigger = f'AnimElem = {elem}' + (f', = {offset}' if offset else '')
        require(triggers == ['!var(9)', trigger] and int(hit['id']) == segment['id'], 'segment activation')
        require(hit['damage'] == pair, 'damage expression')
        for power in ('get', 'give'):
            require(list(map(int, hit[power+'power'].split(','))) == rules['common'][power], 'power')
        box, = boxes[starts[elem-1] + offset][0]
        active.add(tuple(box))

    expected = [[f"NumTarget({s['id']})", 'MoveContact'] for s in rules['segments'] if s['increment']]
    require(increments == expected, 'per-target decay')
    link = rules['redirect']
    target = link['targetId']
    required = []
    for posture, state in [(None, link['hit']), *link['guard'].items()]:
        gates = [f'NumTarget({target})']
        if posture:
            gates.append(f'Target,StateType = {posture}')
        gates.extend(['MoveGuarded' if posture else 'MoveHit', f'Target,StateNo != {state}'])
        required.append((target, state, gates))
    require(required == redirects, 'borrowed receiver')
    require(not any(hurt for _, hurt in builder.frame_boxes(actions[link['hit']])), 'unexpected borrowed Clsn2')
    strike, = active
    return reflection, list(strike)


def build(offline=False):
    fighter = read(ROOT / 'data/fighters/r17/CloneZero2000.json')
    slot, = (s for s in read(ROOT / 'data/roster.json')['characters'] if s['fighterId'] == fighter['fighterId'])
    require(slot['hidden'] is True and slot['fighterPath'] == 'res://data/fighters/r17/CloneZero2000.json', 'roster')
    rules = read(LINK / 'settlement.json')
    reflection, strike = (read(FIXTURE), [24, 78, 29, 108]) if offline else lower(rules)
    return dict(hidden=True, optIn='ground-reflection-v1', fighter=fighter, route=read(LINK / 'route.json'),
                settlement=rules, reflection=reflection, strikeBox=strike)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--offline', action='store_true', help='repackage fixtures only, without checking the raw source')
    args = parser.parse_args()
    result = build(args.offline)
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    data = (json.dumps(result, ensure_ascii=False, separators=(',', ':')) + '\n').encode('utf8')
    OUTPUT.write_bytes(data)
    print('offline' if args.offline else 'source', OUTPUT.relative_to(ROOT), hashlib.sha256(data).hexdigest())
