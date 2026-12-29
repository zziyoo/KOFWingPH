"""Project the first due contact tick from two pinned native observations.
This is an oracle, not a source of future bank values for the interpreter.
"""
import gzip,hashlib,json,sys
from pathlib import Path

def h(b): return hashlib.sha256(b).hexdigest()
def wire(x): return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def one(root,run,route,manifest,contact):
    p=root/run/(route+'.log.gz')
    assert h(p.read_bytes())==manifest[p.name]['raw'][int(run[-1])-1]
    due=contact+1
    latest={}; ends={}; cases={}; order=[]
    stage=('pre-3','post-3','pre-2','post-2','pre-1','post-1','body','postBody','action','end')
    fields=('state','prev','time','anim','animTime','typeText','moveText','ctrl','face','xyvvBits','life','power','rng','frozen','hitPause','contact','hit','blocked')
    with gzip.open(p,'rt') as f:
        for l in f:
            if not l.startswith('Q182 '):continue
            x=json.loads(l[5:]);t=x['tick'];s=x.get('seat');ev=x['event']
            if t>due:break
            if s not in (0,1):continue
            rootrow=x.get('owner')==s and x.get('id')==56+s and 'xyvvBits' in x
            if t==due:
                if ev=='pre-3' and rootrow:
                    own=ends[s];peer=latest[1-s]
                    assert own['tick']==contact and peer['tick']==due
                    assert not x['pause'] and x['id']==56+s
                    z=dict(seat=s,pre={k:x[k] for k in fields},prior={k:own[k] for k in ('var','fvarBits','rng','targetIds','hitX','hitY','pendingDamage','attackerId','guarded')},peer={k:peer[k] for k in fields},sites3=[],sites2=[],sites1=[],draws=[],stages={})
                    cases[s]=z;order.append(s)
                if s in cases and ev=='controller' and x.get('minus') in (-3,-2,-1):
                    cases[s]['sites'+str(-x['minus'])].append(x['site'])
                if s in cases and ev=='random' and x.get('minus') in (-3,-2,-1):
                    assert x['actor']==56+s
                    cases[s]['draws'].append([x['minus'],x['before'],x['after']])
                if s in cases and rootrow and ev in stage:
                    z=cases[s];snap={k:x[k] for k in fields}
                    if ev in ('pre-1','body','postBody','end'):
                        snap.update(var=x['var'],fvarBits=x['fvarBits'])
                    if ev=='pre-1':
                        snap['names']=sorted({bytes.fromhex(c[0]).decode('latin1') for c in x['commands']})
                    z['stages'][ev]=snap
            if rootrow and ev in (*stage,'prepared'):
                latest[s]=x
                if ev=='end':ends[s]=x
    assert order==[int(route[0]),1-int(route[0])] and all(set(x['stages'])==set(stage) for x in cases.values()), (route,order,{s:sorted(c['stages']) for s,c in cases.items()})
    attacker=int(route[0]);a=cases[attacker];b=cases[1-attacker]
    assert a['pre']['frozen'] and a['pre']['hitPause']==11 and not b['pre']['frozen'] and b['pre']['hitPause']==0
    assert a['pre']['moveText']=='A' and b['pre']['moveText']=='H' and b['pre']['time']==0
    assert len(a['draws'])==0 and len(b['draws'])==3
    assert a['prior']['targetIds']==[57-attacker] and not b['prior']['targetIds']
    return dict(route=route,contact=contact,due=due,roots=[cases[s] for s in order])
def run(root,entry):
    raw=(root/'manifest.json').read_bytes();manifest=json.loads(raw)
    assert h(entry.read_bytes())=='c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f'
    routes={}
    for e in json.loads(entry.read_bytes())['epochs']:
        r=e['entry']['route'].replace('.log.gz','')
        hits=[f for f in e['frames'] if f['contact'] and f['contact']['pending'] is not None]
        if hits:
            assert len(hits)==1
            routes[r]=hits[0]['native']['tick']
    assert len(routes)==24
    a=[one(root,'run1',r,manifest,t) for r,t in routes.items()]
    b=[one(root,'run2',r,manifest,t) for r,t in routes.items()]
    assert a==b
    assert sum(len(x['draws']) for c in a for x in c['roots'])==72
    return wire(dict(format=1,rounds=2,nativeManifest=h(raw),cases=a))
if __name__=='__main__':
    root,entry,out=map(Path,sys.argv[1:]);p=run(root,entry)
    assert not out.exists();out.write_bytes(p);out.chmod(0o600);print(h(p),len(p))
