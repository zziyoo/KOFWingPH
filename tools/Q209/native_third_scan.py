"""Source FF on the third controlled scan, and the next grounded X."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q207'))
from native_walk_intercept import (play,walk,punch,require,TAGS,SYSTEM,source_contract,
                                   command_contract,number,bits,overlap,f32)

# Prior approach, first Forward, run press, hold, post-recovery approach,
# then an optional physical X from the other side.
MAIN={
    'more':(0,682,687,9,10,False),'one':(0,682,687,9,11,False),
    'two':(0,682,687,9,12,False),'three':(0,682,687,9,13,False),
    'short':(0,682,687,8,10,False),'near':(0,682,687,8,12,False),
    'edge':(0,677,687,8,10,False),'inside':(0,678,687,9,11,False),
    'latest':(0,684,687,9,12,False),'shift':(1,682,687,9,10,False),
    'shift2':(2,682,687,8,10,False),'closer':(5,682,687,9,8,False),
    'answer':(0,682,687,9,10,True),'wide':(0,677,687,8,8,True),
}
CONTROLS={
    'before':(0,682,686,9,10,False),'after':(0,682,688,8,10,False),
    'expire':(0,676,687,9,10,False),'held':(0,682,687,10,10,False),
    'lift':(0,682,687,7,10,False),'restart':(0,685,687,9,10,False),
    'last':(0,682,687,9,12,True),'late':(0,682,689,7,10,False)
}
MATRIX=MAIN|CONTROLS


def collect(source,out):
    require(source.is_dir() and not out.exists(),'fresh private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(source/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name,(n,first,second,duration,steps,answer) in MATRIX.items():
        keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),
              walk(662,1,key='B'),walk(665,1,key='B'),punch(665,1),punch(684),
              walk(first,1,1),walk(second,duration,1),walk(735,steps),punch(800)]
        if answer:
            keys.append(punch(860,1))
        if n:
            keys.append(walk(616,n,1))
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys)


def ground_contract(engine,archives):
    from air_reply_product import PINS,archive_inputs,build_ir,tracks,section
    packages={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    actions=[]
    for role,(pin,_) in enumerate(PINS):
        src,air,missing,_=archive_inputs(packages[pin],ikemen_root=engine,act_request='1')
        require(not missing,'missing standing source')
        ir=build_ir(src,air)
        actions.append(tracks(ir,src,(200,0)))
        if role==0:
            step=f32(float(section(ir,'velocity')['walk.fwd']))
            drag=f32(float(section(ir,'movement')['stand.friction']))
    return actions,step,drag


def element(air,age):
    for index,ticks in enumerate(air['durations']):
        if ticks<0 or age<ticks:
            return index
        age-=ticks
    raise ValueError('expired AIR')


def verify(out,repeat,geometry,command,standing):
    require(out.resolve()!=repeat.resolve() and not (out/'Opening.test').samefile(repeat/'Opening.test') and
            (out/'Opening.test').read_bytes()!=(repeat/'Opening.test').read_bytes(),'independent builds required')
    for folder in (out,repeat):
        require(sha256((folder/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'wrong system')
    bodies,flyer,running,speed,release,friction=geometry
    window,duration,pause=command
    actions,step,drag=standing
    ready=665+duration+pause
    startup=sum(flyer['durations'][:next(i for i,b in enumerate(flyer['attack']) if b)])
    digest=sha256()
    count=hits=misses=answers=0
    for name,(_,first,second,length,steps,answer) in MATRIX.items():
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
                require(name=='expire' and root(second,1)[0]=='20' and not touch,'expired FF')
                continue
            require(f'{peer}/20/0/0/0/true' in events['PRE',second] and
                    f'{peer}/100/20/0/100/false' in events['RUN',second],'wrong FF action')
            if name=='restart':
                require(root(first,1)[0]=='20' and root(first+1,1)[:2]==['0','20'],'missing walk prefix')
            if name=='late':
                require(not touch and root(second+release,1)[:2]==['101','100'] and
                        root(800)[0]=='205' and ('AIR',802) in events,'late chase')
                continue
            require(len(touch)==1,'multiple contacts')
            end,=touch
            require(end-second<release and root(end,1)[:5]==['5000','100','0','100','false'] and
                    f'{peer}/100/20/{end-second}/100/false' in events['POST',end] and
                    root(end)[9]=='7' and root(end+1,1)[6]=='00000000' and
                    events['LEDGER',end][0].split()[0].startswith('1/1/0/1/true/'),'pre-brake hit '+name)
            if name not in MAIN:
                require((('AIR',802) in events)==(name in ('before','restart','last')) and
                        (not answer or root(860,1)[0]=='200' and ('AIR',862) not in events),'control '+name)
                continue
            require(second==ready-1+startup-1 and first<ready and
                    all(root(t,1)[:5]==['0','200',str(t-ready+2),'0','true'] for t in range(ready,second)),
                    'controlled scans')
            require(not any(r.startswith('PUSH ') for r in rows),'unexpected body push')
            for t in range(second,end+1):
                flight=events['FLIGHT',t][0].split('/')
                x,y,z=pos(t,0),number(flight[3]),pos(t,1)
                require(z==f32(pos(t-1,1)-speed) and root(t,1)[6]==bits(speed*friction) and
                        z-x>=bodies[0][2]+bodies[1][2],'run physics '+name)
                ai=element(flyer,t-(ready-1))
                gi=element(running[100],t-second)
                require((int(root(t)[12]),int(root(t,1)[12]))==(ai+1,gi+1),'AIR phase')
                strike=overlap(flyer['attack'][ai],running[100]['hurt'][gi],x,y,z)
                require((strike is not None)==(t==end),'wrong AIR overlap '+name)
                if strike:
                    require(events['AIR',t]==[f'{owner}/{peer}/{bits(strike[0])}/{bits(strike[1])}'],'overlap drift')
            require(all(root(end+t)[9]==str(7-t) and pos(end+t,0)==pos(end,0)
                        for t in range(7)) and root(end+7)[9]=='0','lost stop')
            require(root(704)[:3]==['52','600','1'] and root(708)[:3]==['0','52','1'] and
                    root(715,1)[:3]==['0','5001','1'],'hit recovery')
            x=pos(734,0)
            for t in range(735,801):
                age=t-735
                advance=step if age<steps else f32(step*drag) if age==steps else 0
                x=f32(x+advance)
                require(pos(t,0)==x and pos(t,1)==pos(715,1) and
                        root(t)[0]==('20' if age<steps else '200' if t==800 else '0') and
                        root(t)[6]==bits(advance*drag),'recovered walk '+name)

            def standing_hit(start,role,idle_origin):
                attack=actions[role][0]
                idle=actions[1-role][1]
                direction=1-2*role
                a,b=(peer,owner) if role else (owner,peer)
                require(root(start,role)[:3]==['200','0','1'],'standing X')
                for age in range(sum(attack['durations'])):
                    t=start+age
                    i=element(attack,age)
                    j=element(idle,(t-idle_origin)%sum(idle['durations']))
                    require(int(root(t,role)[12])==i+1 and int(root(t,1-role)[12])==j+1,'standing AIR clock')
                    strike=overlap(attack['attack'][i],idle['hurt'][j],
                                   direction*pos(start,role),0,direction*pos(start,1-role))
                    if strike:
                        require(events['AIR',t]==[f'{a}/{b}/{bits(strike[0])}/{bits(strike[1])}'],'standing overlap')
                        return t
                    require(('AIR',t) not in events,'false contact')
                require(root(start+age+1,role)[:3]==['0','200','1'],'whiff did not retire')
                return None

            expected=[(667,peer,owner,21,30,18),(end,owner,peer,14,20,12)]
            when=standing_hit(800,0,715)
            if when is not None:
                hits+=1
                require(not answer,'extra button')
                expected.append((when,owner,peer,16,23,13))
            else:
                misses+=1
                if answer:
                    answers+=1
                    counter=standing_hit(860,1,800+sum(actions[0][0]['durations']))
                    require(counter is not None,'missing reply')
                    expected.append((counter,peer,owner,21,30,18))
            ledger=[]
            for t,a,b,g,d,r in expected:
                ledger.extend([(t,f'touch/{a}/{b}/3/1'),(t+1,f'attack/{a}/{g}'),
                               (t+1,f'damage/{b}/{d}'),(t+1,f'receive/{b}/{r}')])
            require([(t,v) for t in range(665,940) for v in events.get(('ORDER',t),[])]==ledger and
                    all(root(939,i)[0:5:4]==['0','true'] for i in (0,1)),'payment or recovery '+name)
    require((count,hits,misses,answers)==(607254,18,10,4) and
            digest.hexdigest()=='7f97a938d951250a9cc8eb97ab1b8197ac3e246d43338fb64ce5fa4e39c8f687',
            'normalized evidence drift')
    print('rows',count,'ground hits',hits,'misses',misses,'replies',answers,
          'native controls',2*len(CONTROLS),'sha256',digest.hexdigest())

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
    verify(args.out,args.repeat,geometry,command,ground_contract(args.engine,args.archives))
