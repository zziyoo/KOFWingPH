"""Project a verified SelfState handoff and the living receiver's private recovery states."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/Q86'))
from owned_ko import (ENGINE, PACKS, PEER, _body, _constants, _expr, _site, _track, archive_inputs,
                      bits, build_ir, encode, identity, read_sff, require, select, select_positive)


def _release(path, engine):
    # The peer's throw program owns these two controllers. Bind the exact interface
    # where its SelfState relinquishes authority to the receiver's state library.
    src, text, missing, prov = archive_inputs(path, ikemen_root=engine)
    require(not missing and prov['zipSha256'] == PEER, 'unverified throw owner')
    ir = build_ir(src, text)
    # The first standing acquisition has no fall-specific overrides. The
    # engine's unset fall.xvelocity preserves horizontal motion, fall.yvelocity
    # comes from the default HitDef, and fall damage/shake are both zero.
    acquire, = [c for c in select(ir, prov, 1010)['controllers'] if c['type'] == 'hitdef'
                and dict(c['entries']).get('p1stateno') == '1012']
    require(dict(acquire['entries']).get('p2stateno') == '1013'
            and not any(k.startswith(('fall', 'down.', 'ground.fall')) for k, _ in acquire['entries'])
            and not any(c['type'] in ('hitfallset', 'modifyhitdef', 'gethitvarset')
                        for n in (1012, 1013, 1014) for c in select(ir, prov, n)['controllers']),
            'unverified acquired fall parameters')
    row = select(ir, prov, 1014)
    header = dict(row['entries'])
    require(len(row['entries']) == 4 and header == dict(type='S', movetype='H', physics='N', velset='-5,0'),
            'unknown release header')
    change, transfer = row['controllers']
    for c, kind in ((change, 'changeanim2'), (transfer, 'selfstate')):
        entries = dict(c['entries'])
        require(c['file'] == row['file'] and len(c['entries']) == len(entries) == 3 and
                c['type'] == entries['type'].lower() == kind and entries['trigger1'].replace(' ', '').lower() == 'time=0'
                and set(entries) == {'type', 'trigger1', 'value'}, 'unproved release controller')
    action, target = (int(dict(c['entries'])['value']) for c in (change, transfer))
    require(row['line'] < change['line'] < transfer['line'] and action == 1014 and target == 5100,
            'unexpected recovery entry')
    return dict(archive=PEER, owner=ir['sourceFiles'][row['file']], previous=row['number'],
                site=transfer['line'], state=target, animation=action,
                velocity=[bits(v, row, 'velset') for v in header['velset'].split(',')])


def _rise_site(row, sounds):
    kind = row['type']
    if kind not in ('nothitby', 'hitfallset', 'changestate'):
        return _site(row, sounds)
    fields = dict(row['entries'])
    require(len(fields) == len(row['entries']) and fields.pop('type').lower() == kind, 'invalid rise site')
    trigger = _expr(fields.pop('trigger1'))
    if kind == 'nothitby':
        # Legacy value/value2 write distinct slots, numbered 0 and 1 in Ikemen.
        # compiler_functions.go:73-87, bytecode.go:20-61 and hitBy.runSub.
        time = _expr(fields.pop('time'))
        (key, value), = fields.items()
        attr = value.replace(' ', '').upper()
        require(key in ('value', 'value2') and attr in ('SCA', ',NT,ST,HT'), 'unknown rise exclusion')
        mask = 1 | 2 | 4 if attr == 'SCA' else (1 << 7) | (1 << 10) | (1 << 13)
        effect = dict(slot=int(key == 'value2'), mask=mask, time=time)
    else:
        require(fields == ({'value': '1'} if kind == 'hitfallset' else {'value': '0', 'ctrl': '1'}),
                'unproved standing control handoff')
        effect = {k: _expr(v) for k, v in fields.items()}
    return dict(kind=kind, line=row['line'], all=[], groups=[[trigger]], persistent=1,
                ignoreHitPause=False, effect=effect)


def _rise(ir, prov, sounds):
    row, shadows = select_positive(ir, prov['dependencies'], 5120)
    member = prov['dependencies']['stcommon']
    header = dict(row['entries'])
    lines = [row['line']] + [s['line'] for s in row['controllers']]
    require(not shadows and row['file'] == member and all(s['file'] == member for s in row['controllers'])
            and len(row['entries']) == 3 and header == dict(type='L', movetype='I', physics='N') and
            lines == sorted(set(lines)), 'unproved rise body')
    return dict(state=row['number'], line=row['line'], owner=ir['sourceFiles'][member], header=header,
                controllers=[_rise_site(c, sounds) for c in row['controllers']])


def compile_recovery(archives: Path, engine: Path) -> dict:
    engine = engine.resolve()
    for name, pin in ENGINE.items():
        member = engine / name
        require(member.resolve().is_relative_to(engine) and sha256(member.read_bytes()).hexdigest() == pin,
                'unverified recovery engine ' + name)
    paths = [(sha256(p.read_bytes()).hexdigest(), p) for p in archives.glob('*.zip')]
    peer, = [p for digest, p in paths if digest == PEER]
    path, = [p for digest, p in paths if digest == PACKS['CloneZero2000']]
    release = _release(peer, engine)
    src, text, missing, prov = archive_inputs(path)
    require(not missing and src.sprite_source and prov['zipSha256'] == PACKS['CloneZero2000'],
            'missing recovery source')
    ir = build_ir(src, text)
    require(not ir['parseIssues'], 'recovery parse failure')
    cns = prov['dependencies']['cns']
    base = _constants(engine, ir, cns)
    data, = [s for s in ir['otherSections'] if s['file'] == cns and s['title'] == 'data']
    delay = int(dict(data['entries'])['liedown.time'])
    require(10 < delay <= 600 and release['velocity'][1] == 0 and base['inheritFallX'] and base['fallY'] != 0,
            'unverified recovery delay or bounce')
    constants = {name: base[name] for name in ('fallY', 'inheritFallX', 'fallDefenceUp', 'volume')}
    constants['lieDownTime'] = delay
    sounds = set()
    bodies = [_body(ir, prov, n, sounds) for n in (5100, 5101, 5110)] + [_rise(ir, prov, sounds)]
    neutral, _ = select_positive(ir, prov['dependencies'], 0)
    resources = identity(path, prov, sounds)
    require(resources['spriteSha256'] == sha256(src.sprite_source[1]).hexdigest() and
            sounds == {(7, 6)}, 'unlinked recovery sound or sprite bank')
    keys = Counter((s.group, s.image) for s in read_sff(src.sprite_source[1]))
    tracks = [_track(ir, keys, n) for n in (5100, 5160, 5170, 5110, 5120, 7300, 7301)]
    return dict(scope='living-selfstate-recovery-v1', engine=ENGINE, resources=resources,
                cnsSha256=ir['sourceFiles'][cns], release=release, constants=constants,
                program=dict(bodies=bodies, neutralOwner=ir['sourceFiles'][neutral['file']]),
                animations=tracks, dependencyClosed=False, finalLinked=False)


def generate(archives, engine, out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(), 'fresh private output required')
    wire = encode(compile_recovery(archives, engine))
    out.parent.mkdir(exist_ok=True, parents=True)
    with out.open('xb') as f:
        f.write(wire)
    print('recovery', sha256(wire).hexdigest())


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    for key in ('archives', 'engine', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    args = parser.parse_args()
    generate(args.archives, args.engine, args.out)
