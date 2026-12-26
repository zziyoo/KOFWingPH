"""Strict, isolated Clone Zero reflection lowering. Never writes roster data."""
import json
import re
import sys
from fractions import Fraction
from pathlib import Path

from build_clone_zero import (ROOT, RAW_AIR, elem_starts, frac, frame_boxes, hurtbox_timeline,
                              json_box, parse_air, states)
from import_characters import decode_source, sections
from native_compare import raw_source_hash

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gate  # noqa: E402

FIXTURE = ROOT / 'tests/BattleCore.Tests/Fixtures/ReflectionSource.json'
OUTPUT = ROOT / 'build/state9001/ReflectionSource.json'


def require(ok, what):
    if not ok:
        raise ValueError(f'Unsupported reflection source: {what}')


def read_package():
    trace = json.loads(gate.DOC.read_text(encoding='utf8'))
    gate.validate(trace)
    require(raw_source_hash() == trace['runtime']['rawSourceHash'], 'package digest')
    package, = RAW_AIR.iterdir()
    files = []
    for name in ('Zero2k0.cns', 'Zero2k0_common.cns', 'Zero2k0_Helper.cns'):
        files.append(dict(path=name, sections=sections(decode_source((package / name).read_bytes()))))
    actions, _ = parse_air((package / 'Zero2k0.air').read_text(encoding='latin1'))
    return states(files), {a['action']: a for a in actions}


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


def lower(st, actions):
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
    source = json.loads((ROOT / 'data/fighters/r17/CloneZero2000.json').read_text(encoding='utf8'))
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


def build_probe(check):
    doc = lower(*read_package())
    if check:
        require(doc == json.loads(FIXTURE.read_text(encoding='utf8')), 'stale test fixture')
    OUTPUT.parent.mkdir(exist_ok=True, parents=True)
    OUTPUT.write_text(json.dumps(doc, indent=2) + '\n', encoding='utf8', newline='\n')
    print('Verified native source and generated', OUTPUT.relative_to(ROOT))
