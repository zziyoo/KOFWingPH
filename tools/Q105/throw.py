"""Compile a single grounded throw and its borrowed receiver in private storage.

The match program owns command recognition, the ordered -1 controller stream,
settlement and the airborne release program. No traces or asset bytes are inputs.
"""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT/'tools/Q98'), str(ROOT/'tools/Q92')]
from grapple import ENGINE, _owner, _pair, encode, expr, identity, require, select
from normals import _track
from commands import compile_entry


def _command(ir):
    member = ir['sourceInfo']['commandMember']
    minus, = [s for s in ir['states'] if s['number'] == -1]
    require(minus['file'] == member and not any(r['title'] in ('remap', 'defaults') and
            r['file'] == member for r in ir['otherSections']), 'unproved command mapping')
    entry, = [s for s in minus['controllers'] if s['type'] == 'changestate'
              and dict(s['entries']).get('value') == '1500']
    end = next(c['line'] for c in minus['controllers'] if c['line'] > entry['line'])
    require(entry['file'] == member and sum(k == 'value' for k, _ in entry['entries']) == 1 and
            not any(i['file'] == member and entry['line'] <= i['line'] < end for i in ir['parseIssues']),
            'unresolved throw transfer')
    compiled = compile_entry(entry)
    # Keep the importer's exact string key. Transcoding a legacy CMD title
    # independently would silently disconnect -1 from both button variants.
    command, = [v for k, v in entry['entries'] if k == 'triggerall' and 'command' in v.lower()]
    name, = re.findall(r'command\s*=\s*"([^"]+)"', command, re.I)
    variants = []
    for c in ir['commands']:
        fields = dict(c['entries'])
        if fields['name'].strip('"') != name:
            continue
        steps = [v.strip() for v in fields['command'].split(',')]
        require(c['file'] == member and len(c['entries']) == len(fields) == 4
                and set(fields) == {'name','command','time','buffer.time'}
                and steps[:-1] == ['~D','DB','B'] and steps[-1] in ('a','b')
                and fields['time'] == fields['buffer.time'] == '10', 'unproved motion timing')
        variants.append(dict(line=c['line'], steps=steps, time=int(fields['time']),
                             buffer=int(fields['buffer.time'])))
    require([v['steps'][-1] for v in variants] == ['a','b'], 'incomplete throw buttons')
    return dict(name=name, owner=ir['sourceFiles'][member], variants=variants, entry=compiled)


def _effect(kind, args, sounds):
    if kind == 'hitdef':
        # Zero-damage throw. All omitted sounds, pause and damage parameters
        # are absent, and landing belongs to a later TargetState.
        require(args.pop('attr').replace(' ','').lower() == 's,st' and args.pop('hitflag') == 'M'
                and args.pop('animtype').lower() == 'hard', 'unproved grounded throw class')
        priority, mode = args.pop('priority').replace(' ','').lower().split(',')
        power = _pair(args.pop('getpower'))
        fields = {k:int(args.pop(k)) for k in ('sparkno','sprpriority','p2facing','p1stateno',
                  'p2stateno','guard.dist','fall','fall.recover','numhits','id')}
        require(mode == 'miss' and power == [0,0] and fields['p2facing'] == 1 and
                fields['p1stateno'] == 1501 and fields['p2stateno'] == 1502 and
                fields['sparkno'] == -1 and fields['guard.dist'] == fields['numhits'] ==
                fields['fall.recover'] == 0 and fields['fall'] == 1, 'unlinked target handoff')
        return dict(fields, attr='s,st', hitflag='m', animtype='hard', priority=int(priority),
                    priorityType=mode, getpower=power)
    if kind == 'playsnd':
        pair = _pair(args.pop('value'), sound=True)
        sounds.add(tuple(pair))
        return dict(sound=pair, channel=-1, volume=int(args.pop('volume','0')))
    if kind == 'nothitby':
        require(args.pop('value') == 'SCA', 'unsupported throw immunity')
        return dict(value='SCA', time=1)
    if kind == 'width':
        edge = _pair(args.pop('edge'))
        require(0 < edge[0] < 160 and edge[1] == 0, 'unproved front width')
        return dict(edge=edge)
    if kind == 'targetbind':
        return dict(pos=_pair(args.pop('pos')), time=1)
    if kind == 'targetlifeadd':
        return dict(value=expr(args.pop('value')))
    if kind == 'explod':
        require(args.pop('postype').lower() == 'p1' and args.pop('ownpal') == '1',
                'unproved throw effect anchor')
        return dict(anim=int(args.pop('anim')), postype='p1', pos=_pair(args.pop('pos')),
                    sprpriority=int(args.pop('sprpriority')), ownpal=True)
    if kind == 'envcolor':
        value = [int(s) for s in args.pop('value').split(',')]
        require(len(value) == 3 and args.pop('under') == '-1', 'unproved environment color')
        return dict(value=value, time=int(args.pop('time')), under=True)
    if kind == 'envshake':
        return dict(time=int(args.pop('time')), ampl=int(args.pop('ampl')), freq=60)
    keys = {'velset': (('x',), ('y',)), 'posset': (('y',),), 'turn': ((),),
            'attackdist': (('value',),), 'changeanim2': (('value',),), 'ctrlset': (('value',),),
            'changestate': (('value',), ('value','ctrl')), 'targetstate': (('value',),)}
    require(tuple(args) in keys.get(kind, ()), 'unsupported throw operation')
    return {k:int(args.pop(k)) for k in list(args)}


def _controller(row, sounds):
    guards, terms, args = [], [], {}
    for k,v in row['entries']:
        if k == 'triggerall':
            require(not terms, 'late throw prerequisite')
            guards.append(expr(v))
        elif k == 'trigger1':
            terms.append(expr(v))
        else:
            require(k not in args, 'duplicate throw parameter')
            args[k] = v
    kind = row['type']
    require(terms and args.pop('type').lower() == kind, 'unverified throw trigger')
    effect = _effect(kind, args, sounds)
    require(not args, 'unlinked throw parameter')
    return dict(kind=kind, line=row['line'], all=guards, group=terms, effect=effect)


def _body(ir, prov, n, sounds):
    s = select(ir, prov, n)
    header = dict(s['entries'])
    own = n != 1502
    require(len(header) == len(s['entries']) and header['type'] == 'S' and
            header['movetype'] == ('A' if own else 'H') and header['physics'] == ('S' if own else 'N')
            and header.get('velset', '0,0') == '0,0' and header.get('ctrl','0') == '0' and
            (int(header['anim']) == n if own else 'anim' not in header) and
            set(header) <= {'type','movetype','physics','velset','poweradd','anim','sprpriority','ctrl'},
            'unsupported throw StateDef')
    expected = {
        1500: ['velset','velset','attackdist','nothitby','hitdef','ctrlset','changestate'],
        1501: ['nothitby','posset','width','targetbind'] + ['playsnd']*4 +
              ['targetlifeadd','envcolor','envshake','explod','targetstate','ctrlset','changestate'],
        1502: ['turn','posset','changeanim2','changeanim2','changestate']}
    rows = [_controller(c,sounds) for c in s['controllers']]
    lines = [s['line']] + [c['line'] for c in rows]
    require([c['kind'] for c in rows] == expected[n] and lines == sorted(set(lines)) and
            all(c['file'] == s['file'] for c in s['controllers']) and
            not any(i['file'] == s['file'] and s['line'] <= i['line'] <= lines[-1]+4
                    for i in ir['parseIssues']), 'unproved throw order or owner')
    return dict(state=n, line=s['line'], owner=ir['sourceFiles'][s['file']], header=header, controllers=rows)


def _air(ir, sprites, action, *, borrowed=False):
    # ChangeAnim2 borrows the attacker's AIR but displays receiver sprites.
    a, = [a for a in ir['actions'] if a['action'] == action]
    times = [f['time'] for f in a['frames']]
    images = [[f['group'],f['image']] for f in a['frames']]
    require(a['loop_start'] is None and times and not a['collisions'] and
            all(0 < n <= 600 for n in times[:-1]) and
            (times[-1] == -1 if action == 1503 else 0 < times[-1] <= 600) and
            all(not f['flip'] and f['x'] == f['y'] == 0 for f in a['frames']) and
            all(sprites[tuple(i)] == 1 for i in images), 'unproved throw animation or sprite')
    return dict(action=action, durations=times, sprites=images, airOwner='owned',
                spriteOwner='peer' if borrowed else 'owned')


def _constants(ir, prov):
    def fields(title):
        row, = [s for s in ir['otherSections']
                if s['file'] == prov['dependencies']['cns'] and s['title'] == title]
        return dict(row['entries'])
    data, size = fields('data'), fields('size')
    require(data['attack'] == data['defence'] == '100', 'unsupported throw defence')
    return dict(front=int(size['ground.front']), distance=int(size['attack.dist']),
                power=int(data.get('power','3000')), attack=int(data['attack']), defence=int(data['defence']))


def compile_throw(archives: Path, engine: Path) -> dict:
    archives, engine = Path(archives), Path(engine).resolve()
    for key,digest in ENGINE.items():
        path = engine/key
        require(path.resolve().is_relative_to(engine) and path.is_file()
                and sha256(path.read_bytes()).hexdigest() == digest, 'unverified throw engine '+key)
    path, ir, prov, sprites = _owner(archives, engine, True)
    peer, other, provenance, victim = _owner(archives, engine, False)
    command = _command(ir)
    sounds = set()
    bodies = [_body(ir, prov, n, sounds) for n in (1500,1501,1502)]
    release = select(ir, prov, 1406)
    require([c['effect']['value'] for c in bodies[1]['controllers'] if c['kind'] == 'targetstate']
            == [release['number']] == [bodies[2]['controllers'][-1]['effect']['value']] and
            all(row['controllers'][-1]['effect'] == dict(value=0,ctrl=1) for row in bodies[:2]),
            'unlinked receiver or owner transfer')
    tracks = [dict(_track(ir,sprites,1500),airOwner='owned',spriteOwner='owned'),
              _air(ir,sprites,1501), _air(ir,sprites,1502),
              _air(ir,victim,1503,borrowed=True), _air(ir,victim,1504,borrowed=True),
              dict(_track(other,victim,0),airOwner='peer',spriteOwner='peer')]
    return dict(scope='ground-root-throw-v1',engine=ENGINE,command=command,bodies=bodies,
                owned=identity(path,prov,sounds),peer=identity(peer,provenance,set()),
                attacker=_constants(ir,prov),receiver=_constants(other,provenance),animations=tracks,
                release=dict(state=release['number'],line=release['line'],owner=ir['sourceFiles'][release['file']]),
                dependencyClosed=False,finalLinked=False)


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    for key in ('archives','engine','out'):
        parser.add_argument('--'+key, type=Path, required=True)
    args = parser.parse_args()
    require(not args.out.resolve().is_relative_to(ROOT), 'private output required')
    wire = encode(compile_throw(args.archives,args.engine))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open('xb') as stream:
        stream.write(wire)
    print('throw',sha256(wire).hexdigest())
