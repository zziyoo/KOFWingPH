"""Source-owned standing guard extension for the bound-entry package."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys,re
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q290'))
from entry import canonical,check_engine,load,state,section,need,compile_entry,split_values,collision_boxes
PROVED={20:'b24d99218c0ab87326b4b73c5a34db705335562525425a6dac3a47917ddcc622',
120:'74310167695be6c7bf9e96a69741ffdbb757a0b51927c5cdfee1e8d5258828f7',
130:'8fd69f96e0f56d6406328928ae267567f2bc2bcc6bf44a255d58c7f0f989032a',
150:'8df23108f085cfde4f10a9ec39bd0b226676c61d9c9d45cc86f06477c9bc5dfd',
151:'43648d0de89bc98c7d20e23c33582ec76b31bb08f0da8db4334d5575cc040af7',
140:'68f724a2467e9b1fe923bceb7e355e709bc1cc45801c3cff1fc761a4f5f7c452'}

def compile_guard(issuer,receiver,engine):
    entry=compile_entry(issuer,receiver)
    rows={n:state(receiver,n) for n in PROVED}
    proof={n:sha256(canonical([r['entries'],[(c['type'],c['entries']) for c in r['controllers']]])).hexdigest() for n,r in rows.items()}
    need(proof==PROVED,'unproved guard receiver controller order')
    masks=[c for r in receiver.states[-2] for c in r['controllers'] if c['type']=='nothitby' and ('trigger1','StateNo = [130,154]') in c['entries']]
    need(len(masks)==1 and masks[0]['entries']==[('type','NotHitBy'),('trigger1','StateNo = [130,154]'),('time','1'),('value',',AT'),('ignorehitpause','1')],'unproved guard-state throw immunity')
    src=(engine/'src/char.go').read_text();bc=(engine/'src/bytecode.go').read_text()
    need('ifierrset(&hd.guard_hittime, hd.ground_slidetime)' in src and 'ifnanset(&hd.guard_velocity[0], hd.ground_velocity[0])' in src and 'if Abs(c.vel[0]) < 1/originLs' in src and 'AT_AT  = AT_NT | AT_ST | AT_HT' in bc,'unproved native defaults')
    def hit(n):return next(dict(c['entries']) for c in state(issuer,n)['controllers'] if c['type']=='hitdef')
    h=hit(1405);last=hit(1410)
    need(h['guardflag']=='MA' and last['attr']=='S, ST' and 'guard.velocity' not in h and 'guard.hittime' not in h,'unproved guard HitDef/defaults')
    tracks={}
    for n in (21,125,135,155,145):
        a,=receiver.actions[n];times=[f['time'] for f in a['frames']]
        need(all(t>0 for t in times[:-1]) and times[-1]!=0 and not any(f['flip'] for f in a['frames']),'unproved guard AIR')
        tracks[str(n)]=dict(times=times,loop=a['loop_start'],hurt=collision_boxes(a,2),strike=collision_boxes(a,1))
    need(tracks['135']['times']==tracks['155']['times']==[-1],'unproved guard hold AIR')
    return dict(schema='source-bound-guard-v1',entry=sha256(canonical(entry)).hexdigest(),issuer=issuer.archive,receiver=receiver.archive,
        sources={str(n):v for n,v in proof.items()},tracks=tracks,guardDistance=int(section(issuer,'size')['attack.dist']),
        backVelocity=float(section(receiver,'velocity')['walk.back']),guardVelocity=float(h['ground.velocity']),
        stopThreshold=1,guardTime=int(h['ground.slidetime']),guardDamage=int(split_values(h['damage'])[1]),
        throwBlockRange=[130,154],throwMask=(1<<7)|(1<<10)|(1<<13),captureAttribute='ST',captureMask=1<<10,
        gapMin=40,gapMax=130,scope='initial centered gap 40-130; hold back throughout; standing guard only; return both controls; root multipliers')

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for k in ('issuer','receiver','engine','out'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();check_engine(a.engine);need(not a.out.resolve().is_relative_to(ROOT),'private output required')
    wire=canonical(compile_guard(load(a.issuer,a.engine),load(a.receiver,a.engine),a.engine))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
