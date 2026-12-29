"""Private chronological receiver hitshake oracle from actual Q198 contacts."""
import json,hashlib,sys,collections
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q188'))
from native_body_cases import ROUTES,observations,demand
NATIVE='c06d00a0ff07d91a9a28a430ff9336b695cd01e6366dd314d1aeeb3c809ca897'
CONTACT='45e3282abe0814862d17b8c18135203482cbdb4f87fe6a771b49ee79eeed71c5'
SHAKE=(150,152,5000,5070)
def main():
    proof,contact,out=map(Path,sys.argv[1:]);b=contact.read_bytes()
    demand(hashlib.sha256(b).hexdigest()==CONTACT,'unreviewed contact projection')
    demand(not out.exists() and not out.resolve().is_relative_to(Path(__file__).resolve().parents[2]),'private fresh output')
    doc=json.loads(b);grouped=collections.defaultdict(list)
    for e in doc['epochs']:grouped[e['entry']['route']].append(e)
    digest=hashlib.sha256();stats=collections.Counter()
    for route in ROUTES:
        for side in (0,1):
            name=f'{side}-{route}.log.gz';a,z=(observations(proof/run/name)for run in ('run1','run2'))
            demand(a==z,'native repeat differs');digest.update(name.encode()+b'\n'+a)
            if not grouped[name]:continue
            pre={};ends={};before={};post={};bodies=collections.defaultdict(list);stack={0:[],1:[]};faces=collections.defaultdict(list)
            for line in a.splitlines():
                if not line.startswith(b'Q182 '):continue
                r=json.loads(line[5:]);s=r.get('seat');k=(s,r['tick']);tag=r['event']
                if s not in (0,1):continue
                if 'face'in r:faces[k].append(r)
                if tag=='preCollision':pre[k]=r
                elif tag=='postCollision':post[k]=r
                elif tag=='end':ends[k]=r
                elif tag=='pre-1':before.setdefault(k,[]).append(r)
                elif tag=='body':stack[s].append([r,[],[]])
                elif tag=='postBody':
                    demand(stack[s],'unpaired native body');first,ctrl,transitions=stack[s].pop()
                    if first['state']in SHAKE:bodies[k].append((first,ctrl,transitions,r))
                elif stack[s]:
                    first,ctrl,transitions=stack[s][-1]
                    if tag=='controller' and r['minus']==0 and r['state']==first['state'] and r['kind']!='main.null':ctrl.append(r)
                    elif tag=='state':transitions.append(r)
            demand(not any(stack.values()),'unclosed native body')
            for e in grouped[name]:
                for frame in e['frames']:
                    c=frame['contact']
                    if c is None or not c['nativeResult']:continue
                    t=c['tick'];recv=1-e['entry']['seat'];k=(recv,t);initial=ends[k];h=post[k];old=pre[k]
                    state=initial['state'];demand(state in SHAKE and initial['time']==0 and not initial['ctrl'],'foreign receiver admission')
                    init={key:initial[key]for key in ('state','time','anim','typeText','physicsText','moveText','ctrl','shake','hitTime','hitType','hitAnim','fall','face')}
                    timeline=[];j=t+1
                    while True:
                        key=(recv,j);xs=[x for x in bodies[key]if x[0]['state']==state];demand(len(xs)==1,'missing/ambiguous source hitshake body')
                        f,direct,transfers,after=xs[0];endsnap=ends[key]
                        commands=[r for r in before[key]if r['seq']<f['seq']]
                        demand(commands,'missing native command boundary');cmd=commands[-1]
                        peer=[r for r in faces[(1-recv,j)]if r['seq']<f['seq']]
                        demand(peer,'missing actual opponent facing before body')
                        held=any(bytes.fromhex(n)==b'holddown' and count>0 for n,count in cmd['commands'])
                        target=after['state']if after['state']!=state else None
                        demand(bool(transfers)==(target is not None),'unexpected receiver body state request')
                        if target is not None:demand(transfers[0]['state']==target and endsnap['state']==target,'native handoff mismatch')
                        timeline.append(dict(tick=j,heldDown=held,peerFacing=int(peer[-1]['face']),ownFacing=int(f['face']),var1=f['var'][1],sites=[x['site']for x in direct],target=target,
                            before={k:f[k]for k in ('state','time','anim','air','ctrl','typeText','physicsText','moveText')},
                            end={k:endsnap[k]for k in ('state','time','anim','air','ctrl','typeText','physicsText','moveText','shake','hitTime')}))
                        stats['ticks']+=1
                        if target is not None:break
                        j+=1;demand(j-t<30,'unproved hitshake duration')
                    frame['receiver']=dict(previousAnim=old['anim'],previousPhysics=old['physicsText'],initial=init,groundType=h['hitType'],reactionAnim=h['hitAnim'],fall=h['fall'],timeline=timeline)
                    stats['contacts']+=1
                    stats['trip'if state==5070 else 'guard'if state in (150,152)else 'ground']+=1
    demand(digest.hexdigest()==NATIVE and stats['contacts']==24 and stats['guard']==12 and stats['ground']==8 and stats['trip']==4,'native receiver scope drift')
    doc.update(parentContact=CONTACT,receiverNativeDigest=NATIVE,receiverStats=dict(stats))
    data=json.dumps(doc,sort_keys=True,separators=(',',':')).encode()
    with out.open('xb')as f:f.write(data)
    out.chmod(0o600);print(dict(stats),'SHA',hashlib.sha256(data).hexdigest())
if __name__=='__main__':main()
