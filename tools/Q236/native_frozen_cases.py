"""Project the ten remaining frozen attacker ticks per authentic first contact.
Native prior/end records are comparison evidence only, not bank/seed inputs.
"""
import gzip,hashlib,json,sys
from pathlib import Path

def h(b): return hashlib.sha256(b).hexdigest()
def wire(x): return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def one(root,run,route,manifest,contact):
    p=root/run/(route+'.log.gz')
    assert h(p.read_bytes())==manifest[p.name]['raw'][int(run[-1])-1]
    start=contact+2; stop=contact+11
    latest={}; ends={}; cases={}; order={}
    stage=('pre-3','post-3','pre-2','post-2','pre-1','post-1','body','postBody','action','end')
    fields=('state','prev','time','anim','animTime','typeText','moveText','ctrl','face','xyvvBits','life','power','rng','frozen','hitPause','contact','hit','blocked')
    with gzip.open(p,'rt') as f:
      for l in f:
        if not l.startswith('Q182 '):continue
        x=json.loads(l[5:]);t=x['tick'];s=x.get('seat');ev=x['event']
        if t>stop:break
        if s not in (0,1):continue
        rootrow=x.get('owner')==s and x.get('id')==56+s and 'xyvvBits' in x
        if start<=t<=stop:
          if ev=='pre-3' and rootrow:
            own=ends[s];peer=latest[1-s]
            assert own['tick']==t-1 and peer['tick']==t and not x['pause']
            z=dict(seat=s,pre={k:x[k] for k in fields},prior={k:own[k] for k in ('var','fvarBits','rng','targetIds','hitX','hitY','shake','hitTime','pendingDamage','attackerId','guarded','life','power')},peer={k:peer[k] for k in fields},sites3=[],sites2=[],sites1=[],draws=[],stages={})
            cases[t,s]=z;order.setdefault(t,[]).append(s)
          if (t,s) in cases and ev=='controller' and x.get('minus') in (-3,-2,-1): cases[t,s]['sites'+str(-x['minus'])].append(x['site'])
          if (t,s) in cases and ev=='random' and x.get('minus') in (-3,-2,-1):
            assert x['actor']==56+s
            cases[t,s]['draws'].append([x['minus'],x['before'],x['after']])
          if (t,s) in cases and rootrow and ev in stage:
            z=cases[t,s];snap={k:x[k] for k in fields}
            if ev in ('pre-1','body','postBody','end'):snap.update(var=x['var'],fvarBits=x['fvarBits'])
            if ev=='pre-1':snap['names']=sorted({bytes.fromhex(c[0]).decode('latin1') for c in x['commands']})
            if ev=='end':snap.update(shake=x['shake'],hitTime=x['hitTime'],pendingDamage=x['pendingDamage'],hitX=x['hitX'],targetIds=x['targetIds'])
            z['stages'][ev]=snap
        if rootrow and ev in (*stage,'prepared'):
          latest[s]=x
          if ev=='end':ends[s]=x
    attacker=int(route[0]);other=1-attacker
    assert len(cases)==20 and len(order)==10
    out=[]
    for t in range(start,stop+1):
      assert order[t]==[attacker,other]
      a,b=cases[t,attacker],cases[t,other]
      assert all(set(z['stages'])==set(stage) for z in (a,b))
      assert a['pre']['frozen'] and a['pre']['hitPause']==stop-t+1
      assert not b['pre']['frozen'] and b['pre']['moveText']=='H'
      assert a['pre']['moveText']=='A' and len(a['draws'])==0 and len(b['draws'])==3
      assert a['prior']['targetIds']==[57-attacker] and not b['prior']['targetIds']
      assert a['prior']['pendingDamage']==b['prior']['pendingDamage']==0
      out.append(dict(tick=t,roots=[a,b]))
    return dict(route=route,contact=contact,ticks=out)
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
    assert sum(len(x['draws']) for c in a for t in c['ticks'] for x in t['roots'])==720
    return wire(dict(format=1,rounds=2,nativeManifest=h(raw),cases=a))
if __name__=='__main__':
    root,entry,out=map(Path,sys.argv[1:]);p=run(root,entry)
    assert not out.exists();out.write_bytes(p);out.chmod(0o600);print(h(p),len(p))
