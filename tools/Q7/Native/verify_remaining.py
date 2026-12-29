"""Bind actual HelperInit calls to source sites. Preserve rejection of both general paths."""
import argparse
from collections import Counter
import gzip
import json
from pathlib import Path

from remaining_probe import CASES
from verify import digest, fingerprint, guard, launches, matrix, native, provenance, require, write
from mugen_importer.sff import read_sff

RUGAL = '1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'
ZERO = '1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4'


def source(archives):
    paths = {matrix.batch.digest(path): path for path in archives.glob('*.zip')}

    def states(sha, slot):
        src, air, missing, origin = matrix.batch.archive_inputs(paths[sha], act_request='def-default')
        require(not missing and src.act_selection.slot == slot and origin['zipSha256'] == sha, 'DEF drift')
        ir = matrix.build_ir(src, air)
        action, count = (9999, 1) if sha == RUGAL else (9000, 11)
        clip, = [a for a in ir['actions'] if a['action'] == action]
        require([(f['group'], f['image']) for f in clip['frames']] == [(9999, 0)] * count and
                not any((s.group, s.image) == (9999, 0) for s in read_sff(src.sprite_source[1])),
                'AIR or missing sprite changed')
        return ir['states']

    def state(ir, n):
        entry, = [s for s in ir if s['number'] == n]
        return entry['controllers']

    rugal, zero = states(RUGAL, 1), states(ZERO, 7)
    writers = []
    for s in rugal:
        for i, c in enumerate(s['controllers'], 1):
            fields = dict(c['entries'])
            if 'var(27)' in fields or fields.get('v') == '27':
                require(s['number'] == -2 and c['type'] == 'varset' and 'triggerall' in fields,
                        'unrecognized direct variable writer')
                writers.append(dict(order=i, line=c['line'], value=int(fields['var(27)']),
                                    guardSha256=fingerprint(c['entries'])))
    require([(w['order'], w['line'], w['value']) for w in writers] ==
            [(21, 166, 21250), (22, 272, 21251), (23, 355, 21252), (24, 395, 21253)], 'direct variable inventory')
    for n, line in ((191, 1297), (192, 1347)):
        c = state(rugal, n)[0]
        raw = dict(c['entries'])
        require(c['line'] == line and c['type'] == 'helper' and raw['id'].lower() == 'var(27)' and
                raw['keyctrl'] == '1' and raw['stateno'] == '20000' and
                c['semantics']['persistent'] == '0', 'dynamic ID or helper site drift')
    emitter, = [c for c in state(zero, 1000) if c['type'] == 'helper']
    raw = dict(emitter['entries'])
    require(emitter['line'] == 3525 and raw['ownpal'] == '1' and raw['keyctrl'] == '0' and
            raw['stateno'] == '9000' and 'id' not in raw and emitter['semantics']['persistent'] == '1',
            'different CloneZero creator')
    helper = state(zero, 9000)
    require([(c['line'], c['type']) for c in helper] == [(1166, 'hitby'), (1172, 'hitoverride'),
            (1180, 'destroyself')], 'unexpected combat Helper')
    animations = []
    for n in (1005, 1006, 1007):
        swap, = [c for c in state(zero, n) if c['type'] == 'changeanim2']
        require(int(dict(swap['entries'])['value']) == n, 'target animation changed')
        animations.append(dict(state=n, line=swap['line'], instruction='changeanim2', linked=False))
    return dict(Rugal2002=dict(archive=RUGAL, variable=27, directWriters=writers, sites=[1297, 1347],
                               helper=20000, keyCtrl=1, missingSpriteFrames=1, linked=False),
                CloneZero2000=dict(archive=ZERO, site=3525, helper=9000, keyCtrl=0, missingSpriteFrames=11,
                                   targetAnimations=animations,
                                   combatInstructions=[c['type'] for c in helper], linked=False))


def verify(work, archives, output):
    guard(output)
    _, staged, fp = provenance(work, archives, template='remaining.go.in',
                               extra=[('Rugal2002', RUGAL), ('CloneZero2000', ZERO)])
    launches(work, staged, fp, CASES, right=-20)
    result = source(archives)
    cases = []
    for name, options in CASES.items():
        seat, slot = options['side'], options['slot']
        actor = options['actor']
        rows = [json.loads(data) for data in gzip.open(work / name / 'trace.gz')]
        header, = [r for r in rows if 'loads' in r]
        require((header['controller'], header['seed'], header['pal']) == (seat-1, 1337, slot),
                'unexpected assignment')
        steps = [r for r in rows if r.get('q7') == 'step']
        require([s['tick'] for s in steps] == list(range(len(steps))) and
                steps[-1]['relative'] == options['stop'] and all(s['slot'] == slot for s in steps),
                'incomplete native run')
        defs = {r[2]: r[4] for r in header['loads'] if r[0] == 'def'}
        births = [r for r in rows if r.get('q7') == 'birth']
        writes = [r for r in rows if r.get('q7') == 'set']
        case = dict(case=name, actor=actor, seat=seat, slot=slot, steps=len(steps),
                    digest=fingerprint(rows), linked=False)
        if actor == 'Rugal2002':
            write_event, = writes
            birth, = births
            expected = 21251 if options['peer'] == actor and seat == 2 else 21250
            state, line = (192, 1347) if slot == 1 else (191, 1297)
            site = f'STCOMMON@{line}'
            require((write_event['from'], write_event['to'], write_event['tick'], write_event['state']) ==
                    (0, expected, birth['tick'], state) and rows.index(write_event) < rows.index(birth) and
                    birth['state'] == state and birth['site'] == site == defs[state][0] and
                    birth['id'] == birth['var27'] == expected and birth['child'] == 20000 and
                    birth['keyctrl'] == [True, False, False, True] and not birth['owned'] and
                    birth['existed'] == birth['var59'] == birth['var30'] == 0, 'wrong opening ID or creation')
            live = [(s['tick'], h) for s in steps for h in s['children'] if h['state'] == 20000]
            require([t for t, _ in live] == list(range(birth['tick'], len(steps))) and
                    all(h['id'] == expected and h['anim'] == 9999 and 'sprite' not in h['color'] for _, h in live),
                    'changed command Helper identity or sprite availability')
            case.update(mirror=options['peer'] == actor, owner=state, line=line, sourceId=expected,
                        assignmentTick=birth['tick'], childFrames=len(live))
        else:
            # Do not count the unrelated 5900 -> 20000 activation Helper.
            alerts = [r for r in births if r['child'] == 9000]
            require('ST@3525' in defs[1000] and not writes, 'CloneZero registration')
            windows = [s for s in steps if s['target'] in (1005, 1006, 1007)]
            live = [(s['tick'], h) for s in steps for h in s['children'] if h['state'] == 9000]
            if slot == 7:
                # The same input does not reach the requested controller on these two lanes.
                # Do not use the physical palette or a different route as a substitute.
                require(not alerts and not live and not windows and all(s['state'] != 1000 for s in steps),
                        'unexpected 9000 path on configured slot')
                case.update(reached1000=False, childFrames=0, transfers=[])
            else:
                birth, = alerts
                require((birth['state'], birth['site'], birth['time'], birth['element'], birth['id']) ==
                        (1000, 'ST@3525', 13, 8, 0) and birth['owned'] and birth['copied'] and
                        birth['keyctrl'] == [False, False, False, True], 'unexpected 9000 birth')
                require([i for i, _ in live] == list(range(birth['tick'], birth['tick'] + 23)) and
                        all(h['id'] == 0 and h['anim'] == 9000 and h['color'] ==
                            dict(slot=slot, owned=True, base=2+slot) for _, h in live), 'missing sprite became visible')
                expected = ([1007] + [1006]*18 if 'crouch' in name else
                            [1006]*18 if 'stand' in name else [1005]*65)
                require([s['target'] for s in windows] == expected and
                        [s['tick'] for s in windows] == list(range(windows[0]['tick'], windows[0]['tick']+len(windows)))
                        and all(s['targetAnim'] == s['target'] and
                                s['targetStateOwner'] == s['animOwner'] == seat-1 and
                                s['spriteOwner'] == 2-seat for s in windows), 'wrong ChangeAnim2 identity or timing')
                case.update(reached1000=True, sourceId=0, childFrames=len(live), visibleFrames=0,
                            remapBase=live[0][1]['color']['base'], copied=True,
                            transfers=[dict(target=n, frames=k, stateOwner='issuer', animationOwner='issuer',
                                            spriteOwner='receiver') for n, k in Counter(expected).items()])
        cases.append(case)
    require(len(cases) == 18 and len({c['sourceId'] for c in cases if c['actor'] == 'Rugal2002'}) == 2 and
            sum(c.get('reached1000', False) for c in cases) == 8, 'incomplete refusal observations')
    write(output, dict(engine=fp['pin'], audit=native.AUDIT, binary=fp['binary'],
                       observer=fingerprint(fp['observedSources']), packages=result, cases=cases, linked=False))
    print('Verified dynamic IDs and issuer/receiver ownership in', len(cases), 'runs. Both remain unlinked.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for field in ('work', 'archives', 'output'):
        parser.add_argument('--' + field, type=Path, required=True)
    args = parser.parse_args()
    verify(args.work.resolve(), args.archives.resolve(), args.output.resolve())
