"""Private differential of actual contact multiplier, guard, target ledger
and next-tick payment. Native expected outcomes never drive the C# contact model."""
import sys,json,hashlib,collections
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q188'))
from native_body_cases import ROUTES,observations,demand
PARENT='2a8db25523aee4b7ee8008b3ebe0e7aee92f2ddae67f97511ee12b5fbb6528d1'
GEOMETRY='9572c93f6d7b0d6a5936dce6763b059eaad9b8bd7f25b5c03b9a5b60a637e0f5'
EXTRA={'contactMulBits','contactBase','contactPowerMax','contactAutoGuard','contactUnguardable','contactNoKO','contactNoGuardKO','contactGlobalNoKO','contactKill','contactGuardKill','contactRawDamage','contactRawChip','contactTargets','contactHitDefTargets','contactHitDefBuffer','contactLocalScaleBits'}
def equal_prior(a,b):
    x,y=a.splitlines(),b.splitlines();demand(len(x)==len(y),'observation count drift')
    for u,v in zip(x,y):
        if not u.startswith(b'Q182 '):demand(u==v,'native birth changed');continue
        p,q=json.loads(u[5:]),json.loads(v[5:])
        extras=EXTRA if p['event']in('preCollision','postCollision')else set()
        demand(q.keys()-p.keys()==extras and p=={k:w for k,w in q.items()if k not in extras},'previous native field changed')
def life(a,b):return [a['life'],a['power'],b['life'],b['power']]
def ledger(a):return sorted(set((a['contactHitDefTargets']or[])+(a['contactHitDefBuffer']or[])))
def main():
    prior,proof,geo,out=map(Path,sys.argv[1:]);data=geo.read_bytes();demand(hashlib.sha256(data).hexdigest()==GEOMETRY,'foreign geometry projection')
    demand(not out.exists()and not out.resolve().is_relative_to(Path(__file__).resolve().parents[2]),'private fresh output')
    d=json.loads(data);grouped=collections.defaultdict(list)
    for e in d['epochs']:grouped[e['entry']['route']].append(e)
    old=hashlib.sha256();new=hashlib.sha256();stats=collections.Counter()
    for route in ROUTES:
        for seat in (0,1):
            name=f'{seat}-{route}.log.gz'
            a,b=(observations(prior/run/name)for run in ('run1','run2'));x,y=(observations(proof/run/name)for run in ('run1','run2'))
            demand(a==b and x==y,'independent native stream mismatch')
            equal_prior(a,x);old.update(name.encode()+b'\n'+a);new.update(name.encode()+b'\n'+x)
            pre={};post={}
            for line in x.splitlines():
                if not line.startswith(b'Q182 '):continue
                j=json.loads(line[5:]);k=(j.get('seat'),j['tick'])
                if j['event']=='preCollision':pre[k]=j
                if j['event']=='postCollision':post[k]=j
            for e in grouped[name]:
                previous=None
                for f in e['frames']:
                    c=f['native'];g=f['geometry'];k=(c['seat'],c['tick']);a=pre[k];b=pre[(1-k[0],k[1])]
                    if g is None:demand(previous is None,'unpaid terminal');f['contact']=None;continue
                    ax,bx=post[k],post[(1-k[0],k[1])]
                    event=g['nativeResult'];payment=life(a,b)if previous else None
                    if payment is not None:stats['payments']+=1
                    if event:
                        demand(event in (1,2)and a['contactLocalScaleBits']==b['contactLocalScaleBits']==1065353216,'foreign contact scale/result')
                        demand(a['contact']==0 and not a['frozen'] and b['moveText']=='I'and b['typeText']in('S','C')and not b['gettingHit'],'unproved receiver contact')
                        demand(not b['contactAutoGuard'] and not a['contactUnguardable'] and a['contactKill'] and a['contactGuardKill'] and not b['contactNoKO'] and not b['contactNoGuardKO'] and not b['contactGlobalNoKO'],'foreign guard/kill context')
                        pending=dict(damage=bx['pendingDamage'],getPower=ax['getPower'],givePower=bx['givePower'],attackerPause=ax['hitPause'])
                        demand(ledger(ax)==[b['id']],'unobserved native target latch')
                        stats['hit'if event==1 else 'guard']+=1
                    else:pending=None
                    f['contact']=dict(tick=k[1],attackerId=a['id'],receiverId=b['id'],attackerLife=a['life'],attackerPower=a['power'],receiverLife=b['life'],receiverPower=b['power'],
                        attackerMax=a['contactPowerMax'],receiverMax=b['contactPowerMax'],frozen=a['frozen'],targetType=b['typeText'],targetMove=b['moveText'],targetGuard=b['guard'],targetGettingHit=b['gettingHit'],targetGuarded=b['guarded'],
                        autoGuard=b['contactAutoGuard'],unguardable=a['contactUnguardable'],kill=a['contactKill'],guardKill=a['contactGuardKill'],mulBits=a['contactMulBits'],attackBase=a['contactBase'],defense=b['defense'],
                        attr=a['attr'],rawDamage=a['contactRawDamage'],rawChip=a['contactRawChip'],beforeLedger=ledger(a),afterLedger=ledger(ax),nativeResult=event,pending=pending,payment=payment)
                    stats['ticks']+=1;previous=pending
                demand(previous is None,'unpaid final epoch')
    demand(old.hexdigest()==PARENT and stats['ticks']==1016 and stats['hit']==12 and stats['guard']==12 and stats['payments']==24,'unproved source contact/payment matrix')
    d.update(parentGeometry=GEOMETRY,contactNativeDigest=new.hexdigest(),contactStats=dict(stats),contactRounds=2)
    packed=json.dumps(d,sort_keys=True,separators=(',',':')).encode()
    with out.open('xb')as f:f.write(packed)
    out.chmod(0o600);print(dict(stats),'native',new.hexdigest(),'projection',hashlib.sha256(packed).hexdigest())
if __name__=='__main__':main()
