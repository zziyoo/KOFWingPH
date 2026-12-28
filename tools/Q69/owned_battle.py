"""Compile a first-round owned entry, horizontal return and single-button normal.
Private output stays outside the working tree. No sprite, audio or trace is exported.
"""
from pathlib import Path, PurePosixPath
from hashlib import sha256
from zipfile import ZipFile
import argparse
import re
import struct
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q66'))
from owned_root import (PACKS, archive_inputs, build_ir, compile_owned, compile_root, encode,
                        parse_expression, q65_bytes, read_sections, require)
from mugen_importer.combat import decode
from owned_switch import compile_switch
from owned_normal import compile_normal
from owned_receiver import compile_receiver
from owned_guard import compile_guard


def resources(path, prov):
    with ZipFile(path) as source:
        sections = read_sections(decode(source.read(prov['definition'])))
        info, = [dict(s.entries) for s in sections if s.title == 'info']
        files, = [dict(s.entries) for s in sections if s.title == 'files']
        def dependency(key):
            target = PurePosixPath(prov['definition']).parent / files[key].strip('"').replace('\\', '/')
            require(not target.is_absolute() and '..' not in target.parts, 'unproved owned resource')
            item, = [i for i in source.infolist() if i.filename.lower() == str(target).lower()]
            return source.read(item)
        snd = dependency('sound')
        require(snd[:12] == b'ElecbyteSnd\0', 'invalid owned sound bank')
        count, cursor = struct.unpack_from('<II', snd, 16)
        found = set()
        require(0 < count <= 10000, 'unproved owned sound count')
        for _ in range(count):
            offset, length, group, sample = struct.unpack_from('<IIii', snd, cursor)
            require(0 < length <= len(snd)-cursor-16 and (group, sample) not in found and
                    snd[cursor+16:cursor+20] == b'RIFF', 'unproved owned sound')
            found.add((group, sample))
            cursor = offset
        needed = [(0, 0), (2, 0), (3, 0), (4, 0), (5, 0), (6, 0)]
        require(all(i in found for i in needed), 'missing owned cue')
        return dict(name=info['name'].strip('"'), author=info['author'].strip('"'),
                    soundSha256=sha256(snd).hexdigest(), spriteSha256=sha256(dependency('sprite')).hexdigest(),
                    airSha256=sha256(dependency('anim')).hexdigest(), sounds=needed)


def entry_site(row, switch):
    guards, groups, fields = [], {}, {}
    for key, value in row['entries']:
        if key == 'triggerall':
            require(not groups, 'late opening guard')
            guards.append(parse_expression(value).document())
        elif re.fullmatch(r'trigger[1-9][0-9]*', key):
            groups.setdefault(int(key[7:]), []).append(parse_expression(value).document())
        else:
            require(key not in fields, 'duplicate opening field')
            fields[key] = value
    kind = row['type']
    require(groups and list(groups) == list(range(1, len(groups)+1)) and
            fields.pop('type').lower() == kind, 'opening order')
    if kind == 'helper':
        require(row['line'] == switch['birth']['line'], 'foreign switch birth')
        effect = switch['birth']['effect']
    elif kind == 'varrangeset':
        require(fields in ({'value': '0'}, {'fvalue': '0'}), 'unproved opening reset')
        effect = dict(bank='int' if 'value' in fields else 'float')
    elif kind == 'changestate':
        require(set(fields) == {'value'} and fields['value'].isdigit(), 'unproved intro transfer')
        effect = dict(target=int(fields['value']))
    elif kind == 'assertspecial':
        require(fields == dict(flag='Intro', flag2='NoBarDisplay'), 'unproved intro flags')
        effect = dict(intro=True, hideBar=True)
    else:
        require(kind == 'playsnd' and fields == {'value': 'S0,0'}, 'unproved opening cue')
        effect = dict(group=0, sample=0)
    return dict(line=row['line'], kind=kind, all=guards, groups=list(groups.values()),
                effect=effect, ignoreHitPause=False, persistent=int(fields.get('persistent', 1)))


def select_positive(ir, dependencies, number):
    # compiler.go:7499 and 8737-8757. All st/stN members precede cmd,
    # then stcommon. Never order tied source files using the ZIP directory.
    sources = ir['sourceInfo']['stateCompilerMembers']
    ranks = {member: 0 if re.fullmatch('st[0-9]*', key) else 1 if key == 'cmd' else 2
             for key, member in dependencies.items() if key in ('cmd','stcommon') or re.fullmatch('st[0-9]*', key)}
    require(number >= 0 and sorted(sources) == sorted(ranks), 'unknown compiler members')
    matches = [s for s in ir['states'] if s['number'] == number]
    require(matches and all(s['file'] in ranks for s in matches), 'unknown positive body')
    matches.sort(key=lambda s: ranks[s['file']])
    require(len(matches) == 1 or ranks[matches[0]['file']] < ranks[matches[1]['file']],
            'ambiguous positive owner tier')
    return matches[0], [ir['sourceFiles'][s['file']] for s in matches[1:]]


def compile_battle(ir, prov, engine, root, identity):
    switch = compile_switch(ir)
    bodies = []
    for n in (5900, 190):
        state, shadowed = select_positive(ir, prov['dependencies'], n)
        header = dict(state['entries'])
        expected = dict(type='S') if n == 5900 else dict(type='S', ctrl='0', anim='190', velset='0,0')
        require(state['file'] in ir['sourceInfo']['stateCompilerMembers'] and len(header) == len(state['entries'])
                and header == expected, 'unproved first round owner')
        sites = [entry_site(c, switch) for c in state['controllers']]
        require([c['kind'] for c in sites] == (['helper','varrangeset','varrangeset','changestate'] if n == 5900
                else ['assertspecial','playsnd','changestate','changestate','changestate','changestate']),
                'unproved first round body')
        bodies.append(dict(state=n, header=header, owner=ir['sourceFiles'][state['file']],
                           shadowed=shadowed, controllers=sites))
    air = []
    for action in (190, 7000, 7100):
        row, = [a for a in ir['actions'] if a['action'] == action]
        ticks = [f['time'] for f in row['frames']]
        require(not row['collisions'] and row['loop_start'] is None and ticks and min(ticks)>0, 'opening/spark AIR')
        air.append(dict(action=action, durations=ticks))
    data, = [dict(s['entries']) for s in ir['otherSections'] if s['title'] == 'data' and
             s['file'] == ir['sourceInfo']['characterCnsMember']]
    require(data['defence'] == data['attack'] == '100', 'unproved damage scaling')
    linked = []
    for state in ir['states']:
        if state['number'] not in (-2, -1):
            continue
        for c in state['controllers']:
            fields = {k:v for k,v in c['entries'] if not k.startswith('trigger') and k not in ('type','ignorehitpause')}
            if state['number'] == -1 and c['type'] == 'changestate' and fields.get('value') == '200':
                require(fields == {'value':'200'}, 'unsupported normal transfer')
                effect = dict(target=int(fields['value']))
            elif state['number'] == -2 and c['type'] == 'nothitby' and fields.get('value') == ',AT':
                if fields.get('time') != '1':
                    continue
                require(fields == dict(value=',AT',time='1'), 'unproved guard immunity')
                effect = dict(mask='AT',time=int(fields['time']))
            elif state['number'] == -2 and c['type'] == 'playsnd' and fields.get('value','').startswith('S3,IfElse'):
                require(fields == dict(value='S3,IfElse(GetHitVar(animtype)< 2,0,1)', channel='31', lowpriority='1'),
                        'unproved receiver sound')
                effect = dict(group=3, sample=parse_expression(fields['value'][3:]).document(),
                              channel=int(fields['channel']), lowPriority=True)
            else:
                continue
            linked.append(dict(state=state['number'], line=c['line'], kind=c['type'], effect=effect))
    require(len(linked)==3 and {r['kind'] for r in linked} == {'changestate','playsnd','nothitby'}, 'missing normal routes')
    guard = compile_guard(ir, prov, engine)
    reaction = compile_receiver(ir, prov, engine)
    require(sha256(encode(guard)).hexdigest() == '42a07325530faa9d029947b1f38644427e4b67a5e53d785a4453cb86ce9f5338',
            'unreviewed guard controller, AIR or constant')
    require(sha256(encode(reaction)).hexdigest() == '054e1a722d914464cfd6dff37c5a8c2212f4726c3688e69132a1126ed2a79355',
            'unreviewed ground reaction')
    return dict(scope='first-round-owned-normal-v1', rootSha256=sha256(encode(root)).hexdigest(),
                archiveSha256=prov['zipSha256'], definitionSha256=prov['definitionSha256'],
                resources=identity, bodies=bodies, actions=air, links=linked, switch=switch,
                normal=compile_normal(ir), guard=guard, receiver=reaction,
                dependencyClosed=False, finalLinked=False)


def generate(archives, engine, output):
    require(not output.resolve().is_relative_to(ROOT) and not output.exists(), 'new private output required')
    path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == PACKS['CloneZero2000']]
    sources, air, missing, prov = archive_inputs(path)
    require(not missing, 'unresolved DEF dependencies')
    motion = compile_owned(sources, air, prov, engine)
    ir = build_ir(sources, air)
    root = compile_root(ir, motion)
    battle = compile_battle(ir, prov, engine, root, resources(path, prov))
    values = dict(motion=q65_bytes('CloneZero2000', motion), root=encode(root), battle=encode(battle))
    output.mkdir(parents=True)
    for key, data in values.items():
        (output/(key+'.json')).write_bytes(data)
        print(key, sha256(data).hexdigest())


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    for arg in ('archives','engine','out'):
        p.add_argument('--'+arg, type=Path, required=True)
    args = p.parse_args()
    generate(args.archives,args.engine,args.out)
