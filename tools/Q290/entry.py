"""Compile the physical neutral command and both contact windows from DEF-bound sources."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import re,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q288'))
from capture_schedule import canonical,check_engine,load,state,section,need,compile_capture
from mugen_importer.state200 import collision_boxes
from mugen_importer.ground_body_product import split_values

PROVED={1400:'9d70cc7bf6efea52cface795cb0e4afa69879b7386026b975e08cfb02e58e348',
1405:'483dcfbe8d23010d6d68ba37af1da9b7f7cda0610bb44f3e017e39f61964a984',
1410:'fc450ba03cd3706b448a00446c2ae621bb6569b455ca80bb53b6fc5459ece667',
5000:'9c9c1f3c6f86a51ab1138ca7942b5272f704f032ac67f31b11aee89ecd5b4039',
5001:'81c0e81c75699cf3b16eed1799183919ac01c722b2916d0e901c0a7bb12530b9'}

def compile_entry(issuer,receiver):
    cap=compile_capture(issuer,receiver,1410,1415,1420)
    rows={n:state(issuer if n<5000 else receiver,n) for n in PROVED}
    proof={n:sha256(canonical([r['entries'],[(c['type'],c['entries']) for c in r['controllers']]])).hexdigest() for n,r in rows.items()}
    need(proof==PROVED,'unproved entry or ground-hit controller sequence')
    member=issuer.ir['sourceInfo']['commandMember']
    dispatch=[c for r in issuer.states[-1] if r['file']==member for c in r['controllers']
        if c['type']=='changestate' and dict(c['entries']).get('value')=='1400']
    need(len(dispatch)==1,'ambiguous entry dispatch')
    ds=dispatch[0]['entries']
    all_=[v for k,v in ds if k=='triggerall'];group=[v for k,v in ds if k=='trigger1']
    need(len(all_)==2 and all_[0]=='!var(59)' and group==['statetype != A','ctrl'],'unproved neutral dispatch')
    cmd=re.fullmatch(r'command = ("[^"]+")',all_[1]);need(cmd,'unproved command binding')
    commands=[dict(c['entries']) for c in issuer.ir['commands'] if c['file']==member and dict(c['entries']).get('name')==cmd[1]]
    need(len(commands)==1 and commands[0].get('command')=='~D, B, a','unsupported command shape')
    defaults=[dict(s['entries']) for s in issuer.ir['otherSections'] if s['file']==member and s['title']=='defaults']
    need(len(defaults)==1,'ambiguous command defaults')
    window=int(commands[0].get('time',defaults[0]['command.time']))
    buffer=int(commands[0].get('buffer.time',defaults[0]['command.buffer.time']))
    need(1<=window<=60 and buffer==1,'unproved bounded command window')
    def controllers(n,kind):return [dict(c['entries']) for c in rows[n]['controllers'] if c['type']==kind]
    def track(bank,n):
        a,=bank.actions[n];times=[f['time'] for f in a['frames']]
        need(all(t>0 for t in times[:-1]) and times[-1]!=0 and not any(f['flip'] for f in a['frames']),'unsupported entry AIR')
        return dict(times=times,loop=a['loop_start'],hurt=collision_boxes(a,2),strike=collision_boxes(a,1))
    tracks={str(n):track(issuer if n in (1400,1405,1410) else receiver,n) for n in (1400,1405,1410,0,5012,5017)}
    crouch={str(n):track(issuer,n)['times'] for n in (10,11,12)}
    need(crouch['11']==[-1] and all(t>0 for n in ('10','12') for t in crouch[n]),'unsupported common crouch AIR')
    hit,=controllers(1405,'hitdef');capture,=controllers(1410,'hitdef')
    need(hit['guardflag']=='MA' and hit['ground.type']=='Low' and hit['animtype']=='Hard' and capture['p1stateno']=='1415' and capture['p2stateno']=='1420','unproved entry contacts')
    size=[]
    for bank in (issuer,receiver):
        s=section(bank,'size');need(s['xscale']==s['yscale']=='1','unsupported entry size')
        size.append([-int(s['ground.back']),-int(s['height']),int(s['ground.front']),0])
    return dict(schema='source-bound-entry-v1',issuer=issuer.archive,receiver=receiver.archive,capture=sha256(canonical(cap)).hexdigest(),
        sources={str(n):s for n,s in proof.items()},command=['release-down','back','press-a'],commandWindow=window,
        tracks=tracks,commonCrouch=crouch,size=size,friction=[float(section(b,'movement')['stand.friction']) for b in (issuer,receiver)],
        approach=float(controllers(1400,'velset')[0]['x']),distance=int(re.search(r'< (\d+)',next(v for k,v in controllers(1400,'changestate')[0].items() if k=='trigger1' and 'p2bodydist' in v))[1]),
        advance=float(controllers(1405,'velset')[0]['x']),firstOffsets=[int(r['x']) for r in controllers(1405,'posadd')],
        captureOffsets=[int(r['x']) for r in controllers(1410,'posadd')],
        damage=int(split_values(hit['damage'])[0]),pauses=list(map(int,split_values(hit['pausetime']))),
        hitVelocity=float(hit['ground.velocity']),attack=int(section(issuer,'data')['attack']),defense=int(section(receiver,'data')['defence']),
        scope='fresh neutral, grounded unguarded receiver, fixed stage, no extra inputs or cancel branches')

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for k in ('issuer','receiver','engine','out'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();check_engine(a.engine);need(not a.out.resolve().is_relative_to(ROOT),'private product required')
    wire=canonical(compile_entry(load(a.issuer,a.engine),load(a.receiver,a.engine)))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
