"""Digest-bound public ground guard selected by a real receiver DEF.

The attacking root owns the HitDef. No archive paths are inferred from filenames,
and a compiled projection grants neither permission to collide nor to pay a hit.
"""
from hashlib import sha256
from pathlib import Path
import re
import struct
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q69'))
from mixed_contact import PACKS, PINS, TARGET, archive_inputs, build_ir, compile_normal, require
from mugen_importer.common_guard import program as guard_program
from mugen_importer.common_guard_hit import program as hit_program
from mugen_importer.common_jump_start import instructions
from mugen_importer.common_states import FILE, compile_library
from mugen_importer.source_float import bits
from mugen_importer.state200 import collision_boxes


def _air(ir, number):
    row, = [a for a in ir['actions'] if a['action'] == number]
    durations = [f['time'] for f in row['frames']]
    held = number in (130, 131, 150, 151)
    require(row['loop_start'] is None and durations and
            (durations == [-1] if held else all(0 < t <= 3600 for t in durations)) and
            all(not f['x'] and not f['y'] and not f['flip'] for f in row['frames']),
            'unsupported receiver AIR transform or clock')
    boxes = collision_boxes(row, 2, normalize_edges=True)
    require(all(boxes) and not any(collision_boxes(row, 1, normalize_edges=True)),
            'missing or attacking receiver collision')
    return dict(action=number, durations=durations, boxes=boxes)


def _crouch(source, library, engine, movement):
    # AIR 11 is a finite loop in this package. Do not convert it to the -1
    # hold required by the older common_crouch projection.
    lines = source.text.splitlines()
    states = []
    for number, following, axis in ((10, 11, 'C'), (11, 12, 'C'), (12, 20, 'S')):
        require(number in library['selected'], 'locally shadowed public crouch')
        start, end = (library['declarations'][str(k)] for k in (number, following))
        priority = ' sprpriority: 0;' if number == 11 else ''
        header = f'[StateDef {number}; type: {axis}; physics: {axis}; anim: {number};{priority}]'
        require(lines[start-1] == header, 'unverified crouch state')
        states.append(dict(state=number, line=start, posture=axis, animation=number,
                           instructions=instructions(enumerate(lines[start:end-1], start+1), require)))
    require('crouch.friction.threshold' not in dict(movement['entries']), 'overridden crouch threshold')
    native = (engine/'src/char.go').read_text().splitlines()
    default = re.fullmatch(r'\s*cm\.crouch\.friction_threshold = ([.0-9]+)', native[541])
    require(default is not None, 'unknown native crouch threshold')
    return dict(states=states, threshold=bits(default[1], movement, 'crouch.friction.threshold'),
                defaultLine=542)


def _resolved(node, previous):
    # Same bounded bank as SourceOwnedNormal.CheckBank. Preserve binary32
    # rounding at each arithmetic boundary in the attacker's authored AST.
    def scalar(x):
        return struct.unpack('<f', struct.pack('<f', x))[0]
    kind, op = node['kind'], node['value']
    args = [_resolved(a, previous) for a in node['args']]
    if kind == 'number':
        return scalar(float(op))
    if kind == 'symbol' and op == 'prevstateno':
        return previous
    if kind == 'call' and op == 'var' and args in ([12], [13]):
        return 0
    if kind == 'interval' and op == '=[)':
        return int(args[1] <= args[0] < args[2])
    if kind == 'unary' and op == '-':
        return -args[0]
    if kind == 'binary':
        a, b = args
        if op == '||':
            return int(bool(a or b))
        if op in ('+', '-', '*'):
            return scalar({'+': a+b, '-': a-b, '*': a*b}[op])
    raise ValueError('unproved guard contact expression')


def _receipts(attacker, movement, ir, friction):
    s, air, missing, provenance = archive_inputs(attacker)
    require(not missing and provenance['zipSha256'] == PACKS['CloneZero2000'], 'missing guard attacker')
    source = build_ir(s, air)
    attack = compile_normal(source)
    state, = [st for st in source['states'] if st['number'] == attack['state']]
    (index, site), = [(i, c) for i, c in enumerate(attack['controllers']) if c['kind'] == 'hitdef']
    payload = site['effect']
    # Q69's closed field inventory excludes explicit guard velocity, slide,
    # hit time and friction. char.go:937-946 inherits each independently.
    require(payload['guardflag']=='m' and not set(payload).intersection({
        'guard.velocity','guard.slidetime','guard.hittime','stand.friction','crouch.friction'}),
        'unproved guard fallback')
    pause, shake = payload['guard.pausetime']
    receipts = []
    for previous in (0, attack['state']):
        slide = _resolved(payload['ground.slidetime'], previous)
        ctrl = _resolved(payload['guard.ctrltime'], previous)
        velocity = _resolved(payload['ground.velocity'], previous)
        require(0 < ctrl <= slide <= 30 and slide == int(slide) and ctrl == int(ctrl)
                and -32 <= velocity < 0 and pause == 0 and shake == 1 and
                _resolved(payload['ground.cornerpush.veloff'], previous) == 0,
                'unsupported guard contact clock or motion')
        receipts.append(dict(state=attack['state'], previousState=previous, controllerIndex=index,
            attackerFile=state['file'], attackerLine=site['line'], attackerSha256=attack['ownerSha256'],
            receiverFile=movement['file'], receiverLine=movement['line'],
            receiverSha256=ir['sourceFiles'][movement['file']], attackerPause=pause, shakeTime=shake,
            hitTime=int(slide), slideTime=int(slide), ctrlTime=int(ctrl), guardVelocity=velocity,
            standFriction=friction['stand.friction'], crouchFriction=friction['crouch.friction']))
    return receipts


def compile_guard(archives: Path, engine: Path) -> dict:
    engine = engine.resolve()
    for filename, digest in PINS.items():
        path = engine/filename
        require(path.resolve().is_relative_to(engine) and sha256(path.read_bytes()).hexdigest() == digest,
                'unverified public guard engine')
    selected = {}
    for path in archives.glob('*.zip'):
        digest = sha256(path.read_bytes()).hexdigest()
        if digest in (TARGET, PACKS['CloneZero2000']):
            require(digest not in selected, 'ambiguous guard source')
            selected[digest] = path
    require(len(selected) == 2, 'missing guard participant')
    sources, air, missing, prov = archive_inputs(selected[TARGET], ikemen_root=engine)
    require(not missing and prov['zipSha256'] == TARGET and sources.native_common.collision_system_source,
            'unproved guard receiver or collision system')
    ir = build_ir(sources, air)
    info = ir['sourceInfo']
    cns = info['characterCnsMember']
    size, = [dict(r['entries']) for r in ir['otherSections'] if r['file']==cns and r['title']=='size']
    require(not info.get('coordinateScopeError') and not info.get('ikemenversion') and
            info.get('localcoord','320').replace(' ','') in ('320','320,240') and
            size['xscale']==size['yscale']=='1' and size['draw.offset'].replace(' ','')=='0,0',
            'unproved guard coordinates')
    movement, = [r for r in ir['otherSections'] if r['file']==cns and r['title']=='movement']
    values = dict(movement['entries'])
    require(len(values)==len(movement['entries']), 'duplicate receiver constants')
    friction = {k:float(values[k]) for k in ('stand.friction','crouch.friction')}
    require(all(0 < v <= 1 for v in friction.values()), 'invalid guard friction')
    commands = []
    for key, token in (('holdback', '/$B'), ('holddown', '/$D')):
        cmd, = [c for c in ir['commands'] if dict(c['entries']).get('name') == '"'+key+'"']
        require(cmd['file']==info['commandMember'] and len(cmd['entries'])==3 and
                dict(cmd['entries'])==dict(name='"'+key+'"', command=token, time='1'),
                'unproved receiver hold command')
        commands.append(dict(line=cmd['line'], name=key, command=token))
    lib = compile_library(sources, air, ir, standing_only=True)
    def public(fn):
        program = fn(sources.native_common, lib, ir, sources, engine, require, PINS[FILE])
        return dict(program=program, dependencyClosed=False, finalLinked=False)
    guard, hit = public(guard_program), public(hit_program)
    tracks = [_air(ir, n) for n in (10,11,12,120,121,130,131,140,141,150,151)]
    require(tracks[1]['durations']==[1] and
            [dict(action=a['action'], durations=a['durations']) for a in tracks[3:]] ==
            guard['program']['animations'] + hit['program']['animations'], 'guard AIR clock drift')
    return dict(scope='selected-public-guard-receiver-v1', archiveSha256=prov['zipSha256'],
                attackerSha256=PACKS['CloneZero2000'], definitionSha256=prov['definitionSha256'],
                commandSha256=ir['sourceFiles'][info['commandMember']],
                airSha256=prov['memberSha256'][prov['dependencies']['anim']],
                engine={**PINS,'src/system.go':sources.native_common.collision_system_source},
                commands=commands, guard=guard, guardHit=hit, animations=tracks,
                crouch=_crouch(sources.native_common, lib, engine, movement),
                receipts=_receipts(selected[PACKS['CloneZero2000']], movement, ir, friction),
                dependencyClosed=False, finalLinked=False)
