"""Exact paired native observations after receiver shake handoff through attacker return.
Includes nested positive receiver body entries and draws, but never supplies a
future bank or random seed to the computation.
"""
import gzip,hashlib,json,sys
from pathlib import Path

def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def one(root,run,route,manifest,contact,shake,last,tail):
    p=root/run/(route+'.log.gz');assert h(p.read_bytes())==manifest[p.name]['raw'][int(run[-1])-1]
    start=last+1;stop=tail;latest={};ends={};cases={};order={}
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
            z=dict(seat=s,pre={k:x[k] for k in fields},prior={k:own[k] for k in ('var','fvarBits','rng','targetIds','hitX','hitY','shake','hitTime','pendingDamage','attackerId','guarded','life','power')},peer={k:peer[k] for k in fields},sites3=[],sites2=[],sites1=[],draws=[],bodyDraws=[],bodies=[],stages={})
            cases[t,s]=z;order.setdefault(t,[]).append(s)
          if (t,s) in cases and ev=='controller' and x.get('minus') in (-3,-2,-1):cases[t,s]['sites'+str(-x['minus'])].append(x['site'])
          if (t,s) in cases and ev=='random':
            assert x['actor']==56+s and x['minus'] in (-3,-2,-1,0)
            cases[t,s]['draws' if x['minus']<0 else 'bodyDraws'].append([x['minus'],x['before'],x['after']])
          if (t,s) in cases and rootrow and ev in stage:
            z=cases[t,s];snap={k:x[k] for k in fields}
            if ev in ('pre-1','body','postBody','end'):snap.update(var=x['var'],fvarBits=x['fvarBits'])
            if ev=='pre-1':snap['names']=sorted({bytes.fromhex(c[0]).decode('latin1') for c in x['commands']})
            if ev=='end':snap.update(shake=x['shake'],hitTime=x['hitTime'],pendingDamage=x['pendingDamage'],hitX=x['hitX'],targetIds=x['targetIds'])
            if ev=='body':
              z['bodies'].append(snap)
              z['stages'].setdefault(ev,snap)
            else:z['stages'][ev]=snap
        if rootrow and ev in (*stage,'prepared'):
          latest[s]=x
          if ev=='end':ends[s]=x
    a=int(route[0]);b=1-a;out=[]
    for t in range(start,stop+1):
      assert sorted(order[t])==[0,1],(route,t,order[t])
      first,second=cases[t,a],cases[t,b]
      assert all(set(z['stages'])==set(stage) for z in (first,second))
      assert all(not z['pre']['frozen'] and z['pre']['hitPause']==0 for z in (first,second))
      assert first['pre']['state']==11 and first['pre']['moveText']=='I'
      assert first['prior']['pendingDamage']==second['prior']['pendingDamage']==0
      assert len(first['draws'])==len(second['draws'])==3
      out.append(dict(tick=t,roots=[cases[t,s] for s in order[t]]))
    return dict(route=route,contact=contact,shake=shake,ticks=out)
def run(root,entry,chain_paths):
    raw=(root/'manifest.json').read_bytes();manifest=json.loads(raw)
    assert h(entry.read_bytes())=='c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f'
    routes={}
    for e in json.loads(entry.read_bytes())['epochs']:
      r=e['entry']['route'].replace('.log.gz','')
      hits=[f for f in e['frames'] if f['contact'] and f['contact']['pending'] is not None]
      if hits:
        assert len(hits)==1
        f=hits[0];routes[r]=(f['native']['tick'],f['receiver']['initial']['shake'],e['frames'][-1]['native']['tick'])
    assert len(routes)==24
    tails={}
    for chain in chain_paths:
        for c in json.loads(chain.read_bytes())['cases']:
            r=c['route'].replace('.log.gz','')
            tails.setdefault(r,set()).update(x['tick'] for x in c['frames'])
    routes={r:(t,shake,last,max(tails[r])) for r,(t,shake,last) in routes.items() if max(tails[r])>last}
    assert len(routes)==14
    assert all(set(range(last+1,tail+1))<=tails[r] for r,(t,shake,last,tail) in routes.items())
    a=[one(root,'run1',r,manifest,t,shake,last,tail) for r,(t,shake,last,tail) in routes.items()]
    b=[one(root,'run2',r,manifest,t,shake,last,tail) for r,(t,shake,last,tail) in routes.items()];assert a==b
    assert sum(len(c['ticks']) for c in a)==242
    assert sum(len(x['draws']) for c in a for t in c['ticks'] for x in t['roots'])==1452
    print('positive draw count',sum(len(x['bodyDraws']) for c in a for t in c['ticks'] for x in t['roots']))
    return wire(dict(format=1,rounds=2,nativeManifest=h(raw),cases=a))
if __name__=='__main__':
    root,entry,out,*chain_paths=map(Path,sys.argv[1:]);p=run(root,entry,chain_paths)
    assert not out.exists();out.write_bytes(p);out.chmod(0o600);print(h(p),len(p))
