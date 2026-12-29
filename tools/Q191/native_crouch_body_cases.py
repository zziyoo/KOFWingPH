"""Create a private Q191 body-input / expectation matrix from verified Q182.
Native mode, banks, clock, contact, and peer move type are boundary inputs;
this is not a collision, payment, or complete host test.
"""
import argparse,hashlib,json,os,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q188'))
from native_body_cases import DIGEST,ROUTES,demand,observations
STATES=(400,410,430,440)


def extract(name,raw):
    stack={0:[],1:[]};latest={};active={0:(None,set()),1:(None,set())};out=[]
    for line in raw.splitlines():
        if not line.startswith(b'Q182 '):continue
        r=json.loads(line[5:]);seat=r.get('seat');event=r['event']
        if seat not in stack:continue
        s=stack[seat]
        if 'moveText'in r:latest[seat]=r['moveText']
        if event=='body':
            if r['state'] in STATES:
                demand(r['minus']==0,'unexpected attack body phase')
                previous,once=active[seat]
                if previous!=r['state'] or r['time']==0:once=set()
                peer=latest[1-seat]
                demand(peer in ('I','H'),'unproved peer move type')
                case=dict(route=name,seat=seat,tick=r['tick'],seq=r['seq'],state=r['state'],time=r['time'],anim=r['anim'],air=r['air'],animTime=r['animTime'],move=r['moveText'],facing=int(r['face']),seed=r['rng'],vars=r['var'],fvarBits=r['fvarBits'],peerMove=peer,hitpause=r['frozen'],roundState=r['roundState'],reversed=r['reversed'],contact=r['contact'],hit=r['hit'],guarded=r['blocked'],once=sorted(once),direct=[],hits=[],phases=[],draws=[])
            else:
                case=None
                if not s:active[seat]=(None,set())
            s.append(case);continue
        if event=='postBody':
            demand(s,'missing native body')
            c=s.pop()
            if c is None:continue
            demand(not c['phases'],'incomplete native HitDef dispatch')
            once=set(c['once'])|{i for i in c['direct'] if i in (4,5)}
            changed=r['state']!=c['state']
            demand(not changed or r['state']==11,'unproved crouch normal return')
            demand('var' in r and 'fvarBits' in r,'extended observer missing post-body banks')
            c.update(expectedState=r['state'],expectedMove=r['moveText'],expectedSeed=r['rng'],expectedVars=r['var'],expectedFvarBits=r['fvarBits'],expectedOnce=sorted(once))
            del c['phases'];out.append(c);active[seat]=(None,set()) if changed else (c['state'],once);continue
        if not s or s[-1] is None:continue
        c=s[-1]
        if event=='controller':
            demand(r['minus']==0 and r['state']==c['state'],'foreign controller in native body');c['direct'].append(r['site'])
        elif event=='random':c['draws'].append([r['before'],r['after']])
        elif event in ('resetHD','attrHD','parsedHD'):
            demand(r['site'] in (2,3),'wrong native hit site');c['phases'].append([event,r['site'],r['attr']])
        elif event=='hitdef':
            site=r['site'];demand([x[:2]for x in c['phases']]==[[k,site]for k in ('resetHD','attrHD','parsedHD')],'native attr phase order')
            keys=('attr','hitFlag','guardFlag','damage','chip','hitPower','guardPower','pause','guardPause','ground','slide','hitTime','groundVel','airVel','idHD','fall')
            c['hits'].append(dict(site=site,attrs=[x[2]for x in c['phases']],**{k:r[k]for k in keys}));c['phases']=[]
    demand(not any(stack.values()),'unclosed native body')
    return sorted(out,key=lambda c:c['seq'])


def project_original(old,extended):
    a,b=old.splitlines(),extended.splitlines()
    demand(len(a)==len(b),'native observation count changed')
    for first,second in zip(a,b):
        if not first.startswith(b'Q182 '):
            demand(first==second,'native birth changed');continue
        x,y=json.loads(first[5:]),json.loads(second[5:]);event=x['event']
        extras={'reversed','roundState'} if event=='body' else {'reversed','roundState','var','fvarBits'} if event=='postBody' else set()
        demand(y.keys()-x.keys()==extras,'unexpected observer field difference')
        demand(x=={k:v for k,v in y.items()if k not in extras},'native old fields changed')


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('original',type=Path);ap.add_argument('proof',type=Path);ap.add_argument('output',type=Path);a=ap.parse_args();os.umask(0o077)
    target=a.output.resolve();demand(not target.exists() and not target.is_relative_to(Path(__file__).resolve().parents[2]),'private fresh output required')
    old=hashlib.sha256();d=hashlib.sha256();cases=[];names={f'{side}-{route}.log.gz'for side in (0,1)for route in ROUTES}
    for root in (a.original,a.proof):
        for run in ('run1','run2'):demand({p.name for p in(root/run).glob('*.log.gz')}==names,'incomplete native matrix')
    for route in ROUTES:
        for seat in (0,1):
            name=f'{seat}-{route}.log.gz';u,v=(observations(a.original/run/name)for run in ('run1','run2'));x,y=(observations(a.proof/run/name)for run in ('run1','run2'))
            demand(u==v and x==y,'native run difference '+name)
            old.update(name.encode()+b'\n'+u);d.update(name.encode()+b'\n'+x)
            project_original(u,x);project_original(v,y)
            first,second=extract(name,x),extract(name,y);demand(first==second,'body projection difference');cases.extend(first)
    demand(old.hexdigest()==DIGEST and len(cases)==1048,'unverified native attack body count')
    payload=json.dumps(dict(nativeDigest=d.hexdigest(),parentDigest=DIGEST,rounds=2,cases=cases),sort_keys=True,separators=(',',':')).encode()
    with target.open('xb')as f:f.write(payload)
    print('native body cases',len(cases),'extended digest',d.hexdigest(),'projection',hashlib.sha256(payload).hexdigest())

if __name__=='__main__':main()
