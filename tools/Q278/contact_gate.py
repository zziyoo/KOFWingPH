from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json,re,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools'/n) for n in ('Q272','Q273','Q275')]
from corpus import load,check_engine,canonical
from contact_binding import contact_binding
from mugen_importer.state200 import collision_boxes
from mugen_importer.contact_ownership_graph import finite_values

def need(ok,msg):
    if not ok:raise ValueError(msg)
def norm(s):return re.sub(r'\s+','',s.lower())
def gate(bank,engine,pair,origin,entry,receivers):
    bank.check_snapshot();check_engine(engine)
    p=json.loads(pair)
    b=contact_binding(bank,bank,origin,entry)
    need(p['issuer']==p['receiver']==bank.archive and p['contactSha256']==sha256(canonical(b)).hexdigest(),'unlinked physical contact')
    [st]=bank.states[origin];h=dict(st['entries'])
    [c]=[c for c in st['controllers'] if c['type']=='hitdef' and 'p2stateno' in dict(c['entries']) and finite_values(dict(c['entries'])['p2stateno'])==(entry,)]
    tr=[(k,norm(v)) for k,v in c['entries'] if k.startswith('trigger')]
    need(tr[:2]==[('triggerall','var(12)=0'),('triggerall','!movecontact&&!movereversed')] and len(tr)==4 and tr[3]==('trigger1','var(28):=1'),'unsupported contact trigger')
    m=re.fullmatch(r'animelemtime\((\d+)\)>=0&&animelemtime\((\d+)\)<0',tr[2][1]);need(m is not None,'unproved contact element window')
    start,end=map(int,m.groups())
    fields=dict(c['entries'])
    need(norm(fields['attr'])=='s,sa' and norm(fields['hitflag'])=='maf' and norm(fields['guardflag'])=='m','unsupported contact eligibility')
    z=re.fullmatch(r'(\d+)\+\(helper\(40000\),var\(0\)\),(\d+)',norm(fields['pausetime']));need(z is not None,'unsupported issuer pause dependency')
    def hx(k):
        m=re.fullmatch(r'(-?[0-9.]+)-ifelse\(var\(40\),[0-9.]+,0\),-?[0-9.]+-ifelse\(var\(40\),[0-9.]+,0\)',norm(fields[k]))
        need(m is not None,'unsupported source contact velocity branch')
        return float(m[1])
    hitx=hx('ground.velocity');need(hitx==hx('air.velocity'),'contact velocity branch mismatch')
    moves=[c for c in st['controllers'] if c['type']=='velset' and any(k=='x' and v=='9' for k,v in c['entries'])]
    need(len(moves)==1 and norm(dict(moves[0]['entries'])['trigger1'])=='animelem=5','unsupported prior velocity')
    av=int(h['anim']);[air]=bank.actions[av]
    need(air['loop_start'] is None and all(not f.get('flip') and f['x']==f['y']==0 and f['time']>0 for f in air['frames']),'unsupported hit AIR')
    arms=collision_boxes(air,1,normalize_edges=True,allow_degenerate=False)
    dur=[f['time'] for f in air['frames']]
    tracks=[]
    for state,anim in receivers:
        [r]=bank.states[state];[a]=bank.actions[anim]
        posture=dict(r['entries'])['type']
        need(posture in ('S','C','A') and bank.animation_ref(anim,'receiver',bank,'receiver')['status']=='resolved' and all(not f.get('flip') and f['x']==f['y']==0 for f in a['frames']),'unsupported receiver contact geometry')
        tracks.append(dict(state=state,animation=anim,posture={'S':1,'C':2,'A':4}[posture],hurt=collision_boxes(a,2,normalize_edges=True,allow_degenerate=False)))
    return dict(schema='source-borrow-contact-gate-v1',archive=bank.archive,pairSha256=sha256(pair).hexdigest(),contactSha256=sha256(canonical(b)).hexdigest(),origin=origin,entry=entry,hitId=int(fields['id']),attackAnimation=av,
        begin=sum(dur[:start-1]),end=sum(dur[:end-1]),durations=dur,attack=arms,receivers=tracks,peerPause=int(z[1]),receiverPause=int(z[2]),peerVX=float(dict(moves[0]['entries'])['x']),hitX=hitx)
if __name__=='__main__':
    p=ArgumentParser()
    for x in ('archive','engine','pair','out'):p.add_argument('--'+x,type=Path,required=True)
    for x in ('origin','entry'):p.add_argument('--'+x,type=int,required=True)
    p.add_argument('--receiver',action='append',required=True)
    a=p.parse_args();need(not a.out.resolve().is_relative_to(ROOT),'private output only')
    wire=canonical(gate(load(a.archive,a.engine),a.engine,a.pair.read_bytes(),a.origin,a.entry,[tuple(map(int,r.split(':'))) for r in a.receiver]))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
