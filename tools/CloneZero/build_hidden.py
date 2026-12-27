"""Build a private, opt-in input for FighterDataLoader.LoadHiddenSequence."""
import argparse
import hashlib
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
LINK = HERE / 'State1000Route'
FIXTURE = ROOT / 'tests/BattleCore.Tests/Fixtures/ReflectionSource.json'


def read(path):
    return json.loads(path.read_text(encoding='utf8'))


def require(condition, reason):
    if not condition:
        raise ValueError('Unsupported hidden action: ' + reason)


def lower(rules, fighter, archive):
    import hidden_source as source

    states, actions = source.read_package(archive)
    reflection = source.lower(states, actions, fighter)
    require(reflection == read(FIXTURE), 'reflection conversion changed')
    parent = states[1000]
    action = actions[int(parent['header']['anim'])]
    require([f['time'] for f in action['frames']] == rules['action']['durations'], 'parent clock')
    starts = source.elem_starts(action)
    boxes = source.frame_boxes(action)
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
    require(not any(hurt for _, hurt in source.frame_boxes(actions[link['hit']])), 'unexpected borrowed Clsn2')
    strike, = active
    return reflection, list(strike)


def build(archive):
    # The Q preview stays intact. Only this isolated test input uses E5's move bank.
    fighter = read(LINK / 'CloneZero2000.json')
    slot, = (s for s in read(ROOT / 'data/roster.json')['characters'] if s['fighterId'] == fighter['fighterId'])
    require(slot['hidden'] is True and slot['fighterPath'] == 'res://data/fighters/r17/CloneZero2000.json', 'roster')
    rules = read(LINK / 'settlement.json')
    reflection, strike = (read(FIXTURE), [24, 78, 29, 108]) if archive is None else lower(rules, fighter, archive)
    return dict(hidden=True, optIn='ground-reflection-v1', fighter=fighter, route=read(LINK / 'route.json'),
                settlement=rules, reflection=reflection, strikeBox=strike)


def encode(archive):
    data = (json.dumps(build(archive), ensure_ascii=False, separators=(',', ':')) + '\n').encode('utf8')
    require(hashlib.sha256(data).hexdigest() ==
            '3c6c44d1cc34edede33fe962924353fd21656554ef15ecf7aaca31c2a5fa9502', 'E5 input drift')
    return data


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group(required=True)
    modes.add_argument('--archive', type=Path, help='Pinned R17 Clone Zero ZIP')
    modes.add_argument('--offline', action='store_true', help='Repackage only, without checking the raw source')
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    data = encode(args.archive)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open('xb') as out:
        out.write(data)
    print('offline' if args.offline else 'source', args.output, hashlib.sha256(data).hexdigest())
