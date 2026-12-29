"""Project actual pre--1 command/owned helper facts, not selected targets, and
authenticate both new native runs against both Q191 runs. Keep output private."""
import argparse,hashlib,json,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q188'))
from native_body_cases import ROUTES,observations,demand
PARENT='226711ee69b2223dd4531de43e22acea2cad2ce3a549b20505ecd675644227af'
EXTRA={'selectorRound','selectorVar2','selectorVar59','selectorHelper','selectorConfig','selectorPeerMove','var','fvarBits'}
def equal_prior(a,b):
    x,y=a.splitlines(),b.splitlines()
    demand(len(x)==len(y),'native observation count drift')
    for u,v in zip(x,y):
        if not u.startswith(b'Q182 '):demand(u==v,'native birth drift');continue
        old,new=json.loads(u[5:]),json.loads(v[5:])
        extras=EXTRA if old['event']=='pre-1' else set()
        demand(new.keys()-old.keys()==extras and old=={k:w for k,w in new.items()if k not in extras},'old observer fields changed')
def extract(route,raw):
    active={};envelopes=[];body={}
    for line in raw.splitlines():
        if not line.startswith(b'Q182 '):continue
        r=json.loads(line[5:]);seat=r.get('seat')
        if seat not in (0,1):continue
        k=(seat,r['tick']);e=r['event']
        if e=='pre-1':
            demand(seat not in active,'overlapping source -1');active[seat]=[r,[]]
        elif e=='post-1':
            demand(seat in active,'unpaired source -1 exit');first,controllers=active.pop(seat)
            demand(first['tick']==r['tick'],'source -1 crosses tick')
            envelopes.append((first,r,controllers))
        elif e=='controller' and r.get('minus')==-1:
            demand(seat in active,'unowned source -1 controller');active[seat][1].append(r)
        elif e=='body' and r['minus']==0:body.setdefault(k,[]).append(r)
    demand(not active,'unclosed source -1')
    out=[];excluded=0
    for r,after,controllers in sorted(envelopes,key=lambda x:x[0]['seq']):
        k=(r['seat'],r['tick'])
        if not (r['state']==11 and r['typeText']=='C' and r['ctrl'] and r['selectorRound']==2 and r['selectorVar59'] in (-1,0) and not r['frozen']):continue
        selected=[x for x in controllers if x['kind']=='main.changeState']
        # Prefix ownership is externally evidenced. Other state transitions do
        # not silently become no-op crouch results.
        scoped=[x for x in selected if 74<=x['site']<=77]
        if selected and not scoped:
            excluded+=1;continue
        demand(len(selected)==len(scoped)<=1,'ambiguous selector transfer')
        demand(not any(x['site']<74 for x in controllers),'earlier source controller requires its own prefix execution')
        expected=None
        if scoped:
            x=scoped[0];demand(x['state']==11,'selector started outside posture')
            dst=after['state'];demand(dst in (400,410,430,440),'foreign selector destination')
            immediate=[b for b in body.get(k,[]) if b['state']==dst and b['time']==0 and b['seq']>after['seq']]
            demand(len(immediate)==1 and immediate[0]['anim']==dst and immediate[0]['air']==0 and immediate[0]['moveText']=='A' and not immediate[0]['ctrl'],'nonmatching source entry')
            demand(immediate[0]['rng']==after['rng']==r['rng'],'unexpected RNG across selector header')
            b=immediate[0]
            demand(r['var']==b['var'] and r['fvarBits']==b['fvarBits'],'root bank changed between selector and body')
            demand(r['selectorConfig']==[0] and r['selectorPeerMove'] in ('I','H'),'foreign body helper/peer')
            demand(r['face']==b['face'] and b['contact']==b['hit']==b['blocked']==b['reversed']==0,'entry reset drift')
            expected=dict(site=x['site'],state=dst,bodySeq=immediate[0]['seq'],bodySeed=immediate[0]['rng'],bodyAnimTime=immediate[0]['animTime'])
        else:
            demand(after['state']==11,'unobserved -1 transfer')
        rawcommands=[bytes.fromhex(x[0]).decode('utf-8',errors='strict') for x in r['commands']if x[1]>0]
        out.append(dict(route=route,seat=k[0],tick=k[1],seq=r['seq'],state=r['state'],type=r['typeText'],control=r['ctrl'],roundState=r['selectorRound'],var59=r['selectorVar59'],var2=r['selectorVar2'],hitpause=r['frozen'],prefixAccepted=True,commands=rawcommands,helperBank=r['selectorHelper'],seed=r['rng'],facing=int(r['face']),config=r['selectorConfig'],peerMove=r['selectorPeerMove'],vars=r['var'] if expected else None,fvarBits=r['fvarBits'] if expected else None,expected=expected))
    return out,excluded
def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('prior',type=Path);p.add_argument('current',type=Path);p.add_argument('out',type=Path);a=p.parse_args()
    demand(not a.out.exists() and not a.out.resolve().is_relative_to(Path(__file__).resolve().parents[2]),'private fresh output required')
    prior=hashlib.sha256();new=hashlib.sha256();out=[];excluded=0
    names={f'{seat}-{route}.log.gz'for seat in (0,1)for route in ROUTES}
    for proof in (a.prior,a.current):
        for run in ('run1','run2'):demand({x.name for x in (proof/run).glob('*.log.gz')}==names,'missing or extra routes')
    for route in ROUTES:
        for seat in (0,1):
            name=f'{seat}-{route}.log.gz'
            u,v=(observations(a.prior/run/name)for run in ('run1','run2'));x,y=(observations(a.current/run/name)for run in ('run1','run2'))
            demand(u==v and x==y,'native duplicate mismatch '+name)
            prior.update(name.encode()+b'\n'+u);new.update(name.encode()+b'\n'+x)
            # Both independent streams already match byte-for-byte. A single
            # deterministic parse therefore authenticates both without replaying
            # the identical JSON decoding twice.
            equal_prior(u,x)
            cases,skipped=extract(name,x)
            out.extend(cases);excluded+=skipped
    demand(prior.hexdigest()==PARENT,'unverified historical observation')
    demand(sum(c['expected']is not None for c in out)==32,'missing authentic selector entries')
    data=json.dumps(dict(parentDigest=PARENT,nativeDigest=new.hexdigest(),rounds=2,excludedTransfers=excluded,cases=out),sort_keys=True,separators=(',',':')).encode()
    with a.out.open('xb')as f:f.write(data)
    a.out.chmod(0o600);print('native selector cases',len(out),'entries',sum(c['expected']is not None for c in out),'excluded',excluded,'native digest',new.hexdigest(),'projection',hashlib.sha256(data).hexdigest())
if __name__=='__main__':main()
