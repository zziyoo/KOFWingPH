"""Private compile of a controlled horizontal root and its own display child."""
import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/Q64'))
from owned_motion import PACKS, archive_inputs, build_ir, compile_owned, parse_expression, q65_bytes, require
from owned_display import compile_display
from mugen_importer.state200 import read_sections


def encode(value):
    return json.dumps(value, ensure_ascii=False, separators=(',', ':')).encode()


def command_domain(ir):
    # No digital button or vertical input is ever present. Prove every
    # remaining possible command, including the two unconsumed single edges.
    commands = []
    for row in ir['commands']:
        d = dict(row['entries'])
        require(row['file'] == ir['sourceInfo']['commandMember'] and len(d) == len(row['entries'])
                and set(d) <= {'name', 'command', 'time', 'buffer.time'}, 'unproved command source')
        name = d['name'].strip('"')
        parts = [p.strip() for p in d['command'].split(',')]
        require(all(re.fullmatch(r'[/~$]*[FBUD]{1,2}|[/~$]*[abcxyzs](?:\+[abcxyzs])*', p)
                    for p in parts), 'unproved command token')
        if any('~' not in p and re.search('[abcxyzs]', p) for p in parts):
            role = 'button'
        elif any('~' not in p and re.search('[UD]', p) for p in parts):
            role = 'vertical'
        elif len(parts) >= 18 and len(set(parts)) == 1 and parts[0] in ('F', 'B') and d['time'] == '0':
            role = 'repeated-ai'
        else:
            role, window = {('/$F',): ('holdfwd', 1), ('/$B',): ('holdback', 1),
                            ('F',): ('fwd', 1), ('B',): ('back', 1),
                            ('F', 'F'): ('FF', 10), ('B', 'B'): ('BB', 10)}.get(tuple(parts), (None, None))
            require(role == name and d.get('time') == str(window) and d.get('buffer.time', '1') == '1',
                    'unproved horizontal command')
        commands.append(dict(name=name, line=row['line'], role=role, time=d.get('time')))
    kinds = Counter(c['role'] for c in commands)
    require(all(kinds[r] == 1 for r in ('holdfwd', 'holdback', 'FF', 'BB', 'fwd', 'back')), 'command coverage')
    return commands


def effect(kind, args, child):
    if kind == 'null':
        return {}
    if kind in ('varset', 'varadd') and len(args) == 1:
        key, value = next(iter(args.items()))
        m = re.fullmatch(r'(f?var)\(([0-9]{1,2})\)', key)
        if m:
            return dict(bank=m[1], slot=int(m[2]), expression=parse_expression(value).document())
    if kind == 'defencemulset' and set(args) == {'value'}:
        return dict(expression=parse_expression(args['value']).document())
    if kind == 'assertspecial' and set(args) == {'flag'}:
        return dict(flag=args['flag'].lower())
    if kind == 'stopsnd' and set(args) == {'channel'}:
        return dict(channel=int(args['channel']))
    if kind == 'helper' and args.get('stateno') == str(child):
        require(set(args) == {'id', 'name', 'sprpriority', 'pos', 'postype', 'stateno', 'helpertype',
                              'pausemovetime', 'supermovetime', 'keyctrl', 'ownpal'}
                and args['id'] == str(child) and args['keyctrl'] == '0' and args['ownpal'] == '1'
                and args['helpertype'].lower() == 'normal' and args['postype'].lower() == 'p1'
                and args['pos'] == '0,0', 'unproved passive child')
        return dict(id=child, state=child, keyCtrl=False, ownPal=True, position=[0, 0],
                    priority=int(args['sprpriority']), pause=int(args['pausemovetime']),
                    superPause=int(args['supermovetime']))
    # Every guard is still evaluated. Reaching a missing effect aborts the step.
    return None


def compile_root(ir, motion):
    info = ir['sourceInfo']
    require(not ir['parseIssues'] and not info.get('coordinateScopeError') and
            not any(k in info for k in ('localcoord', 'mugenversion', 'ikemenversion')),
            'unproved legacy root scope')
    states = [s for s in ir['states'] if s['number'] < 0]
    require(sorted(s['number'] for s in states) == [-3, -2, -1] and
            all(not s['entries'] and s['file'] in info['stateCompilerMembers'] for s in states),
            'ambiguous global order')
    require(motion['ownerSha256'] == ir['sourceFiles'][motion['ownerFile']], 'foreign common owner')
    display = compile_display(ir)
    rows = []
    for state in sorted(states, key=lambda s: s['number']):
        sites = []
        for c in state['controllers']:
            guards, groups, params = [], {}, {}
            for key, value in c['entries']:
                if key == 'triggerall':
                    require(not groups, 'late triggerall')
                    guards.append(parse_expression(value).document())
                elif key.startswith('trigger'):
                    require(re.fullmatch(r'trigger[1-9][0-9]*', key), 'unknown trigger field')
                    groups.setdefault(int(key[7:]), []).append(parse_expression(value).document())
                else:
                    require(key not in params, 'duplicate global field')
                    params[key] = value
            require(groups and sorted(groups) == list(range(1, len(groups)+1)), 'global trigger groups')
            kind = params.pop('type').lower()
            pause = params.pop('ignorehitpause', '0')
            require(kind == c['type'] and pause in ('0', '1') and params.pop('persistent', '1') == '1',
                    'unproved global controller')
            sites.append(dict(line=c['line'], kind=kind, all=guards, groups=[groups[i] for i in sorted(groups)],
                              ignoreHitPause=pause == '1', persistent=1, effect=effect(kind, params, display['state'])))
        rows.append(dict(state=state['number'], line=state['line'], owner=ir['sourceFiles'][state['file']],
                         controllers=sites))
    require(sum(c['kind'] == 'helper' and c['effect'] is not None for r in rows for c in r['controllers']) == 1,
            'ambiguous passive helper')
    cns = info['characterCnsMember']

    def scalar(table, field):
        parts = [s for s in ir['otherSections'] if s['file'] == cns and s['title'] == table]
        require(len(parts) == 1, 'missing carrier')
        values = [v for k, v in parts[0]['entries'] if k == field]
        require(len(values) == 1 and re.fullmatch('[0-9]{1,5}', values[0]), 'carrier scalar')
        return int(values[0])

    carrier = dict(life=scalar('data', 'life'), power=scalar('data', 'power'),
                   front=scalar('size', 'ground.front'), back=scalar('size', 'ground.back'))
    require(scalar('size', 'xscale') == scalar('size', 'yscale') == 1 and carrier['power'] == 3000,
            'unproved size or power')
    return dict(scope='human-owned-horizontal-v1', archiveSha256=motion['archiveSha256'],
                definitionSha256=motion['definitionSha256'], motionSha256=sha256(encode(motion)).hexdigest(),
                commandSha256=ir['sourceFiles'][info['commandMember']], commands=command_domain(ir),
                carrier=carrier, states=rows, display=display, dependencyClosed=False, finalLinked=False)


def generate(archives, engine, out):
    require(not out.resolve().is_relative_to(ROOT), 'use a new private output directory outside the repo')
    source, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == PACKS['CloneZero2000']]
    sources, air, missing, provenance = archive_inputs(source)
    require(not missing, 'missing explicit inputs')
    cmd = sources[sources.source_info['commandMember']]
    require(not any(s.title in ('defaults', 'remap') for s in read_sections(cmd)), 'unproved CMD overrides')
    motion = compile_owned(sources, air, provenance, engine)
    q65_bytes("CloneZero2000", motion)
    program = compile_root(build_ir(sources, air), motion)
    out.mkdir(exist_ok=False, parents=True)
    for name, product in [('motion', motion), ('root', program)]:
        data = encode(product)
        (out / (name + '.json')).write_bytes(data)
        print(name, sha256(data).hexdigest())
    print('globals', [len(r['controllers']) for r in program['states']],
          'commands', len(program['commands']), 'display', len(program['display']['controllers']))


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    for key in ('archives', 'engine', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    args = parser.parse_args()
    generate(args.archives, args.engine, args.out)
