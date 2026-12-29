"""Independent, observer-only prior native guard-distance facts."""
import sys,json,gzip,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
PIN='e99e772acba232d27f5cbe556d79e80ecca49369f317f5d51f584f55dbc73c2f'
def digest(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def project(root,cases):
    out=[]
    for q in cases:
        p=root/q['route']
        if not p.is_file():continue
        peer=1-q['seat'];wanted={v['tick'] for v in q['frames']};d={t:dict(bodies=[]) for t in wanted}
        for l in gzip.open(p,'rt',errors='replace'):
            if not l.startswith('Q182 '):continue
            r=json.loads(l[5:])
            if r.get('seat')!=peer or r.get('tick') not in wanted:continue
            kind=r['event']
            if kind not in ('command','body','preCollision','end') or kind=='body' and r['minus']!=0:continue
            facts=r['q212GuardFacts']
            if facts[1:8]!=[False,True,False,False,False,False,False] or facts[8]>0:raise ValueError('foreign native hardcoded control facts')
            row=d[r['tick']]
            if kind=='body':row['bodies'].append(facts[0])
            else:
                if kind in row:raise ValueError('duplicate native phase')
                row[kind]=facts[0]
        for t,ph in d.items():
            if set(ph)!={'command','bodies','preCollision','end'} or ph['preCollision'] is not False:raise ValueError('missing guard reset observation')
        out.append(dict(route=q['route'],frames=[dict(tick=t,**d[t]) for t in sorted(d)]))
    return out
if __name__=='__main__':
    a,b,src,out=map(Path,sys.argv[1:]);p=src.read_bytes()
    if digest(p)!=PIN:raise ValueError('unreviewed approach projection')
    cases=json.loads(p)['cases'];x=project(a,cases);y=project(b,cases)
    if len(x)!=12 or x!=y:raise ValueError('independent native guard-distance facts disagree')
    if out.exists() or out.resolve().is_relative_to(ROOT):raise ValueError('private output')
    v=wire(dict(format=1,rounds=2,approachPin=PIN,cases=x));out.write_bytes(v);out.chmod(0o600);print(digest(v),len(x),sum(len(q['frames']) for q in x))
