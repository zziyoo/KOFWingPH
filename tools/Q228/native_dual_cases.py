"""Private chronological dual-root quiet bank/RNG envelopes through first selection.
Only before-boundary facts enter the interpreter; expected pre-1 bank and seed are independent observations.
"""
import gzip,hashlib,json,sys,zipfile,re
from pathlib import Path

def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def metadata(archive):
    assert h(archive.read_bytes())=='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
    with zipfile.ZipFile(archive) as z:
        dn,=[n for n in z.namelist() if n.endswith('/Terry-KOF98.def')]
        cn,=[n for n in z.namelist() if n.endswith('/Constants.cns')]
        d=z.read(dn);c=z.read(cn)
        def val(b,k):
            m=re.search(rb'^\s*'+k.encode()+rb'\s*=\s*([^;\r\n]+)',b,re.I|re.M);assert m,k;return m[1].strip().strip(b'"').decode('ascii')
        return dict(name=val(d,'name'),author=val(d,'author'),life=int(val(c,'life')),power=int(val(c,'power')),attack=int(val(c,'attack')),yaccel=float(val(c,'yaccel')),archiveSha256=h(archive.read_bytes()),definitionSha256=h(d),constantsSha256=h(c))
def one(root,run,route,manifest):
    p=root/run/(route+'.log.gz');assert h(p.read_bytes())==manifest[p.name]['raw'][int(run[-1])-1]
    ends={};latest={};active={};out=[];by_key={};done=False
    with gzip.open(p,'rt') as f:
        for l in f:
            if not l.startswith('Q182 '):continue
            x=json.loads(l[5:]);t=x['tick'];s=x.get('seat');ev=x['event']
            if t>366:break
            if s not in (0,1):continue
            # Real root-owned stages. Exclude helper snapshots, controller fragments, and other non-root events.
            rootrow=x.get('owner')==s and x.get('id') in (56,57) and 'xyvvBits'in x
            if rootrow:assert x['id']==56+s
            if not done and t>=347 and ev=='pre-3' and rootrow and x['state'] in (0,10,11,20) and x['ctrl']:
                assert x['typeText'] in ('S','C') and x['moveText']=='I' and not x['frozen'] and not x['pause'] and s in ends and s not in active
                old=ends[s];peer=latest[1-s];assert old['tick']==t-1 and old['owner']==s and len(old['var'])==60 and len(old['fvarBits'])==40
                assert not old['targetIds'] and not old['gettingHit'] and not old['pendingDamage']
                assert peer['moveText']=='I' and peer['typeText']in ('S','C') and peer['xyvvBits'][1]==0 and peer['xyvvBits'][3]==0
                own=x['xyvvBits'];pv=peer['xyvvBits']
                active[s]=dict(tick=t,seat=s,state=x['state'],previous=x['prev'],time=x['time'],anim=x['anim'],animTime=x['animTime'],type=x['typeText'],move=x['moveText'],ctrl=x['ctrl'],face=x['face'],x=own[0],y=own[1],vx=own[2],vy=own[3],life=x['life'],power=x['power'],seed=x['rng'],bank=old['var'],floats=old['fvarBits'],peerState=peer['state'],peerTime=peer['time'],peerType=peer['typeText'],peerMove=peer['moveText'],peerCtrl=peer['ctrl'],peerLife=peer['life'],peerX=pv[0],peerY=pv[1],peerVy=pv[3],draws=[],sites3=[],sites2=[])
            elif s in active and ev=='controller' and x.get('minus') in (-3,-2):
                active[s]['sites3' if x['minus']==-3 else 'sites2'].append(x['site'])
            elif s in active and ev=='random' and x.get('minus') in (-3,-2):
                assert x['actor'] in (56,57);active[s]['draws'].append([x['minus'],x['before'],x['after']])
            elif s in active and ev=='pre-1' and rootrow:
                z=active.pop(s);assert z['tick']==t and x['state']==z['state'] and x['ctrl']
                assert len(z['draws'])==3 and len(x['var'])==60 and len(x['fvarBits'])==40
                z.update(names=sorted({bytes.fromhex(c[0]).decode('latin1') for c in x['commands']}),expectedSeed=x['rng'],expectedBank=x['var'],expectedFloats=x['fvarBits'],expectedPower=x['power'],expectedLife=x['life']);out.append(z);by_key[t,s]=z;z['late']=[]
                if t==366 and s==int(route[0]):
                    assert x['selectorRound']==2 and x['selectorHelper']==[0,0,0,0]
                    done=True
            if (t,s) in by_key and ev=='controller' and x.get('minus')==-1:by_key[t,s]['late'].append(x['site'])
            if rootrow and ev=='end' and (t,s) in by_key:
                z=by_key[t,s];z.update(endBank=x['var'],endFloats=x['fvarBits'],endState=x['state'],endSeed=x['rng'])
            if rootrow and ev in ('pre-3','post-3','pre-2','post-2','pre-1','post-1','end'):
                latest[s]=x
                if ev=='end':ends[s]=x
    assert not active and done
    assert len(out)==(39 if route[0]=='0' else 40)
    assert all(a['expectedSeed']==b['seed'] for a,b in zip(out,out[1:])),route
    assert all(x['late']==[96,103] or x['late']==[95,96,103] for x in out[:-1])
    assert len(out[-1]['late'])==1 and out[-1]['late'][0] in (74,75,76,77)
    return dict(route=route,frames=out)
def project(root):
    raw=(root/'manifest.json').read_bytes();manifest=json.loads(raw);routes=[f'{s}-{b}-{d}' for s in range(2) for b in 'xyab' for d in ('near','far','back','downback')]
    a=[one(root,'run1',r,manifest)for r in routes];b=[one(root,'run2',r,manifest)for r in routes];assert a==b
    flat=[f for r in a for f in r['frames']];assert len(flat)==1264 and sum(len(f['draws'])for f in flat)==3792
    return wire(dict(format=1,rounds=2,nativeManifest=h(raw),cases=a))
if __name__=='__main__':
    root,archive,meta,out=map(Path,sys.argv[1:]);m=wire(metadata(archive));p=project(root)
    for file,data in ((meta,m),(out,p)):
        assert not file.exists();file.write_bytes(data);file.chmod(0o600);print(file,h(data),len(data))
