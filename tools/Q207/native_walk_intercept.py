"""Observe spent and delayed FF edges against the airborne physical X."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q205'))
from native_run_whiff import (play,walk,punch,require,TAGS,SYSTEM,source_contract,
                              command_contract,number,bits,overlap,f32)

# Initial approach, first Forward, second Forward, duration, Kyo's follow-up walk.
# The last two walking captures finish FF before the controllable scan.
# They exercise the native walk but are rejection controls in the host.
WALK={
    'expired':(0,674,685,9,23),'tap':(0,674,685,1,31),
    'cell':(0,674,685,6,26),'hold':(0,674,685,12,20),
    'near':(5,674,685,9,18),'latewalk':(0,675,686,9,23),
    'longgap':(0,674,686,10,22),'early':(0,682,684,9,24),
    'locked':(0,681,683,9,25),
}
RUN={
    'later':(0,682,686,9,10),'dash':(0,684,686,9,10),
    'edge':(0,676,686,8,10),'live':(0,677,686,10,10),
    'one':(1,682,686,9,9),'four':(4,682,686,8,7),
    'five':(5,682,686,10,7),'carry':(0,682,685,11,7),
}
CONTROL={
    'brake':(0,675,685,10,7),'clip':(4,682,685,9,7),
    'extra':(0,682,685,12,7),'more':(0,682,687,9,10),
    'short':(0,682,686,7,10),'joined':(0,684,685,10,23),
    'outside':(0,673,685,9,23),'walklong':(0,674,685,13,19)
}
MATRIX=WALK|RUN|CONTROL
EARLY={'early','locked'}

def collect(source,out):
    require(source.is_dir() and not out.exists(),'fresh private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(source/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name,(n,first,second,duration,steps) in MATRIX.items():
        keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),
              walk(662,1,key='B'),walk(665,1,key='B'),punch(665,1),punch(684),
              walk(first,1,1),walk(second,duration,1),walk(735,steps),punch(800)]
        if name in WALK:
            keys.append(punch(860,1))
        if n:
            keys.append(walk(616,n,1))
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys)

def walk_contract(engine,archives,peer):
    from air_reply_product import PINS,archive_inputs,build_ir,tracks
    import json
    package,=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PINS[1][0]]
    src,air,missing,_=archive_inputs(package,ikemen_root=engine,act_request='1')
    require(not missing,'missing peer assets')
    motion={a['action']:a for a in tracks(build_ir(src,air),src,(0,20))}
    walk=json.loads(peer.read_bytes())['walk']
    for a in walk['animations']:
        if a['action'] in motion:
            require(a['durations']==motion[a['action']]['durations'],'unmatched walking AIR')
    return motion,number('%08x'%walk['constants']['velocity.walk.fwd.x'])


def verify(out,repeat,geometry,command,walking):
    require(out.resolve()!=repeat.resolve() and not (out/'Opening.test').samefile(repeat/'Opening.test') and
            (out/'Opening.test').read_bytes()!=(repeat/'Opening.test').read_bytes(),'independent builds required')
    for folder in (out,repeat):
        require(sha256((folder/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'wrong system')
    bodies,flyer,running,speed,release,friction=geometry
    window,duration,pause=command
    motion,step=walking
    ready=665+duration+pause
    digest=sha256()
    count=hits=walks=0
    for name,(n,first,second,length,_) in MATRIX.items():
        for seat in (0,1):
            def read(folder):
                raw=(folder/f'{name}-{seat}.log').read_text().splitlines()
                require('PASS' in raw,'incomplete capture')
                return [r for r in raw if r.partition(' ')[0] in TAGS]
            rows=read(out)
            require(rows==read(repeat),'observer mismatch '+name)
            count+=len(rows)
            digest.update(('\n'.join(rows)+'\n').encode())
            events={}
            for row in rows:
                key,t,value=row.split(' ',2)
                if t.isdigit():
                    events.setdefault((key,int(t)),[]).append(value)
            require(all(len(events.get((k,t),[]))==1 for k in ('STEP','FALL','LEDGER','LIFT')
                        for t in range(940)),'clock drift')

            def root(t,role=0):
                return events['STEP',t][0].split()[6+role].split(':')[0].split('/')

            def pos(t,role):
                return (1-2*seat)*number(root(t,role)[5])

            owner,peer=56+seat,57-seat
            stop=second+length
            require(f'{peer}/200/0/{duration}/200/false' in events['RUN',ready-1] and
                    f'{peer}/0/200/0/0/true' in events['POST',ready-1] and
                    root(ready-1)[:3]==['600','5040','1'],'wrong return scan')
            for t in range(first,stop+1):
                held=t==first or second<=t<stop
                require(int(events['STEP',t][0].split()[1])==((4 if seat==0 else 8) if held else 0),
                        'physical direction drift')
            choices=[t for t in range(first,700) if f'{peer}/100/192' in events.get(('CHOICE',t),[])]
            valid=1<second-first<=window and second>=ready
            require(choices==([second] if valid else []),'FF boundary '+name)
            touch=[t for t in range(ready,735) if ('AIR',t) in events]
            if not valid:
                start=max(ready,second)
                require(not touch and root(start,1)[0]=='20' and
                        f'{peer}/20/0/0/0/true' in events['PRE',start] and
                        f'{peer}/0/20/0/20/true' in events['RUN',stop] and
                        f'{peer}/0/20/0/0/true' in events['POST',stop] and
                        root(stop,1)[:5]==['0','20','1','0','true'] and
                        pos(stop,1)==pos(stop-1,1) and root(stop,1)[6]=='00000000','walk handoff '+name)
                for t in range(start,stop):
                    require(root(t,1)[:5]==['20','0',str(t-start+1),'20','true'] and
                            pos(t,1)==f32(pos(t-1,1)-step) and root(t,1)[6]==bits(step*friction),
                            'walk physics '+name)
                if name not in WALK:
                    continue
                walks+=1
                require(root(697)[:3]==['52','600','1'] and root(701)[0]=='0','miss recovery')
                end=696
            else:
                require(f'{peer}/20/0/0/0/true' in events['PRE',second] and
                        f'{peer}/100/20/0/100/false' in events['RUN',second],'missed FF action')
                if name in ('brake','clip'):
                    require(f'{peer}/101/100/0/101/true' in events['POST',second+release] and
                            touch==([] if name=='brake' else [second+release]),'lost old brake')
                    continue
                require(len(touch)==1,'unexpected contact count')
                end=touch[0]
                age=end-second
                require((age<release or end<stop) and root(end,1)[:5]==['5000','100','0','100','false'] and
                        f'{peer}/100/20/{age}/100/false' in events['POST',end] and
                        root(end)[9]=='7' and root(end+1,1)[6]=='00000000' and
                        events['LEDGER',end][0].split()[0].startswith('1/1/0/1/true/'),'pre-brake hit '+name)
                if name not in RUN:
                    continue
                hits+=1
                for t in range(second,end+1):
                    require(pos(t,1)==f32(pos(t-1,1)-speed) and root(t,1)[6]==bits(speed*friction),
                            'run physics '+name)
                require(root(704)[:3]==['52','600','1'] and root(715,1)[:3]==['0','5001','1'],'hit recovery')
            require(not any(r.startswith('PUSH ') for r in rows),'unexpected push')
            for t in range(ready,end+1):
                flight=events['FLIGHT',t][0].split('/')
                x,y,z=pos(t,0),number(flight[3]),pos(t,1)
                require(z-x>=bodies[0][2]+bodies[1][2],'body separation')
                ai,gi=int(root(t)[12])-1,int(root(t,1)[12])-1
                hurt=(motion|running)[int(root(t,1)[3])]['hurt'][gi]
                strike=overlap(flyer['attack'][ai],hurt,x,y,z)
                require((strike is not None)==(t in touch),'wrong AIR overlap '+name)
                if strike:
                    require(events['AIR',t]==[f'{owner}/{peer}/{bits(strike[0])}/{bits(strike[1])}'],'overlap drift')
            expected=[(667,peer,owner,21,30,18),(802,owner,peer,16,23,13)]
            if valid:
                expected.insert(1,(end,owner,peer,14,20,12))
            else:
                expected.append((862,peer,owner,21,30,18))
            ledger=[]
            for t,a,b,g,d,r in expected:
                ledger.extend([(t,f'touch/{a}/{b}/3/1'),(t+1,f'attack/{a}/{g}'),
                               (t+1,f'damage/{b}/{d}'),(t+1,f'receive/{b}/{r}')])
            require([(t,v) for t in range(665,940) for v in events.get(('ORDER',t),[])]==ledger and
                    root(939)[7:9]==(['970','71'] if valid else ['940','75']) and
                    root(939,1)[7:9]==(['884','217'] if valid else ['904','226']) and
                    all(root(939,i)[0:5:4]==['0','true'] for i in (0,1)),'payment or recovery '+name)
    require((count,hits,walks)==(690999,16,18) and
            digest.hexdigest()=='0c72df3f01d392a8a87642ceb1250e14a1bd8c15feaed70f73b60c114ef6e942',
            'normalized evidence drift')
    print('rows',count,'run hits',hits,'expired walks',walks-2*len(EARLY),
          'native controls',2*(len(EARLY)+len(CONTROL)),'sha256',digest.hexdigest())

if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('archives','engine','peer','out','repeat'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--source',type=Path,nargs=2,help='independent private Q193 observer builds')
    args=parser.parse_args()
    geometry=source_contract(args.engine,args.archives)
    command=command_contract(args.peer)
    if args.source:
        for source,out in zip(args.source,(args.out,args.repeat)):
            require(not any(out.resolve().is_relative_to(p.resolve()) for p in
                            (Path(__file__).resolve().parents[2],args.archives,args.engine)),
                    'private destination only')
            collect(source.resolve(),out.resolve())
    verify(args.out,args.repeat,geometry,command,walk_contract(args.engine,args.archives,args.peer))
