"""Private two-run geometry oracle using the authentic Q194 chronological cursor.
Native local boxes are expectations, not inputs to the C# geometry query."""
import sys,json,hashlib,struct,collections
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q188'))
from native_body_cases import ROUTES,observations,demand
NATIVE='2a8db25523aee4b7ee8008b3ebe0e7aee92f2ddae67f97511ee12b5fbb6528d1'
EPOCH='601891100ec7d3b901294c8bfe8c93f78c02199deb16ff47316f837c6625a9ca'
def bits(x):return struct.unpack('<I',struct.pack('<f',x))[0]
def f(x):return struct.unpack('<f',struct.pack('<f',x))[0]
def fl(x):return struct.unpack('<f',struct.pack('<I',x))[0]
def world(box,r):
    l,t,z,b=box
    x,y=map(fl,r['xyvvBits'][:2])
    if r['face']==-1:l,z=-z,-l
    return [f(l+x),f(t+y),f(z+x),f(b+y)]
def overlap(a,b):
    for l in a['clsn1']:
        l=world(l,a)
        for r in b['clsn2']:
            r=world(r,b)
            dx=f(min(l[2],r[2])-max(l[0],r[0]));dy=f(min(l[3],r[3])-max(l[1],r[1]))
            if dx>=0 and dy>=0:return [True,bits(dx),bits(dy)]
    return [False,0,0]
def main():
    proof,epoch,out=map(Path,sys.argv[1:]);payload=epoch.read_bytes()
    demand(hashlib.sha256(payload).hexdigest()==EPOCH,'unverified attack clock projection')
    demand(not out.exists() and not out.resolve().is_relative_to(Path(__file__).resolve().parents[2]),'private output')
    doc=json.loads(payload);grouped=collections.defaultdict(list)
    for e in doc['epochs']:grouped[e['entry']['route']].append(e)
    digest=hashlib.sha256();stats=collections.Counter()
    for route in ROUTES:
        for seat in (0,1):
            name=f'{seat}-{route}.log.gz'
            a,b=(observations(proof/run/name)for run in ('run1','run2'));demand(a==b,'native repeat mismatch')
            digest.update(name.encode()+b'\n'+a)
            pre={};actual=collections.defaultdict(list)
            for line in a.splitlines():
                if not line.startswith(b'Q182 '):continue
                j=json.loads(line[5:]);k=(j.get('seat'),j['tick'])
                if j['event']=='preCollision':pre[k]=j
                if j['event']=='overlap':actual[k].append(j)
            for e in grouped[name]:
                for frame in e['frames']:
                    c=frame['native'];k=(c['seat'],c['tick']);x=pre[k];y=pre[(1-c['seat'],c['tick'])]
                    if c['expectedState']==11:
                        demand(x['state']==11,'foreign return geometry');frame['geometry']=None;stats['returns']+=1;continue
                    demand(x['state']==c['state'] and x['anim']==c['anim'] and x['air']==c['air'] and x['minus']>=2 and y['minus']>=2,'geometry phase or clock drift')
                    want=overlap(x,y);events=[z for z in actual[k]if z['state']==x['state']]
                    demand(len(events)<=1 and (not events or want[0]),'native actual contact without geometry')
                    result=events[0]['result']if events else 0
                    stats['geometry']+=1;stats['overlap']+=int(want[0]);stats['hit']+=int(result==1);stats['guard']+=int(result==2)
                    if want[0] and not result:stats['overlapWithoutContact']+=1
                    frame['geometry']=dict(attackAnim=x['anim'],attackDraw=x['draw'],attackFace=int(x['face']),attackPos=x['xyvvBits'][:2],
                        peerAnim=y['anim'],peerDraw=y['draw'],peerFace=int(y['face']),peerPos=y['xyvvBits'][:2],
                        attackBoxes=x['clsn1'],ownHurt=x['clsn2'],peerHurt=y['clsn2'],overlap=want,nativeResult=result,
                        attr=x['attr'],frozen=x['frozen'],atktmp=x['atktmp'])
    demand(digest.hexdigest()==NATIVE and stats['geometry']==1016 and stats['returns']==32 and stats['hit']==12 and stats['guard']==12,'unproved native geometry matrix')
    doc.update(parentEpoch=EPOCH,stats=dict(stats));data=json.dumps(doc,sort_keys=True,separators=(',',':')).encode()
    with out.open('xb')as f:f.write(data)
    out.chmod(0o600);print(dict(stats),'SHA',hashlib.sha256(data).hexdigest())
if __name__=='__main__':main()
