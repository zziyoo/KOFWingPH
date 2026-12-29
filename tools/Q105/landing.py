"""Private projection of a living peer's selected public downed states."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import struct
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT/'tools/Q86'), str(ROOT/'tools/Q80')]
from owned_ko import (ENGINE, PACKS, PEER, _expr, archive_inputs, bits, build_ir, encode,
                      identity, read_sff, require, select)
from knockout import FILE, _constants, _program, compile_library
from mugen_importer.state200 import collision_boxes


def _release(path):
    # Zero's body remains authoritative until SelfState. Carry over enough
    # motion information to validate the handoff independently on restore.
    src, text, missing, prov = archive_inputs(path)
    require(not missing and prov['zipSha256'] == PACKS['CloneZero2000'], 'unverified throw owner')
    ir = build_ir(src, text)
    def sites(number, kind):
        return [dict(c['entries']) for c in select(ir, prov, number)['controllers'] if c['type'] == kind]
    acquire, = sites(1500, 'hitdef')
    require(acquire['p2stateno'] == '1502' and acquire['fall'] == '1' and
            not any(k.startswith(('fall.', 'down.', 'ground.fall')) and k != 'fall.recover' for k in acquire)
            and not any(sites(n, 'hitfallset') for n in (1502, 1406)), 'unverified throw fall receipt')
    transfer, = sites(1501, 'targetstate')
    number = int(transfer['value'])
    row = select(ir, prov, number)
    start, = sites(number, 'velset')
    accel, = sites(number, 'veladd')
    immune, = sites(number, 'nothitby')
    leave, = sites(number, 'selfstate')
    poses = sites(number, 'changeanim')
    normal = lambda v: v.lower().replace(' ', '')
    guard = re.fullmatch(r'time>(\d+)', normal(accel['trigger1']))
    require(number == 1406 and dict(row['entries']) == dict(type='A', movetype='H', physics='N') and
            normal(start['trigger1']) == 'time=0' and guard and normal(leave['trigger1']) == 'vely>0&&posy>=0'
            and leave['value'] == '5100' and immune['value'] == 'SCA' and immune.get('time', '1') == '1'
            and normal(immune['trigger1']) == '1' and not sites(number, 'posadd') and not sites(number, 'posset')
            and normal(sites(1501, 'targetbind')[0]['pos']).split(',')[1] == '0'
            and sites(1502, 'posset')[0]['y'] == '0', 'unproved live release')
    require([int(p['value']) for p in poses] == [5052, 5030, 5050, 5050], 'unknown airborne animation path')
    return dict(archive=prov['zipSha256'], owner=ir['sourceFiles'][row['file']], previous=number,
                state=int(leave['value']), site=row['controllers'][-1]['line'],
                first=int(poses[0]['value']), animation=int(poses[2]['value']),
                velocity=[bits(start[k], row, 'velset') for k in ('x','y')],
                acceleration=bits(accel['y'], row, 'veladd'), delay=int(guard[1]), immune=1)


def _track(ir, sprites, number):
    air, = [a for a in ir['actions'] if a['action'] == number]
    frames = air['frames']
    duration = [f['time'] for f in frames]
    keys = [(f['group'], f['image']) for f in frames]
    require(air['loop_start'] is None and duration and all(0 < t <= 600 for t in duration[:-1])
            and (duration[-1] == -1 if number in (5050, 5160) else 0 < duration[-1] <= 600)
            and all(sprites[key] == 1 for key in keys) and all(not f['flip'] for f in frames)
            and not any(collision_boxes(air, 1, normalize_edges=True)), 'unverified peer landing AIR')
    return dict(action=number, durations=duration, sprites=keys, offsets=[(f['x'], f['y']) for f in frames])


def _literal(raw):
    return format(struct.unpack('<f', struct.pack('<I', raw))[0], '.9f')


def _bodies(common, library, constants, *, living_only=False):
    # Specialize the pinned ZSS for a living initial fall with nonzero
    # fall.yvel, sysVar(0)=0 and base (last digit zero) landing animations.
    # Keep dynamic predicates, persistence and effects in the shared IR.
    lines = common.text.splitlines()
    impact = _program(common, library, living_only=living_only)['impact']
    bodies = []
    def match(n, pattern):
        m = re.fullmatch(pattern, lines[n-1].partition('#')[0].strip())
        require(m, 'unverified public landing site ' + str(n))
        return m.groups()
    def body(number, move):
        first = library['declarations'][str(number)]
        require(number in library['selected'] and
                match(first, r'\[StateDef (\d+); type: L; movetype: ([HI]); physics: N;\]') == (str(number), move),
                'shadowed landing body')
        bodies.append(dict(state=number, line=first, owner=library['sha256'],
                           header=dict(type='L', movetype=move, physics='N'), controllers=[]))
    def add(n, kind, trigger, effect, once=False):
        bodies[-1]['controllers'].append(dict(line=n, kind=kind, all=[], groups=[[_expr(trigger)]],
                                             persistent=int(not once), ignoreHitPause=False, effect=effect))
    def guard(n):
        value, = match(n, r'(?:\} else )?if (.+) \{')
        return value
    def action(n, trigger, once=False):
        kind, args = match(n, r'([a-zA-Z]+)\{(.*)\}')
        require(kind.lower() in ('fallenvshake','changeanim','posset','velset','velmul','veladd','changestate',
                                'hitfalldamage','posfreeze','hitfallvel','hitfallset','nothitby','forcefeedback'),
                'unlinked public recovery action')
        fields = dict(x.strip().split(': ', 1) for x in args.split(';') if x)
        if fields.get('value') == '$a':
            # Each base action is in the non-variant interval. No ending
            # digit is inherited by IkSys_SelfAnimExistAddMod10.
            fields['value'], = match(n-1, r'.*?, (\d+)\);')
        if kind == 'notHitBy':
            slot = int('value2' in fields)
            mask = fields.pop('value2' if slot else 'value').replace(' ', '')
            require(mask in ('SCA', ',NT,ST,HT'), 'unlinked rise mask')
            effect = dict(time=_expr(fields['time']), slot=slot,
                          mask=7 if mask == 'SCA' else (1 << 7) | (1 << 10) | (1 << 13))
        elif kind == 'forceFeedback':
            effect = dict(waveform=fields['waveform'], time=_expr(fields['time']),
                          amplitude=[bits(v.strip(), {}, 'ampl') for v in fields['ampl'].split(',')])
        else:
            params = {'const(movement.down.bounce.offset.y)': _literal(constants['bounceOffset'][1]),
                      'const(movement.down.bounce.yAccel)': _literal(constants['bounceAccel'])}
            effect = {k:_expr(params.get(v,v)) for k,v in fields.items()}
        add(n,kind.lower(),trigger,effect,once)
    def write(n, trigger):
        slot, value = match(n, r'sysVar\((\d)\) := (.+);')
        add(n,'varset',trigger,dict(bank='sysvar', slot=int(slot), expression=_expr(value)))
    def ground(n, trigger):
        match(n, r'call IkSys_HitGroundEffect\(sysVar\(1\)\);')
        sample = f"(sysvar(1) > {impact['low']}) + (sysvar(1) > {impact['high']})"
        add(impact['animationLine'], 'gamemakeanim', trigger, dict(call=n, pos=[_expr('0'),_expr('0')],
            value=_expr(str(impact['animation']) + ' + ' + sample), under=_expr(f"sysvar(1) <= {impact['high']}")))
        add(impact['soundLine'], 'commonsound', trigger,
            dict(call=n, group=impact['sound'], sample=_expr(sample), channel=-1))

    body(5100, 'H')
    entry = guard(742)
    action(746,entry)
    write(747,entry)
    for n in range(750,754):
        action(n,entry)
    ground(758,guard(757))
    action(760,guard(759))
    action(762,'1')
    action(764,guard(763))
    action(767,guard(766))

    body(5101, 'H')
    for n in range(776,779):
        action(n,guard(774))
    match(779, r'posAdd\{x: const\(movement.down.bounce.offset.x\)\}')
    require(constants['bounceOffset'][0] == 0, 'unlinked horizontal bounce offset')
    action(782,guard(781))
    action(785,guard(784).replace('const(movement.down.bounce.groundlevel)',_literal(constants['bounceGround'])))

    body(5110, 'H')
    entry = guard(795)
    for n in (796,799,801,802):
        action(n,entry)
    write(804,entry)
    ground(807,entry+' && '+guard(806))
    action(809,entry)
    complete, = match(811, r'let atEq0OrSv0 = (.+);')
    match(816, r'persistent\(0\) if anim != \[5111, 5119\] \{')
    action(817,complete,once=True)
    write(824,guard(823))
    action(826,'1')
    action(828,guard(827).replace('const(movement.down.friction.threshold)',_literal(constants['threshold'])))
    action(832,guard(830)+' && '+guard(831))

    body(5120, 'I')
    for n in (844,845):
        action(n,guard(842))
    action(847,'1')
    for n in range(849,853):
        action(n,guard(848))
    return bodies


def compile_landing(archives: Path, engine: Path) -> dict:
    engine = engine.resolve()
    for name, pin in ENGINE.items():
        member = engine/name
        require(member.resolve().is_relative_to(engine) and sha256(member.read_bytes()).hexdigest() == pin,
                'unverified landing engine ' + name)
    paths = [(sha256(p.read_bytes()).hexdigest(),p) for p in archives.glob('*.zip')]
    peer, = [p for digest,p in paths if digest == PEER]
    path, = [p for digest,p in paths if digest == PACKS['CloneZero2000']]
    release = _release(path)
    src, air, missing, prov = archive_inputs(peer, ikemen_root=engine)
    require(not missing and src.sprite_source and prov['zipSha256'] == PEER and
            src.native_common.collision_system_source == ENGINE['src/system.go'], 'missing peer recovery dependency')
    ir = build_ir(src, air)
    library = compile_library(src, air, ir, standing_only=True)
    cns = ir['sourceInfo']['characterCnsMember']
    data, = [dict(s['entries']) for s in ir['otherSections'] if s['file'] == cns and s['title'] == 'data']
    defaults = _constants(ir, engine)
    constants = {k:defaults[k] for k in ('bounceOffset','bounceAccel','bounceGround','threshold','fallY')}
    constants.update(lieDownTime=int(data['liedown.time']), volume=int(data['volume']),
                     fallDefenceUp=int(data['fall.defence_up']), inheritFallX=True)
    require(10 < constants['lieDownTime'] <= 600 and constants['fallY'] and
            any(a['action'] == 5062 for a in ir['actions']) and any(s['number'] == 0 for s in ir['states']),
            'unproved recovery delay, bounce, animation or idle destination')
    resources = identity(peer, prov, set())
    require(resources['spriteSha256'] == sha256(src.sprite_source[1]).hexdigest(), 'unlinked peer SFF')
    keys = Counter((s.group,s.image) for s in read_sff(src.sprite_source[1]))
    tracks = [_track(ir, keys, n) for n in (5052,5050,5100,5160,5170,5110,5120)]
    return dict(scope='public-live-selfstate-v1', engine=ENGINE, common=FILE, resources=resources,
                release=release, constants=constants, cnsSha256=ir['sourceFiles'][cns],
                program=dict(bodies=_bodies(src.native_common, library, constants)),
                animations=tracks, dependencyClosed=False, finalLinked=False)


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    for key in ('archives','engine','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    args = parser.parse_args()
    require(not args.out.resolve().is_relative_to(ROOT) and not args.out.exists(), 'fresh private output required')
    wire = encode(compile_landing(args.archives,args.engine))
    args.out.parent.mkdir(exist_ok=True,parents=True)
    with args.out.open('xb') as stream:
        stream.write(wire)
    print('landing',sha256(wire).hexdigest())
