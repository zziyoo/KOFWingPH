from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / 'tools' / n) for n in ('Q272', 'Q273')]
from corpus import load, check_engine, canonical
from mugen_importer.state200 import collision_boxes

def geometry(bank, engine, states):
    bank.check_snapshot()
    check_engine(engine)
    src=(engine/'src/char.go').read_text()
    if 'cs.weight = 100' not in src or 'cs.pushfactor = 1' not in src:
        raise ValueError('unproved push defaults')
    sections=[s for s in bank.ir['otherSections'] if s['title']=='size']
    if len(sections)!=1:raise ValueError('ambiguous size')
    size=dict(sections[0]['entries'])
    if size.get('xscale')!='1' or size.get('yscale')!='1' or any(k in size for k in ('weight','pushfactor','stand.sizebox','crouch.sizebox','air.sizebox','down.sizebox')):
        raise ValueError('unsupported size scale or override')
    height=int(size['height'])
    ground=[-int(size['ground.back']),-height,int(size['ground.front']),0]
    air=[-int(size['air.back']),-height,int(size['air.front']),0]
    entries=[]; tracks={}
    for n,action in states:
        [s]=bank.states[n]
        header=dict(s['entries'])
        if header['type'] not in ('S','C','A','L'):raise ValueError('unsupported type')
        if any(c['type'] in ('width','height','playerpush','posfreeze','clsntransform','clsnset') for c in s['controllers']):
            raise ValueError('unsupported push modifier')
        [a]=bank.actions[action]
        if any(f.get('flip') or f['x'] or f['y'] for f in a['frames']):raise ValueError('unsupported AIR transform')
        if bank.animation_ref(action,'issuer',bank,'receiver')['status']!='resolved':raise ValueError('unresolved AIR')
        tracks[action]=collision_boxes(a,2,normalize_edges=True,allow_degenerate=True)
        entries.append(dict(state=n,action=action,type=header['type'],size=air if header['type']=='A' else ground,
            durations=[f['time'] for f in a['frames']],
            motion=[dict(kind=c['type'],condition=c['condition'],expressions=c['expressions'])
                    for c in s['controllers'] if c['type'] in ('velmul','velset','veladd')]))
    return dict(schema='source-push-geometry-v1',archive=bank.archive,identity=bank.identity(),weight=100,factor=1,entries=entries,tracks=tracks)

if __name__=='__main__':
    p=ArgumentParser()
    for n in ('archive','engine','out'):p.add_argument('--'+n,type=Path,required=True)
    p.add_argument('--state-action',action='append',required=True)
    a=p.parse_args()
    if a.out.resolve().is_relative_to(ROOT):p.error('private output only')
    pairs=[tuple(map(int,s.split(':'))) for s in a.state_action]
    b=load(a.archive,a.engine); wire=canonical(geometry(b,a.engine,pairs))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
