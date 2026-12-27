"""Run only against the pinned State 1000 observer in an isolated scratch tree."""
import json
import os
import shutil
import subprocess
from pathlib import Path

import state1000 as audit
from state9001 import fixture

native = audit.native
IK = native.ROOT / 'build/ik'
OUT = native.ROOT / 'build/joint'
DOC = audit.DOC / 'state1000-joint.json'
CLOCK = 145


def fixture_files(offset, height, install):
    # The receiving clone gets one shot. No controller changes to the attacker.
    original = IK / 'chars/clonezero'
    target = IK / 'chars/joint'
    if install and not target.exists():
        shutil.copytree(original, target)
    shot = fixture.states('hit').split('[State -2, shot]')[1]
    shot = shot.replace('trigger1 = var(0) = 21', f'trigger1 = !IsHelper && GameTime = {CLOCK}')
    shot = shot.replace('offset = 15,-65', f'offset = {offset},-{height}')
    observer = '''
[State -2, audit]
type = PrintToConsole
trigger1 = !IsHelper && RoundState = 2
ignorehitpause = 1
text = "JOINT %d %d %d %d %d %d %d %d %d %d %d"
params = GameTime, ID, (enemy,ID), NumProj, (enemy,NumProj), ProjVar(-1,0,projid), ProjVar(-1,0,vel x), ProjVar(-1,0,facing), (enemy,ProjVar(-1,0,projid)), (enemy,ProjVar(-1,0,vel x)), (enemy,ProjVar(-1,0,facing))
'''
    extra = fixture.windows_bytes(observer + '\n[State -2, shot]' + shot)
    cns = 'Zero2k0_-2.cns'
    contents = (original / cns).read_bytes()
    marker = b'[Statedef -2]'
    audit.require(contents.count(marker) == 1, 'unique fixture insertion')
    air = 'Zero2k0.air'
    changes = {cns: contents.replace(marker, marker + extra),
               air: (original / air).read_bytes() + fixture.windows_bytes(fixture.ANIM)}
    if install:
        for name, data in changes.items():
            (target / name).write_bytes(data)
    raw, = native.RAW.iterdir()
    for source in original.rglob('*'):
        if not source.is_file():
            continue
        name = source.relative_to(original).as_posix()
        actual = source.read_bytes()
        audit.require(actual == (raw / name).read_bytes(), 'unverified root dependency')
        audit.require((target / name).read_bytes() == changes.get(name, actual), 'fixture drift')
    return native.sha256_bytes(extra + fixture.windows_bytes(fixture.ANIM))


def run(spec, stage, seat, restore, joint=True):
    name = spec['name']
    folder = OUT / ('restore' if restore else 'normal') / name
    folder.mkdir(exist_ok=True, parents=True)
    scenario = folder / (name + '.scenario.json')
    scenario.write_text(json.dumps(spec), encoding='utf8')
    trace = folder / (name + '.ndjson')
    trace.unlink(missing_ok=True)
    env = dict(os.environ, GOMAXPROCS='2', R19T_TRACE=str(trace), R19T_SCENARIO=str(scenario), CZ_RESTORE=str(int(restore)))
    env['PATH'] = audit.native_probe.DLL_DIR + os.pathsep + env['PATH']
    pair = [native.P1, native.P2]
    if joint:
        pair[1-seat] = 'joint/Zero2k0Boss.def'
    args = [str(IK/'Observed.exe'), '-p1', pair[0], '-p2', pair[1], '-s', stage, '-time', '99',
            '-rounds', '1', '-windowed', '-nojoy', '-nosound', '-speedtest']
    print(name, restore, flush=True)
    with (folder / (name + '.stderr.log')).open('wb') as err, (folder / 'out.log').open('wb') as out:
        subprocess.run(args, cwd=IK, env=env, stdout=out, stderr=err, timeout=2400, check=True)
    return audit.gate(spec, restore)


def setup():
    pin = audit.verify_source(IK, native.RAW)
    audit.require(pin == json.loads((audit.DOC/'state1000.json').read_text(encoding='utf8'))['provenance'], 'pins')
    audit.OUT = OUT


def combo(seat, offset, height, install):
    sign = 1 - 2*seat
    spec = audit.payload(f'joint_{abs(offset)}_{height}_p{seat+1}', 'hit', audit.motion(seat, sign))
    stage, sha = native.ensure_stage(*([-70, -30] if not seat else [30, 70]), wide=True, no_screen_wall=True)
    return spec, stage, sha, fixture_files(offset, height, install)


FIELDS = 'aState aTime aPower bState bTime bPower bLife received stateOwner v6 v9 hitDef contact hState hTime'.split()


def observed(seat, spec, rows):
    frames = audit.select(rows, 'before-command')
    creates = [e for e in audit.events(rows, 'helper_create') if e['helper']['st'] == 9000]
    born, = creates
    helper = born['helper']['id']
    changes = [[e['frame']-123, e['from'], e['to']] for e in audit.events(rows, 'state_change')
               if e['actor']['id'] == helper]
    records = [dict(zip(audit.HEADER, row, strict=True)) for row in audit.timeline(frames, seat, helper)]
    zero, victim = records[0]['aId'], records[0]['bId']
    audit.require(born['helper']['parentId'] == zero and zero != victim, 'Helper parent')
    # Compare to the independent zero-v-zero six-hit control, not just end totals.
    import csv
    name = 'cz1000_p1_right_hit' if not seat else 'cz1000_p2_left_hit'
    with (audit.DOC/'state1000.csv').open(encoding='utf8') as f:
        control = [r for r in csv.DictReader(f) if r['case'] == name]
    for a, b in zip(records, control, strict=True):
        for key in FIELDS[:-2]:
            audit.require(str(a[key]) == b[key], (name, a['rel'], key, a[key], b[key]))
    edges = [(e['actor']['id'], e['from'], e['to'], e['phase'])
             for e in audit.events(rows, 'state_change') if e['frame'] == 123+37]
    expected = [(victim, 5000, 1005, 'actionRun'), (helper, 9000, 5000, 'after-collision'),
                (helper, 5000, 9001, 'after-collision')]
    audit.require([x for x in edges if x[0] in (helper, victim)] == expected, 'dispatch order')
    audit.require(changes == [[25, 0, 9000], [37, 9000, 5000], [37, 5000, 9001]], 'helper changes')
    for t, row in enumerate(records):
        state, time = (9000, t-25) if 26 <= t <= 37 else (9001, t-38) if 38 <= t <= 41 else ('', '')
        audit.require((row['hState'], row['hTime']) == (state, time), ('helper', t))
    return changes, records


def projectiles(folder, seat, rows):
    # The pinned Go formatter reports ProjVar float32 via a %d diagnostic.
    # Decode that exact numeric form, never publish arbitrary console strings.
    import re
    def number(x):
        if x == '(Undefined)':
            return None
        typed = re.fullmatch(r'%!d\(float32=(-?\d+)\)', x)
        return int(typed[1] if typed else x)
    samples = []
    for line in (folder/'out.log').read_bytes().splitlines():
        if not line.startswith(b'JOINT '):
            continue
        time, actor, enemy, count, other, *values = map(number, line.decode('ascii').split()[1:])
        t = time-125
        audit.require(t == len(samples) and actor == rows[t]['bId'] and enemy == rows[t]['aId'], 'observer IDs')
        sign = 1-2*seat
        incoming = 21 <= t <= 37
        outgoing = 39 <= t <= 57
        audit.require([count, other] == [int(incoming), int(outgoing)], ('count', t))
        shot = values[:3] if incoming else values[3:] if outgoing else []
        audit.require(shot == ([8100, 10, -sign] if incoming else [9001, 12, sign] if outgoing else []),
                      ('projectile', t, shot))
        samples.append([actor if incoming else enemy, *shot] if shot else [])
    audit.require(len(samples) == len(rows), 'missing observer ticks')
    return samples


def verify_observer_replay(normal, restored, cuts, length):
    # PrintToConsole still reports the abandoned trial tick. Require the exact
    # original reading twice at each cut, not just the surviving stream.
    def readings(file):
        return [line for line in file.read_bytes().splitlines() if line.startswith(b'JOINT ')]
    stream = readings(normal)
    audit.require(len(stream) == length, 'continuous count')
    expected = [line for t, line in enumerate(stream) for _ in range(1 + int(t in cuts))]
    audit.require(readings(restored) == expected, 'restored projectile observation')
    return native.sha256_bytes(b'\n'.join(expected))


CONTROLS = ('hit', 'block', 'six_cancel', '23x', '6x')


def controls(capture):
    # Two unmodified roots for the route comparisons, without the overlay.
    from state1000_route import routes
    reference = json.loads((audit.DOC/'state1000-route.json').read_text(encoding='utf8'))
    for name, x, windows in routes():
        if name not in CONTROLS:
            continue
        base, = (r for r in reference if r['scenario']['name'] == 'cz_route_' + name)
        audit.require(windows == base['scenario']['inputs'], 'route input')
        for window in windows:
            window['seat'] = 1-window['seat']
            window['buttons'] = ['left' if b == 'right' else b for b in window['buttons']]
        yield from read_control(name, base, windows, x, capture)
        if name == 'block':
            # When P1 walks first, the identical mirror crosses the far punch
            # boundary. Start guarding on the button tick to keep near 5C.
            from copy import deepcopy
            near = deepcopy(windows)
            near[1]['startRS2'] = near[0]['startRS2']
            yield from read_control('guard215', base, near, x, capture)


def read_control(name, base, windows, x, capture):
    spec = dict(base['scenario'], name='mirror_' + name, inputs=windows)
    stage, stage_sha = native.ensure_stage(-x, 70, wide=True, no_screen_wall=True)
    rows, digest, _ = run(spec, stage, 1, False, joint=False) if capture else audit.gate(spec)
    frames = audit.select(rows, 'before-command')
    audit.require([audit.root(frames[0], i)['x'] for i in (0, 1)] == [-x, 70], 'mirror spacing')
    changes = []
    for t, frame in enumerate(frames):
        root = audit.root(frame, 1)
        fields = [root['st'], root['pw'], *root['contact']]
        if not changes or fields != changes[-1][1:]:
            changes.append([t, *fields])
        if (t == 13 and name == '23x') or root['st'] in (1000, 260, 265):
            break
    print(name, changes, flush=True)
    yield dict(scenario=spec, startX=[-x, 70], stageSha256=stage_sha, traceSha256=digest,
               changes=changes)


def collect(capture):
    setup()
    result = []
    for seat in (0, 1):
        spec, stage, sha, fixture_sha = combo(seat, -165, 125, capture)
        def get(restore):
            if capture:
                return run(spec, stage, seat, restore)
            return audit.gate(spec, restore)
        raw, digest, _ = get(False)
        replay, restored, cuts = get(True)
        audit.compare_restore(raw, replay)
        changes, rows = observed(seat, spec, raw)
        shots = projectiles(OUT/'normal'/spec['name'], seat, rows)
        observer = verify_observer_replay(OUT/'normal'/spec['name']/'out.log',
                                          OUT/'restore'/spec['name']/'out.log', cuts, len(rows))
        result.append(dict(projectiles=shots, observerReplaySha256=observer, seat=seat, scenario=spec,
                           fixtureSha256=fixture_sha, stageSha256=sha,
                           traceSha256=digest, restoreSha256=restored, cuts=cuts, changes=changes,
                           frames=[[row[k] for k in FIELDS] for row in rows]))
    return dict(provenance=json.loads((audit.DOC/'state1000.json').read_text(encoding='utf8'))['provenance'],
                fields=FIELDS, cases=result, controls=list(controls(capture)))


if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--capture', action='store_true', help='refresh both pairs and six controls')
    parser.add_argument('--write', action='store_true', help='publish only the validated numeric subset')
    args = parser.parse_args()
    data = collect(args.capture)
    if args.write:
        DOC.write_text(json.dumps(data, separators=(',', ':')) + '\n', encoding='utf8', newline='\n')
    else:
        audit.require(data == json.loads(DOC.read_text(encoding='utf8')), 'joint trace drift')
    print('Native joint traces and restores match')
