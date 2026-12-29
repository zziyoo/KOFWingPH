"""Verify real compiler selection and collect isolated controller-boundary oracles."""
import argparse
from collections import Counter
import gzip
import json
from pathlib import Path
import re

from common_probe import CASES
from verify import KRIZ, digest, fingerprint, guard, launches, native, provenance, read, require, write

KYO = 'f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb'
COMMON = 'd801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0'
TOKENS = {'KyoOrochiType': ['ST', 'ST1', 'ST2', 'ST3', 'ST4', 'CMD', 'BASE'],
          'Krizalid': ['ST', 'ST', 'ST2', 'ST3', 'ST4', 'CMD', 'BASE']}


def registrations(engine, staged, label, loads, declarations):
    files = [r for r in loads if r[0] == 'resolved']
    roles = [r[1] for r in files]
    require(roles[:7] == TOKENS[label] and roles.count('BASE') == 1 and
            files[6][2:] == [True, True, 'data/common1.cns.zss', COMMON], 'wrong fallback or precedence')
    for row in files[:6]:
        member = staged[label]['inputs'][row[1]]
        require(row[2:4] == [False, False] and
                row[5] == digest((engine / 'chars' / label / member).read_bytes()), 'non-archive state source')
    declared, chosen, duplicates, selected = {}, {}, [], []
    for kind, origin, won, previous in (r for r in loads if r[0] == 'candidate'):
        n = origin['State']
        if origin['Role'] == 'BASE':
            require(n not in declared, 'unexpected duplicate in common file')
            declared[n] = origin['Line']
            if won:
                selected.append(n)
        if won:
            require(n not in chosen, 'overrode an earlier nonnegative definition')
            chosen[n] = origin
        else:
            require(chosen[n] == previous, 'wrong incumbent')
            if origin['Role'] != 'BASE':
                require(origin == previous and origin['Role'] == 'ST', 'unexpected shadowing')
                duplicates.append(n)
    kyo = label == 'KyoOrochiType'
    require(declared == declarations and len(declared) == 53 and len(selected) == (40 if kyo else 42)
            and len(duplicates) == len(set(duplicates)) == (0 if kyo else 59), 'common inventory mismatch')
    require((chosen[0]['Role'], chosen[0]['Line']) == (('BASE', 23) if kyo else ('ST', 1060)) and
            (chosen[50]['Role'], chosen[50]['Line']) == (('ST', 628) if kyo else ('BASE', 145)) and
            chosen[40]['Role'] == chosen[52]['Role'] == 'ST', 'wrong winning definition')
    require(121 not in chosen and all(chosen[n]['Role'] == 'BASE' for n in (120, 130, 131, 5050)),
            'guard/KO definition provenance')
    return (dict(order=roles[:7], laterDuplicateDefinitions=len(duplicates), commonSelected=len(selected),
                 commonShadowed=53-len(selected), selectedSha256=fingerprint(sorted(selected)),
                 root0=chosen[0], root50=chosen[50], absent=[121]), chosen)


def capture(work, archives, output):
    guard(output)
    _, staged, fp = provenance(work, archives, template='common.go.in', extra=[('KyoOrochiType', KYO)])
    launches(work, staged, fp, CASES)
    output.mkdir()
    engine = work / 'build/probe'
    blob = (engine / 'data/common1.cns.zss').read_bytes()
    require(digest(blob) == fp['fallback'] == COMMON, 'unproved common state source')
    declarations = {int(m[1]): i for i, line in enumerate(blob.decode('utf8').splitlines(), 1)
                    if (m := re.match(r'^\[StateDef\s+([0-9]+);', line, re.I))}
    registration, cases, total = {}, [], Counter()
    for name, config in CASES.items():
        label, side = config['actor'], config['side']
        folder = work / name
        launch, plan = read(folder / 'run.json'), read(folder / 'plan.json')
        argv = launch['argv']
        require(launch['side'] == side and launch['binary'] == fp['binary'] and not launch['replay'] and
                argv[argv.index('-p' + str(side))+1] == staged[label]['entry'] and
                argv[argv.index('-p' + str(3-side))+1] == staged['Terry98']['entry'] and
                argv[argv.index('-time')+1] == '30' and plan['Seed'] == 191702 and plan['Round'] == 1 and
                plan['Stop'] == 130 and plan['Keys'] == config['keys'] and plan['Aliases'] == staged[label]['aliases'],
                'input plan drift')
        rows = [json.loads(line) for line in gzip.open(folder / 'trace.gz')]
        header, = [r for r in rows if 'loads' in r]
        require(header['controller'] == side-1 and header['seed'] == 191702, 'wrong native seat or seed')
        receipt, chosen = registrations(engine, staged, label, header['loads'], declarations)
        require(registration.setdefault(label, receipt) == receipt, 'selection drift across native matches')
        round_info, = [r for r in rows if r.get('q7') == 'round']
        kyo = label == 'KyoOrochiType'
        require(round_info == dict(q7='round', round=1, threshold=2, friction=.85, gravity=.56 if kyo else .46,
                                   scale=1), 'effective physics constants differ')
        steps = [r for r in rows if r.get('q7') == 'step']
        require([r['tick'] for r in steps] == list(range(len(steps))) and steps[-1]['relative'] == 130,
                'incomplete actor clocks')
        events = [r for r in rows if r.get('q7') == 'execute']
        require(all(r['origin'] == chosen[r['before']['state']] for r in events), 'bytecode identity mismatch')
        body = [r for r in events if not r['init'] and r['origin']['Role'] == 'BASE']
        state = 0 if kyo else 50
        require(body and {r['origin']['State'] for r in body} == {state} and
                all(r['before']['physics'] == r['before']['type'] == ('S' if kyo else 'A') and
                    r['before']['moveType'] == 'I' and not r['before']['buffered'] for r in body),
                'wrong active common state')
        transitions = [r for r in body if r['before']['time'] == 0]
        if name.startswith('cross'):
            turn = [r for r in body if r['before']['anim'] == 5]
            require([r['before']['animTime'] for r in turn] == list(range(-6, 1)) and
                    [r['after']['anim'] for r in turn] == [5]*6+[0], 'turn animation end drift')
        elif name.startswith('walk'):
            coast = [r for r in body if r['before']['vel'][0] != 0]
            require([r['after']['vel'][0] for r in coast] == [2.21, 0] and
                    0 < coast[1]['before']['vel'][0] < round_info['threshold'], 'standing threshold drift')
        elif kyo:
            landing, = [r for r in transitions if r['before']['previous'] == 52]
            require(landing['before']['anim'] == 47 and landing['after']['anim'] == 0 and
                    landing['after']['animTime'] == -50, 'missing 52 -> 0')
        else:
            jump, = transitions
            expected = 42 if name.endswith('F') else 43 if name.endswith('B') else 41
            require(jump['before']['previous'] == 40 and jump['before']['anim'] == 40 and
                    jump['after']['anim'] == expected and len(body) == 38 and
                    all(r['after']['anim'] == expected for r in body) and
                    steps[body[-1]['tick']]['view']['state'] == 52, 'missing 40 -> 50 -> 52')
        total[label] += len(body)
        cases.append(dict(case=name, seat=side, actor=label, state=state, executions=len(body),
                          entries=len(transitions), executedSha256=fingerprint(body)))
        write(output / (name + '.json'), [dict(before=r['before'], after=r['after'],
                                              committed=steps[r['tick']]['view']) for r in body])
    result = dict(engine=native.PIN, audit=native.AUDIT, binary=fp['binary'], observer=fingerprint(fp['observedSources']),
                  common=COMMON, archives={'KyoOrochiType': KYO, 'Krizalid': KRIZ},
                  registration=registration, cases=cases, executions=dict(total))
    write(output / 'native-common.json', result)
    print(len(cases), 'cases, actual common program executions:', dict(total))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for field in ('work', 'archives', 'output'):
        parser.add_argument('--' + field, type=Path, required=True)
    args = parser.parse_args()
    capture(args.work.resolve(), args.archives.resolve(), args.output.resolve())
