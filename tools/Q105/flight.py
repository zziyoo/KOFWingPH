"""Compile a borrowed aerial release, host pause contract and receiver-owned AIR."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/Q80'))
from jump import ENGINE, PACKS, archive_inputs, bits, build_ir, encode, expr, read_sff, require
from mixed_opening import PEER, select


def controller(c):
    fields, guards, group = {}, [], []
    for k, v in c['entries']:
        if k == 'triggerall':
            require(not group, 'late global trigger')
            guards.append(expr(v))
        elif k == 'trigger1':
            group.append(expr(v))
        else:
            require(k not in fields, 'repeated release parameter')
            fields[k] = v
    kind = fields.pop('type').lower()
    keys = {'velset': {'x', 'y'}, 'veladd': {'y'}, 'nothitby': {'value'}, 'changeanim': {'value'},
            'pause': {'time'}, 'envshake': {'time', 'freq', 'ampl'}, 'selfstate': {'value'}}
    require(kind == c['type'] and group and set(fields) == keys[kind], 'unverified release controller')
    if kind == 'nothitby':
        require(fields['value'].upper() == 'SCA', 'unverified immunity')
    elif kind in ('velset', 'veladd'):
        fields = {k: bits(v.strip(), c, k) for k, v in fields.items()}
    else:
        fields = {k: int(v) for k, v in fields.items()}
    return dict(line=c['line'], kind=kind, all=guards, group=group, effect=fields)


def compile_flight(archives, engine):
    for name, digest in ENGINE.items():
        require(sha256((engine/name).read_bytes()).hexdigest() == digest, 'unverified engine '+name)

    def load(digest):
        path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == digest]
        src, air, missing, prov = archive_inputs(path, ikemen_root=engine if digest == PEER else None)
        require(not missing and prov['zipSha256'] == digest, 'missing source')
        return build_ir(src, air), prov, src

    own = PACKS['CloneZero2000']
    ir, prov, _ = load(own)
    row = select(ir, prov, 1406)
    header = dict(row['entries'])
    require(len(row['entries']) == 3 and header == dict(type='A', movetype='H', physics='N'), 'release body')
    sites = [controller(c) for c in row['controllers']]
    require([s['kind'] for s in sites] == ['velset', 'nothitby']+['changeanim']*4+
            ['pause', 'veladd', 'envshake', 'selfstate'], 'release order')
    require(sites[-1]['effect']['value'] == 5100 and sites[6]['effect']['time'] > 0, 'transfer or pause')
    helper, = [c for s in ir['states'] if s['number'] == -2 for c in s['controllers']
               if c['type'] == 'helper' and dict(c['entries']).get('stateno') == '8000']
    h = dict(helper['entries'])
    require(h['id'] == '8000' and h['keyctrl'] == '0' and int(h['pausemovetime']) > 0,
            'unverified meter allowance')
    exclusions = []
    for s in ir['states']:
        if s['number'] != -2:
            continue
        for c in s['controllers']:
            if c['type'] != 'nothitby' or not any('5120' in v for _, v in c['entries']):
                continue
            group = [expr(v) for k, v in c['entries'] if k == 'trigger1']
            fields = {k: v for k, v in c['entries'] if k != 'trigger1'}
            require(len(c['entries']) == 5 and len(group) == 2 and
                    set(fields) == {'type', 'time', 'value'}, 'unsupported wake-up exclusion')
            exclusions.append(dict(line=c['line'], groups=[group], mask=fields['value'].replace(' ', ''),
                                   time=int(fields['time'])))
    require([e['mask'] for e in exclusions] == ['SCA', ',AT'], 'unverified exclusion order')
    size, = [dict(s['entries']) for s in ir['otherSections']
             if s['file'] == prov['dependencies']['cns'] and s['title'] == 'size']
    target, target_prov, src = load(PEER)
    images = Counter((s.group, s.image) for s in read_sff(src.sprite_source[1]))
    tracks = []
    for n in (5030, 5050, 5052, 5062):
        a, = [r for r in target['actions'] if r['action'] == n]
        require(all(images[(f['group'], f['image'])] == 1 for f in a['frames']), 'unresolved receiver AIR')
        tracks.append(dict(action=n, loop=a['loop_start'], durations=[f['time'] for f in a['frames']]))
    return dict(scope='borrowed-flight-v1', engine=ENGINE, archive=own, target=PEER,
                receiverAir=target_prov['memberSha256'][target_prov['dependencies']['anim']],
                owner=ir['sourceFiles'][row['file']], line=row['line'], header=header,
                guardDistance=int(size['attack.dist']), helperSite=helper['line'], helperAllowance=int(h['pausemovetime']),
                sites=sites, exclusions=exclusions, tracks=tracks, dependencyClosed=False, finalLinked=False)


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    for key in ('engine', 'archives', 'out'):
        parser.add_argument('--'+key, type=Path, required=True)
    args = parser.parse_args()
    require(not args.out.resolve().is_relative_to(ROOT), 'private output required')
    wire = encode(compile_flight(args.archives, args.engine))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open('xb') as stream:
        stream.write(wire)
    print('flight', sha256(wire).hexdigest())
