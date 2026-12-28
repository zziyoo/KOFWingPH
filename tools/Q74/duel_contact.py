"""Private two-owner ground geometry and normal HitDefs.

The calling host owns state selection, guard intent, target history and payment.
No AIR, CNS, sound or image bytes are copied into the repository.
"""
from hashlib import sha256
from pathlib import Path
import re
import sys

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS / 'Q69'))
from mixed_contact import PACKS, PINS, TARGET, _role, archive_inputs, build_ir, compile_library, require
from mixed_opening import identity, select
from owned_normal import _pair, compile_normal
from mugen_importer.state200 import collision_boxes
from duel_normals import compile_near

COMMON = 'bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081'
POSES = (0, 10, 11, 12, 20, 21, 120, 121, 130, 131, 140, 141, 150, 151, 200, 5000, 5005, 5010, 5015)


def _air(ir, action):
    rows = [a for a in ir['actions'] if a['action'] == action]
    require(len(rows) == 1 and rows[0]['loop_start'] is None, 'missing, duplicate or looping contact AIR')
    a, = rows
    times = [f['time'] for f in a['frames']]
    require(times and all(0 < n <= 600 for n in times[:-1]) and (times[-1] == -1 or 0 < times[-1] <= 600)
            and all(not f['flip'] and not f['x'] and not f['y'] for f in a['frames'])
            and all(re.match('clsn[12]', c['source'], re.I) for c in a['collisions']),
            'unsupported contact clock, transform or collision class')
    attack, hurt = (collision_boxes(a, i, normalize_edges=True) for i in (1, 2))
    require(all(hurt) and any(attack) == (action in (200, 201)), 'invalid contact collision inventory')
    return dict(action=action, durations=times, attack=attack, hurt=hurt)


def _spark(ir, action):
    a, = [a for a in ir['actions'] if a['action'] == action]
    times = [f['time'] for f in a['frames']]
    require(not a['collisions'] and a['loop_start'] is None and times and min(times) > 0,
            'unproved owned spark')
    return dict(action=action, durations=times)


def _positive(text):
    require(re.fullmatch(r'[0-9]+', text), 'unproved normal integer')
    return int(text)


def _peer_hit(state, air):
    """The second library uses literal HitDef fields with MUGEN defaults."""
    n = state['number']
    header = dict(state['entries'])
    require(len(header) == len(state['entries']) and
            header == dict(type='S', movetype='A', physics='S', juggle='20', velset='0,0',
                           ctrl='0', anim=str(n), sprpriority='2', **({'poweradd': '0'} if n == 200 else {})),
            'unproved peer normal header')
    hit, leave = state['controllers']
    fields = dict(hit['entries'])
    require(hit['type'] == 'hitdef' and leave['type'] == 'changestate' and
            state['file'] == hit['file'] == leave['file'] and state['line'] < hit['line'] < leave['line'] and
            len(fields) == len(hit['entries']) and fields.pop('type').lower() == 'hitdef' and
            len(leave['entries']) == 4 and
            {k: v.lower().replace(' ', '') for k, v in leave['entries']} ==
            dict(type='changestate', trigger1='animtime=0', value='0', ctrl='1'), 'unproved peer normal order')
    activation = re.fullmatch(r'animelem\s*=\s*([1-9]\d*)', fields.pop('trigger1'), re.I)
    require(activation and int(activation[1]) <= len(air['durations']), 'unproved activation clock')
    tick = sum(air['durations'][:int(activation[1]) - 1])
    require(not any(air['attack'][:int(activation[1])-1]) and air['attack'][int(activation[1])-1],
            'unlinked first active element')

    # char.go HitDef.reset and finalizeParams. Record which values were
    # supplied by the character before filling the unambiguous defaults.
    authored = sorted(fields)
    flags = {}
    for key, expected in (('attr', 's,na'), ('animtype', 'light'), ('ground.type', 'high'),
                          ('guardflag', 'ma'), ('hitflag', 'maf'), ('air.type', 'high')):
        text = fields.pop(key, expected if key in ('hitflag', 'air.type') else '').replace(' ', '').lower()
        require(text == expected, 'unproved normal attribute ' + key)
        flags[key] = text
    priority = re.fullmatch(r'([1-7])(?:,\s*hit)?', fields.pop('priority'), re.I)
    require(priority, 'unproved normal priority')
    damage = [_positive(v.strip()) for v in fields.pop('damage').split(',')]
    require(1 <= len(damage) <= 2 and damage[0] > 0 and not any(damage[1:]), 'unproved normal damage')
    pause = _pair(fields.pop('pausetime'))
    velocity = _pair(fields.pop('air.velocity'))
    air_guard = fields.pop('airguard.velocity', None)
    if air_guard is not None:
        require(re.fullmatch(r'-?[\d.]+\s*,\s*-?[\d.]+', air_guard), 'unproved air guard velocity')
        air_guard = [float(v) for v in air_guard.split(',')]
    else:
        air_guard = [velocity[0] * 1.5, velocity[1] * 0.5]
    slide = _positive(fields.pop('ground.slidetime'))
    ground = fields.pop('ground.velocity')
    require(re.fullmatch(r'-[1-9]\d*', ground) and min(pause) > 0, 'unproved ground velocity or shake')
    sparks = []
    for key in ('sparkno', 'guard.sparkno'):
        request = fields.pop(key)
        require(re.fullmatch(r'[sS]\d+', request), 'unproved normal spark owner')
        sparks.append(int(request[1:]))
    # In this dialect guard.hittime inherits ground.slidetime, then
    # guard.slidetime and guard.ctrltime inherit guard.hittime.
    result = dict(state=n, line=state['line'], animation=air['action'], hitDefSite=hit['line'],
                  activation=tick, juggle=int(header['juggle']), spritePriority=int(header['sprpriority']),
                  authored=authored, flags=flags, id=0, priority=int(priority[1]),
                  damage=damage[0], guardDamage=damage[1] if len(damage) == 2 else 0,
                  pause=pause, guardPause=pause, slide=slide, groundHitTime=_positive(fields.pop('ground.hittime')),
                  guardHitTime=slide, guardSlide=slide, guardCtrlTime=slide, velocity=int(ground),
                  guardVelocity=int(ground), airVelocity=velocity, airGuardVelocity=air_guard,
                  airHitTime=_positive(fields.pop('air.hittime')), yAccel=0.35,
                  cornerPush=int(ground) * 1.3, spark=sparks[0], guardSpark=sparks[1],
                  sparkXY=_pair(fields.pop('sparkxy')), hitSound=_pair(fields.pop('hitsound'), sound=True),
                  guardSound=_pair(fields.pop('guardsound'), sound=True))
    require(not fields, 'unproved peer HitDef field')
    return result


def _bank(path, digest, engine, owned):
    sources, air, missing, prov = archive_inputs(path, ikemen_root=None if owned else engine)
    require(not missing and prov['zipSha256'] == digest, 'foreign duel archive')
    ir = build_ir(sources, air)
    require(not any(s['title'] == 'constants' for s in ir['otherSections']), 'unproved common override')
    actions = {n: _air(ir, n) for n in POSES + (() if owned else (201,))}
    sizes, = [dict(row['entries']) for row in ir['otherSections']
              if row['file'] == prov['dependencies']['cns'] and row['title'] == 'size']
    sounds, sparks = set(), set()
    if owned:
        normals = [compile_normal(ir), compile_near(ir)]
        role = _role(ir, prov, select(ir, prov, 200), actions[200], 'attack')
        for normal in normals:
            for c in normal['controllers']:
                if c['kind'] == 'playsnd':
                    sounds.add(tuple(c['effect']['sound']))
                if c['kind'] == 'hitdef':
                    sounds.update(tuple(c['effect'][key]) for key in ('hitsound', 'guardsound'))
                    sparks.update(c['effect'][key] for key in ('sparkno', 'guard.sparkno'))
    else:
        require(sources.native_common.collision_system_source, 'unproved collision engine')
        library = compile_library(sources, air, ir, standing_only=True)
        winner, = [r['winner'] for r in library['shadowed'] if r['state'] == 0]
        idle = select(ir, prov, 0)
        require(idle['file'] == winner['file'] and idle['line'] == winner['line'], 'foreign standing owner')
        role = _role(ir, prov, idle, actions[0], 'hurt')
        normals = []
        for n in (200, 201):
            row = select(ir, prov, n)
            require(not any(c['type'] == 'attackmulset' for s in ir['states'] if s['number'] in (-3,-2,-1,n)
                            for c in s['controllers']), 'unproved attack modifier')
            move = _peer_hit(row, actions[n])
            move['ownerSha256'] = prov['memberSha256'][row['file']]
            normals.append(move)
            sounds.update(tuple(move[key]) for key in ('hitSound', 'guardSound'))
            sparks.update((move['spark'], move['guardSpark']))
    bank = identity(path, prov, sounds)
    # Geometry below owns the two complete tracks. _role already proved
    # coordinates, source selection and corresponding immutable member IDs.
    for key in ('durations', 'boxes', 'action', 'line', 'state'):
        role.pop(key)
    return dict(**role, attackDistance=_positive(sizes['attack.dist']), soundSha256=bank['soundSha256'],
                sounds=bank['sounds'], sparks=[_spark(ir, n) for n in sorted(sparks)],
                normals=normals, animations=list(actions.values()))


def compile_contact(archives: Path, engine: Path) -> dict:
    archives, engine = Path(archives), Path(engine).resolve()
    owners = PACKS['CloneZero2000'], TARGET
    selected = {}
    for path in archives.glob('*.zip'):
        digest = sha256(path.read_bytes()).hexdigest()
        if digest in owners:
            require(digest not in selected, 'duplicate duel owner')
            selected[digest] = path
    require(len(selected) == 2, 'missing duel owner')
    pins = {**PINS, 'src/system.go': 'cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1',
            'data/common.const': COMMON}
    for name, digest in pins.items():
        source = engine / name
        require(source.resolve().is_relative_to(engine) and source.is_file() and
                sha256(source.read_bytes()).hexdigest() == digest, 'unproved duel engine ' + name)
    text = (engine / 'data/common.const').read_text(encoding='utf-8-sig')
    def constant(key):
        value, = re.findall(r'(?im)^\s*' + re.escape(key) + r'\s*=\s*(-?[\d.]+)\s*;', text)
        return float(value)
    require(constant('Legacy.CornerPushDefaults') == -1, 'unproved corner push defaults')
    return dict(scope='authored-duel-contact-v1', engine=pins,
                attackPowerMul=constant('Default.Attack.LifeToPowerMul'),
                receivePowerMul=constant('Default.GetHit.LifeToPowerMul'),
                owned=_bank(selected[owners[0]], owners[0], engine, True),
                peer=_bank(selected[owners[1]], owners[1], engine, False),
                dependencyClosed=False, finalLinked=False)
