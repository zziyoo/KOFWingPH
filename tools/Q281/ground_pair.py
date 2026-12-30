"""Private source product for a standing receiver, first grounded contact and shared push."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import re,sys
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools'/n) for n in ('Q272','Q273','Q275','Q280')]
from corpus import load,check_engine,canonical
from mugen_importer.state200 import collision_boxes
from product import product as chain_product

def need(ok,msg):
    if not ok:raise ValueError(msg)
def normalized(s):
    return re.sub(r'\s+','',s.lower())
def build(bank,engine,archive):
    bank.check_snapshot();check_engine(engine)
    native=(engine/'src/char.go').read_bytes().replace(b'\r\n',b'\n')
    need(sha256(native).hexdigest()=='57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed','native push provenance')
    # The receiver uses its own common file, not the public ZSS implementation.
    states={}
    for n in (0,5000,5001):
        [s]=bank.states[n]
        states[n]=dict(header=dict(s['entries']),controllers=[dict(c['entries']) for c in s['controllers']])
        need(all(c['semantics']=={'persistent':'1','ignorehitpause':'0'} for c in s['controllers']),'unsupported receiver clock')
    digest=sha256(canonical(states)).hexdigest()
    need(digest=='a012aea82e9179b94aca184f1f07fa03c2c7613ba685e8625256324ebc14c683','unproved receiver controller inventory: '+digest)
    [sz]=[dict(s['entries']) for s in bank.ir['otherSections'] if s['title']=='size']
    [mv]=[dict(s['entries']) for s in bank.ir['otherSections'] if s['title']=='movement']
    need(sz['xscale']==sz['yscale']=='1' and not any(k in sz for k in ('weight','pushfactor','stand.sizebox','crouch.sizebox','air.sizebox','down.sizebox')),'unsupported push constants')
    [h]=[dict(c['entries']) for c in bank.states[1550][0]['controllers'] if c['type']=='hitdef' and dict(c['entries']).get('attr')]
    need(h['id']=='30' and h['ground.type']=='High' and h['animtype']=='Hard' and normalized(h['ground.velocity'])=='-10.5-ifelse(var(40),0.5,0)' and 'fall' not in h and h['ground.cornerpush.veloff']=='0','unsupported ground contact')
    need(normalized(h['pausetime'])=='11+(helper(40000),var(0)),13','unsupported shake')
    tracks=[]
    for n in (0,5002,5007,1550,1551,1552):
        [a]=bank.actions[n];times=[f['time'] for f in a['frames']]
        need(a['loop_start'] is None and all(not f.get('flip') for f in a['frames']) and all(t>0 for t in times[:-1]) and (times[-1]>0 or n==5007 and times[-1]==-1),'unsupported receiver AIR')
        tracks.append(dict(action=n,durations=times,hurt=collision_boxes(a,2,normalize_edges=True,allow_degenerate=True),attack=collision_boxes(a,1,normalize_edges=True,allow_degenerate=True) if n in (1550,1551) else [[] for _ in times]))
    chain=chain_product(bank,engine,[1550,1551,1552],5620)
    return dict(schema='source-grounded-followup-pair-v1',archive=bank.archive,chainSha256=sha256(canonical(chain)).hexdigest(),
        firstWindow=chain["states"][0]["hit"]["window"],secondWindow=chain["states"][1]["hit"]["window"],receiverControllers=digest,native=sha256(native).hexdigest(),size=[-int(sz['ground.back']),-int(sz['height']),int(sz['ground.front']),0],
        friction=float(mv['stand.friction']),velocity=-10.5,shake=13,slide=int(h['ground.slidetime']),hitTime=int(h['ground.hittime'])+1,tracks=tracks)
if __name__=='__main__':
    p=ArgumentParser()
    for key in ('archive','engine','out'):p.add_argument('--'+key,type=Path,required=True)
    a=p.parse_args();need(not a.out.resolve().is_relative_to(ROOT),'private output only')
    raw=canonical(build(load(a.archive,a.engine),a.engine,a.archive))
    with a.out.open('xb') as f:f.write(raw)
    print(sha256(raw).hexdigest())
