"""Run fresh physical inputs in each of two independent Q193 Ikemen builds."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import struct
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q193'))
from native_air_reply import play,walk,punch,require,TAGS,SYSTEM

# Approach length, X edge, second Forward, exclusive release, Back for one tick.
# The narrower approach also has a follow-up in Ikemen. Its 33.55-unit gap
# falls below the Core host contract, so only the other eight enter Core.
CASES={
    'catch':(9,684,685,696,False), 'nearer':(10,684,685,696,False),
    'chase':(11,684,686,696,False), 'late':(12,684,688,696,False),
    'second':(9,685,686,697,False),'third':(9,686,686,697,False),
    'block':(9,684,685,695,True),'close-block':(10,684,685,695,True),
    'late-block':(9,685,686,696,True),
}
CONTROLS={
    'push':(12,684,684,696,False),'before':(9,684,686,695,True),
    'single':(12,684,0,696,False),'outside':(5,684,685,696,False),
}
TAGS={*TAGS,'ARM','RANGE','BOX','STRIKE','FLIGHT','EFFECT'}


def collect(source,out):
    require(source.is_dir() and not out.exists(),'fresh private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(source/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name,(n,x,second,release,guard) in (CASES|CONTROLS).items():
        keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),walk(616,n,1),
              walk(662,1,key='B'),walk(665,1,key='B'),punch(665,1),punch(x)]
        if second:
            keys.extend([walk(682,1,1),walk(second,release-second,1)])
        else:
            keys.append(walk(684,release-684,1))
        if guard:
            keys.append(walk(release,1,1,'B'))
        if name in CASES:
            keys.extend([walk(735,7),punch(800)])
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys)


def verify(out,repeat):
    require(out.resolve()!=repeat.resolve(),'distinct runs required')
    for folder in (out,repeat):
        require(sha256((folder/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'engine drift')
    digest=sha256()
    count=0
    for name,(_,x,second,release,guard) in (CASES|CONTROLS).items():
        for seat in (0,1):
            def read(folder):
                raw=(folder/f'{name}-{seat}.log').read_text().splitlines()
                require('PASS' in raw,'incomplete run')
                return [line for line in raw if line.partition(' ')[0] in TAGS]
            rows=read(out)
            require(rows==read(repeat),'non-reproducible '+name)
            digest.update(('\n'.join(rows)+'\n').encode())
            count+=len(rows)
            events={}
            for row in rows:
                key,t,data=row.split(' ',2)
                if t.isdigit():
                    events.setdefault((key,int(t)),[]).append(data)

            def root(t,index=0):
                return events['STEP',t][0].split()[6+index].split(':')[0].split('/')

            owner,peer=56+seat,57-seat
            require(all(len(events.get((k,t),[]))==1 for k in ('STEP','LEDGER','FALL','LIFT')
                        for t in range(940)),'native clock')
            require(root(x)[:3]==['600','5040','1'] and root(667)[0]=='5020','recovery action')
            touches=[(t,v) for t in range(x,735) for v in events.get(('ORDER',t),[])]
            if name=='single':
                require(not touches and root(695,1)[0]=='20','single forward did not miss')
                continue
            require(root(second,1)[:3]==['100','20','1'],'run phase')
            t=touches[0][0]
            block=guard and release-second>=10
            order=[(t,f'touch/{owner}/{peer}/3/{2 if block else 1}'),
                   (t+1,f'attack/{owner}/{7 if block else 14}')]
            if not block:
                order.append((t+1,f'damage/{peer}/20'))
            order.append((t+1,f'receive/{peer}/{6 if block else 12}'))
            require(touches==order and len(events['AIR',t])==1 and
                    events['AIR',t][0].startswith(f'{owner}/{peer}/') and
                    events['STRIKE',t]==['10/-112/43/-75'],'contact or transfer drift')
            require(root(t,1)[:4]==(['150','120','0','120'] if block else ['5000','100','0','100'])
                    and root(t)[9]=='7' and root(t+1)[9]=='6','reaction or freeze')
            if block:
                require(f'{peer}/101/100/0/101/true' in events['POST',t],'brake sequence')
            def pos(side):
                return struct.unpack('>f',bytes.fromhex(root(t,side)[5]))[0]
            gap=abs(pos(0)-pos(1))
            if name=='nearer':
                require(33<gap<34,'narrow control')
            elif name=='push':
                require(gap==30,'push control')
            elif name=='outside':
                require(root(665,1)[0]=='200','far pursuit control')
            elif name=='before':
                require(f'{peer}/100/20/9/100/false' in events['POST',t] and
                        f'{peer}/true/false/false/false' in events['KEYS',t],'early brake control')
            else:
                require(gap>=34,'outside host separation')
            if name in CASES:
                require(root(t+1)[7:9]==['970','48' if block else '55'] and
                        root(t+1,1)[7:9]==(['927','198'] if block else ['907','204']) and
                        all(root(734,i)[0:5:4]==['0','true'] for i in (0,1)) and
                        root(800)[0] in ('200','205') and
                        root(939,1)[7:9]==(['904','211'] if block else ['884','217']),'recovery')
    require(count==358528 and digest.hexdigest()==
            'dc094ab5233b244e21f048a745aec5b8fa33b6273f3b5c3202bccd28a91963e7',
            'different normalized evidence')
    print('rows',count,'sha256',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for arg in ('out','repeat'):
        parser.add_argument('--'+arg,type=Path,required=True)
    parser.add_argument('--source',type=Path,nargs=2,help='two private Q193 observer builds')
    args=parser.parse_args()
    if args.source:
        for source,out in zip(args.source,(args.out,args.repeat)):
            require(not out.resolve().is_relative_to(Path(__file__).resolve().parents[2]),
                    'private destination only')
            collect(source.resolve(),out.resolve())
    verify(args.out,args.repeat)
