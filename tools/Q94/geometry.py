"""Private exact geometry product, admitting the explicitly proved source point."""
import argparse,json,re
from pathlib import Path
from hashlib import sha256
NORMAL='6c4713409ba94e293a6bc39b2b87cf51d7d3c283d1b843f6a411a8529d71a37d'
PEER='182a2e644d9f7bf3fad2e528ba05c538a80ce55d7c1ec9e69ba36454b539eeeb'
COMMON='1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b'
def require(ok,label):
    if not ok:raise ValueError(label)
def read(path,h):
    raw=path.read_bytes();require(sha256(raw).hexdigest()==h,'exact private product/source pin');return json.loads(raw)
def point_boxes(row):
    require(row['state']==215 and row['geometryGap']=='Clsn1 must have positive area on element 7','exact prior fence')
    decl=re.compile(r'Clsn1(Default)?\s*:\s*(\d+)',re.I)
    box=re.compile(r'Clsn1\[\s*(\d+)\s*\]\s*=\s*(.*)',re.I)
    groups={};last={};current=None;points=0
    for entry in row['rawCollision']:
        line=entry['source'];i=entry['before_frame']
        if not line.lower().startswith('clsn1'):continue
        require(0<=i<len(row['durations']),'associated element')
        m=decl.fullmatch(line)
        if m:
            current=(i,bool(m[1]));require(current not in groups,'unique declaration')
            groups[current]=(int(m[2]),[]);last[i]=current;continue
        m=box.fullmatch(line);require(m and current and current[0]==i,'ordered box')
        target=groups[current][1];require(int(m[1])==len(target),'box order')
        values=[int(v.strip()) for v in m[2].split(',')]
        require(len(values)==4,'four edges')
        l,r=sorted(values[::2]);t,b=sorted(values[1::2])
        if l==r or t==b:
            require(i in range(6,11) and l==r==159 and t==b==-41 and not current[1],'only exact original point allowed');points+=1
        target.append([l,t,r,b])
    require(points==5 and all(n==len(boxes) for n,boxes in groups.values()),'actual point and counts')
    result=[];default=[]
    for i in range(len(row['durations'])):
        if (i,True) in groups:default=groups[i,True][1]
        result.append(groups[last[i]][1] if i in last else default)
    return result
def generate(normal,peer,engine):
    n=read(normal,NORMAL);p=read(peer,PEER)
    require(sha256((engine/'src/common.go').read_bytes()).hexdigest()==COMMON,'native RectIntersectAABB pin')
    require(all(h==p['hurt'][0] for h in p['hurt']),'quiet original receiver boxes')
    states=[]
    for s in n['states']:
        require(all(o==[0,0,''] for o in s['offsets']),'unproved AIR offsets or flips')
        boxes=point_boxes(s) if s['state']==215 else s['boxes']
        require(boxes is not None and len(boxes)==len(s['durations']),'complete attack geometry')
        states.append(dict(state=s['state'],durations=s['durations'],boxes=boxes))
    return json.dumps(dict(format=1,normalSha256=NORMAL,peerSha256=PEER,nativeCommonSha256=COMMON,
        attackerFront=n['front'],receiverFront=p['standingWidth'],hurt=p['hurt'][0],states=states),sort_keys=True,separators=(',',':')).encode()
if __name__=='__main__':
    a=argparse.ArgumentParser()
    for k in ('normal','peer','engine','out'):a.add_argument('--'+k,type=Path,required=True)
    p=a.parse_args();b=generate(p.normal,p.peer,p.engine);p.out.write_bytes(b);print('private geometry',len(b),sha256(b).hexdigest())
