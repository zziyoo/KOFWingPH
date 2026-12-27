"""E5's bounded 9000/5000/9001 conversion and AIR box helpers for private audits."""
import hashlib
import json
import re
import sys
import zipfile
from fractions import Fraction
from pathlib import Path, PureWindowsPath

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/R17'))

from build_profiles import APPROVED, boxes_by_frame, states
from import_characters import archive_name, decode_source, sections
from mugen_importer.air import parse_air


def package_files(path):
    if hashlib.sha256(path.read_bytes()).hexdigest() != APPROVED['clone-zero-2000']:
        raise ValueError('Unexpected R17 Clone Zero archive')
    with zipfile.ZipFile(path) as package:
        members = {archive_name(info): package.read(info) for info in package.infolist() if not info.is_dir()}
    # The original observer enumerated paths in Windows path order.
    rows = [f'{p.as_posix()}:{len(members[p])}:{hashlib.sha256(members[p]).hexdigest()}'
            for p in sorted(members, key=PureWindowsPath)]
    manifest = json.loads((ROOT / 'docs/clone-zero-import/state9001-native.json').read_bytes())
    digest = hashlib.sha256('\n'.join(rows).encode('utf8')).hexdigest()
    if digest != manifest['runtime']['rawSourceHash']:
        raise ValueError('Native and source packages differ')
    return members


def read_package(path):
    members = package_files(path)
    folder, = {p.parent for p in members if p.name == 'Zero2k0.air'}
    files = []
    for name in ('Zero2k0.cns', 'Zero2k0_common.cns', 'Zero2k0_Helper.cns'):
        files.append(dict(path=name, sections=sections(decode_source(members[folder / name]))))
    actions, _ = parse_air(members[folder / 'Zero2k0.air'].decode('latin1'))
    return states(files), {a['action']: a for a in actions}


def frac(value) -> dict:
    f = value if isinstance(value, Fraction) else Fraction(str(value))
    return {'numerator': f.numerator, 'denominator': f.denominator}


def json_box(box) -> dict:
    return {name: frac(v) for name, v in zip(('minX', 'maxX', 'minY', 'maxY'), box)}


def frame_boxes(action):
    boxes = boxes_by_frame(action)
    ticks = []
    for i, f in enumerate(action['frames']):
        duration = f['time'] if f['time'] > 0 else (1 if f['time'] == -1 else 0)
        for _ in range(duration):
            ticks.append((boxes[i][1], boxes[i][2]))
    return ticks


def elem_starts(action):
    """Start tick of every 1-based AnimElem plus a sentinel at total length."""
    starts = []
    total = 0
    for f in action['frames']:
        starts.append(total)
        total += f['time'] if f['time'] > 0 else (1 if f['time'] == -1 else 0)
    starts.append(total)
    return starts


def hurtbox_timeline(action):
    ticks = frame_boxes(action)
    spans = []
    for clsn1, clsn2 in ticks:
        boxes = [json_box(b) for b in clsn2]
        if not boxes:
            raise SystemExit(f'action {action["action"]}: empty Clsn2 in move hurtbox timeline')
        if spans and spans[-1]['boxes'] == boxes:
            spans[-1]['frames'] += 1
        else:
            spans.append({'frames': 1, 'boxes': boxes})
    return spans


def require(ok, what):
    if not ok:
        raise ValueError(f'Unsupported reflection source: {what}')


def controller(section):
    values = {f['key']: re.sub(r'\s+', '', f['value'].lower()) for f in section['fields']}
    require(len(values) == len(section['fields']), 'duplicate controller field')
    return values


def exact(fields, **expected):
    require(fields == expected, expected['type'])


def capture(pattern, expression):
    match = re.fullmatch(pattern, expression)
    require(match, pattern)
    return tuple(map(int, match.groups()))


def helper_path(st):
    # The native gate checks both intra-tick edges, including the same helper ID.
    # 5000 is transient. Its generic IsHelper cleanup never gets a controller tick.
    require(st[5000]['header']['movetype'] == 'H', 'common hurt state')
    exact(controller(st[5000]['controllers'][0]), type='destroyself', trigger1='ishelper',
          ignorehitpause='1')
    for key, kind in ((9000, 'I'), (9001, 'A')):
        header = st[key]['header']
        require((header['type'], header['movetype'], header['physics'], header['velset'],
                 header['anim'], header['poweradd'], header['ctrl']) ==
                ('S', kind, 'S', '0,0', '9000', '0', '0'), 'stationary helper')
    accept, override, end = map(controller, st[9000]['controllers'])
    exact(accept, type='hitby', trigger1='1', value='sca,ap', time='2')
    exact(override, type='hitoverride', trigger1='1', attr=accept['value'], time='2',
          stateno='9001', ignorehitpause='1')
    # In this isolated move there is no projectile slot with the sensor's ID.
    exact(end, type='destroyself', trigger1='animtime=0', trigger2=end['trigger2'],
          trigger3='parent,movetype=h', trigger4='parent,stateno!=1000', trigger5='numprojid(9000)=1')
    stop, = capture(r'parent,animelem=(\d+)', end['trigger2'])
    immune, shot, remove = map(controller, st[int(override['stateno'])]['controllers'])
    exact(immune, type='nothitby', trigger1='1', value='sca,ap,aa,at', time='2')
    exact(remove, type='destroyself', trigger1=remove['trigger1'])
    duration, = capture(r'time=(\d+)', remove['trigger1'])
    return stop, duration, shot


def lower_shot(p, actions, rules):
    # Unknown fields (pause budgets, acceleration, extra triggers, multi-hit,
    # custom state transitions, etc.) must not silently become a normal return.
    fixed = {'type': 'projectile', 'trigger1': 'time=0', 'attr': 's,sp', 'projid': '9001',
             'animtype': 'digup', 'hitflag': 'maf', 'guardflag': 'm', 'projpriority': '7',
             'projanim': '9001', 'projhitanim': '9002', 'projremove': '1', 'postype': 'p1',
             'fall': '1', 'fall.recover': '0'}
    payload = set('offset velocity damage projedgebound projstagebound pausetime guard.pausetime '
                  'ground.hittime guard.slidetime guard.ctrltime ground.velocity guard.velocity '
                  'air.velocity yaccel air.hittime getpower givepower'.split())
    fx = set('sparkno guard.sparkno sparkxy hitsound guardsound'.split())
    require(set(p) == fixed.keys() | payload | fx and fixed.items() <= p.items(), 'projectile shape')
    require(p['projstagebound'] == p['projedgebound'] and p['air.velocity'] == p['ground.velocity']
            and p['guard.ctrltime'] == p['guard.slidetime'], 'bounds or reaction')
    dx, dy = capture(r'(\d+),(-\d+)', p['offset'])
    speed, = capture(r'([1-9]\d*),0', p['velocity'])
    vx, vy = capture(r'(-\d+),(-\d+)', p['ground.velocity'])
    shake, = capture(r'0,(\d+)', p['pausetime'])
    gain, guard_gain = capture(r'(\d+),(\d+)', p['getpower'])
    give, guard_give = capture(r'(\d+),(\d+)', p['givepower'])
    formula = r'ceil\(\((\d+)\+parent,var\(5\)\)\*parent,fvar\(1\)\*(\d+)/(\d+)\)'
    base, num, den, chip, cn, cd = capture(formula + ',' + formula, p['damage'])
    require(base == chip and num == cn * 10 and den == cd and
            rules['baseScale'] == dict(numerator=num, denominator=den) and
            rules['hitDefRounding'] == 'ceil', 'parent damage scale')
    boxes = [attack for attack, _ in frame_boxes(actions[int(p['projanim'])])]
    require(boxes and all(x == boxes[0] and len(x) == 1 for x in boxes), 'one constant Clsn1')
    left, right, bottom, top = boxes[0][0]
    hit = dict(firstActiveFrame=0, lastActiveFrame=0, height='Mid', damage=0,
               offsetForward=frac(dx), offsetUp=frac(-dy), halfWidth=frac(Fraction(right-left, 2)),
               halfHeight=frac(Fraction(top-bottom, 2)), groundKnockback=frac(0),
               groundKnockbackFriction=frac(0), hitstunFrames=int(p['ground.hittime']),
               blockstunFrames=int(p['guard.ctrltime']), hitstopFrames=shake,
               launchVelocityX=frac(-vx), launchVelocityY=frac(-vy), launchGravity=frac(p['yaccel']),
               knockdownFrames=int(p['fall']), wakeupFrames=0,
               getPowerHit=gain, givePowerHit=give, getPowerGuard=guard_gain, givePowerGuard=guard_give)
    # No projremovetime. E2's bounded flight covers the test stage until edge removal.
    limit = 60
    span = dict(firstFrame=1, lastFrame=limit-1, localHitbox=json_box(boxes[0][0]), hit=hit,
                dynamicDamage=dict(normalBase=base, counterBase=base, useContactDivisor=False, useVariance=False))
    return dict(projectileTypeId=p['projid'], speedX=frac(speed), speedY=frac(0), hit=hit,
                spawnAtActiveFrame=0, lifetimeFrames=limit, maxAlive=1, edgeBound=frac(p['projedgebound']),
                interaction=dict(clashesWithProjectiles=False, freezeDuringSuperPause=True),
                timeline=dict(movementFrames=limit, hitSpans=[span], removeAfterFirstContact=True,
                              latchesDynamicDamageAtSpawn=True))


def lower(st, actions, source):
    parent = st[1000]
    action = actions[int(parent['header']['anim'])]
    starts = elem_starts(action)
    spawn, = (controller(c) for c in parent['controllers'] if c['section'].lower() == 'state 1000, helper')
    exact(spawn, type='helper', trigger1=spawn['trigger1'], name='"hansha"', postype='p1',
          pos='0,0', stateno='9000', helpertype='normal', keyctrl='0', ownpal='1')
    immune, = (controller(c) for c in parent['controllers'] if c['section'].lower() == 'state 1000, nothitby')
    exact(immune, type='nothitby', trigger1=immune['trigger1'], value='sca')
    first, = capture(r'animelem=(\d+)', spawn['trigger1'])
    vulnerable, = capture(r'animelem=(\d+),<0', immune['trigger1'])
    stop, duration, projectile = helper_path(st)
    require(1 <= first < stop < len(starts) and 1 <= vulnerable < len(starts), 'parent elements')
    startup = starts[first-1]
    listen = starts[stop-1] - startup
    sensors = hurtbox_timeline(actions[int(st[int(spawn['stateno'])]['header']['anim'])])
    require(sum(s['frames'] for s in sensors) == listen and all(len(s['boxes']) == 1 for s in sensors),
            'AnimTime and parent exit must coincide')

    # Reuse the existing builder's movement, scale and single-button harness.
    # No formal routes, var(9) melee rules, HitDefs or bindings in this document.
    command, = (c for c in source['commands'] if c['commandId'] == '5A')
    shot = lower_shot(projectile, actions, source['damageRules'])
    shot['reflectionHelper'] = dict(sensor=sensors[0]['boxes'][0], sensorTimeline=sensors,
                                    listeningFrames=listen, returnFrames=duration)
    move = dict(moveId='reflection-probe', displayName='Reflection probe', commandId=command['commandId'],
                allowedFrom='Standing', startupFrames=startup, activeFrames=listen,
                recoveryFrames=starts[-1]-startup-listen, hurtboxTimeline=hurtbox_timeline(action),
                powerGainOnStart=int(parent['header']['poweradd']), invulnerableFrames=starts[vulnerable-1],
                attacks=[], cancels=[], throws=[], projectiles=[shot])
    return dict(schemaVersion=source['schemaVersion'], fighterId='CloneZeroReflectionProbe',
                displayName='Reflection probe', damageRules=source['damageRules'], movement=source['movement'],
                commands=[command], moves=[move])
