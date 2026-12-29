"""Observe a buffered run during the first active AIR cell of the reply."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q209'))
from native_third_scan import (play,walk,punch,require,TAGS,SYSTEM,source_contract,
                               command_contract,number,bits,overlap,f32,element)

# Initial approach, first and second Forward press, hold, walk after recovery,
# optional X from the other side. The run, hit and normal choice are observed.
CASES={
    'four':(0,682,688,8,10,False),'reply':(0,682,688,8,10,True),
    'shorter':(0,678,688,8,13,False),'far':(0,679,688,8,14,False),
    'advance':(1,684,688,8,13,False),'closer':(5,682,688,8,10,False),
    'five':(0,682,689,7,10,False),'edge':(0,679,689,7,10,False),
    'near':(0,680,689,8,8,False),'outside':(0,682,689,8,7,False),
    'hold':(0,684,689,9,10,False),'stop':(0,682,689,10,10,False),
    'step':(1,682,689,7,10,False),'step2':(2,682,689,7,10,False),
    'step3':(3,682,689,7,10,False),'step5':(5,682,689,7,10,False),
}
CONTROLS={
    'third':(0,682,687,9,10,False),'sixth':(0,682,690,7,10,False),
    'expire4':(0,677,688,8,10,False),'expire5':(0,678,689,7,10,False),
    'early4':(0,682,688,7,10,False),'early5':(0,682,689,6,10,False),
    'held4':(0,682,688,9,10,False),'held5':(0,682,689,11,10,False),
    'walk':(0,685,689,7,10,False),'again':(0,682,688,8,14,True),
}
MATRIX=CASES|CONTROLS

def collect(source,out,matrix=MATRIX):
    require(source.is_dir() and not out.exists(),'fresh private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(source/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name,(n,first,second,duration,steps,answer) in matrix.items():
        keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),
              walk(662,1,key='B'),walk(665,1,key='B'),punch(665,1),punch(684),
              walk(first,1,1),walk(second,duration,1),walk(735,steps),punch(800)]
        if answer:
            keys.append(punch(860,1))
        if n:
            keys.append(walk(616,n,1))
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys)


def ground_contract(engine,archives,close):
    from air_reply_product import PINS,archive_inputs,build_ir,tracks,section
    packages={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    actions=[]
    fronts=[]
    for role,(pin,_) in enumerate(PINS):
        src,air,missing,_=archive_inputs(packages[pin],ikemen_root=engine,act_request='1')
        require(not missing,'missing standing source')
        ir=build_ir(src,air)
        ids=(0,200,205) if role==0 else (0,200)
        actions.append({row['action']:row for row in tracks(ir,src,ids)})
        fronts.append(int(section(ir,'size')['ground.front']))
        if role==0:
            step=f32(float(section(ir,'velocity')['walk.fwd']))
            drag=f32(float(section(ir,'movement')['stand.friction']))
            gravity=f32(float(section(ir,'movement')['yaccel']))
    raw=close.read_bytes()
    require(sha256(raw).hexdigest()=='80dc4be0a52a67ec493b5948f96350fd9b84e1a6eff4748f34723f03361dc394',
            'wrong close source')
    profile=json.loads(raw)['normalSet']['profiles'][0]
    require(profile['archiveSha256']==PINS[0][0],'wrong selector owner')
    ops,=[st['controllers'] for st in profile['states'] if st['state']==-1]
    near,far=[c for c in ops if c['effect'] in ({'value':205},{'value':200})]
    test,=[expr for expr in near['all'] if expr['value']=='<' and expr['args'][0]['value']=='p2bodydist x']
    require(near['effect']['value']==205 and near['line']<far['line'] and
            test['args'][1]['kind']=='number','selector order')
    return actions,fronts,int(test['args'][1]['value']),step,drag,gravity


def check_control(name,root,events,touch,brake):
    expected={'third':[695],'early4':[695],'held4':[695],'walk':[696],'again':[695]}
    require(touch==expected.get(name,[]) and (('AIR',802) in events)==(name in
            ('sixth','early5','held5','again')) and ('AIR',862) not in events,'control '+name)
    if not touch:
        require(root(brake,1)[:2]==['101','100'] and root(800)[0]=='205',
                'late brake '+name)


def audit(out,repeat,geometry,command,standing,matrix,controls,control,samples,approach=None):
    require(out.resolve()!=repeat.resolve() and not (out/'Opening.test').samefile(repeat/'Opening.test') and
            (out/'Opening.test').read_bytes()!=(repeat/'Opening.test').read_bytes(),'independent builds required')
    for folder in (out,repeat):
        require(sha256((folder/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'wrong system')
    bodies,flyer,running,speed,release,friction=geometry
    window,duration,pause=command
    actions,fronts,threshold,step,drag,gravity=standing
    ready=665+duration+pause
    startup=sum(flyer['durations'][:next(i for i,b in enumerate(flyer['attack']) if b)])
    digest=sha256()
    count=hits=misses=answers=near=landings=delayed=projected=extended=0
    for name,(_,first,second,length,steps,answer) in matrix.items():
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
                require(name.startswith('expire') and second-first==window+1 and root(second,1)[0]=='20'
                        and not touch and ('AIR',802) not in events,'expired FF')
                continue
            require(f'{peer}/20/0/0/0/true' in events['PRE',second] and
                    f'{peer}/100/20/0/100/false' in events['RUN',second],'wrong FF action')
            # The source requires both a released key and Time >= minimum.
            brake=max(second+release,stop)
            if name in controls:
                control(name,root,events,touch,brake)
                continue
            require(second-(ready-1)-startup in samples and first<ready and
                    all(root(t,1)[:5]==['0','200',str(t-ready+2),'0','true'] for t in range(ready,second)),
                    'controlled scans')
            require(all(approach is not None and 735<=t<800 for key,t in events if key=='PUSH'),
                    'unexpected body push')
            # Independently integrate the first published airborne action.
            # Landing is resolved after motion but before the collision pass.
            entry=events['FLIGHT',ready-1][0].split('/')
            x=pos(ready-1,0)
            y,vx,vy=map(number,entry[3:6])
            z=pos(ready-1,1)
            end=None
            for t in range(ready,second+release):
                flight=events['FLIGHT',t][0].split('/')
                x,y,vy=f32(x+vx),f32(y+vy),f32(vy+gravity)
                require(flight[:6]==[str(owner),str(t-ready+1),bits((1-2*seat)*x),bits(y),bits(vx),bits(vy)]
                        and pos(t,0)==x,'air physics '+name+' '+str(t))
                ai=element(flyer,t-(ready-1))
                if t>=second:
                    z=f32(z-speed)
                    gi=element(running[100],t-second)
                    hurt=running[100]['hurt'][gi]
                    require(root(t,1)[6]==bits(speed*friction) and int(root(t,1)[12])==gi+1,'run clock')
                else:
                    gi=element(actions[1][0],t-ready+1)
                    hurt=actions[1][0]['hurt'][gi]
                    require(root(t,1)[6]==bits(0) and int(root(t,1)[12])==gi+1,'idle clock')
                require(pos(t,1)==z and z-x>=bodies[0][2]+bodies[1][2],'separation')
                strike=overlap(flyer['attack'][ai],hurt,x,y,z)
                if y>=0 and vy>0:
                    require(not touch and root(t)[:3]==['52','600','1'],'landing failed to retire attack')
                    projected+=int(strike is not None)
                    landings+=1
                    break
                require(int(root(t)[12])==ai+1,'reply AIR clock')
                if strike:
                    end=t
                    require(touch==[t] and events['AIR',t]==[f'{owner}/{peer}/{bits(strike[0])}/{bits(strike[1])}'],
                            'overlap drift '+name)
                    break
                require(('AIR',t) not in events,'false contact')
            else:
                raise ValueError('unresolved flight')
            expected=[(667,peer,owner,21,30,18)]
            if end is not None:
                delayed+=int(end==696)
                require(end-second<release and root(end,1)[:5]==['5000','100','0','100','false'] and
                        f'{peer}/100/20/{end-second}/100/false' in events['POST',end] and
                        root(end)[9]=='7' and root(end+1,1)[6]=='00000000' and
                        events['LEDGER',end][0].split()[0].startswith('1/1/0/1/true/'),'pre-brake hit '+name)
                expected.append((end,owner,peer,14,20,12))
                returned=end+20
                require(root(704)[:3]==['52','600','1'] and root(708)[:3]==['0','52','1'] and
                        root(returned,1)[:3]==['0','5001','1'],'hit recovery')
            else:
                extended+=int(brake>second+release)
                duration101=sum(running[101]['durations'])
                returned=brake+duration101
                for k in range(t+1,brake):
                    z=f32(z-speed)
                    require(root(k,1)[:3]==['100','20',str(k-second+1)] and pos(k,1)==z and
                            root(k,1)[6]==bits(speed*friction) and
                            int(root(k,1)[12])==element(running[100],k-second)+1 and
                            f'{peer}/100/20/{k-second}/100/false' in events['POST',k],'continued approach')
                require(f'{peer}/100/20/{brake-second}/100/false' in events['RUN',brake]
                        and f'{peer}/101/100/0/101/true' in events['POST',brake],'brake order')
                for k in range(brake,returned):
                    age=k-brake
                    require(f'{peer}/101/100/{age}/101/{age-duration101}/1/1/true/false' in events['EXIT',k]
                            and pos(k,1)==z and root(k,1)[6]==bits(0),'finite brake')
                require(root(returned,1)[:5]==['0','101','1','0','true'] and pos(returned,1)==z and
                        root(t+4)[:3]==['0','52','1'],'unpaid return')
            if approach is not None:
                x=approach(name,seat,steps,returned,events,root,pos,rows)
            else:
                x=pos(734,0)
                for t in range(735,801):
                    age=t-735
                    advance=step if age<steps else f32(step*drag) if age==steps else 0
                    x=f32(x+advance)
                    require(pos(t,0)==x and pos(t,1)==pos(returned,1) and
                            (t==800 or root(t)[0]==('20' if age<steps else '0')) and
                            root(t)[6]==bits(advance*drag),'recovered walk '+name)

            distance=int(f32(pos(800,1)-x)-sum(fronts))
            selected=205 if distance<threshold else 200
            near+=int(selected==205)
            require(f'{owner}/0/1/{root(800)[5]}/{root(800,1)[5]}/{fronts[0]}/{fronts[1]}/{distance}'
                    in events['RANGE',800] and f'{owner}/{selected}/{root(800)[8]}' in events['CHOICE',800],
                    'standing selector '+name)

            def standing_hit(start,role,idle_origin,chosen):
                attack=actions[role][chosen]
                idle=actions[1-role][0]
                direction=1-2*role
                a,b=(peer,owner) if role else (owner,peer)
                require(root(start,role)[:3]==[str(chosen),'0','1'],'standing X')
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
                require(root(start+age+1,role)[:3]==['0',str(chosen),'1'],'whiff did not retire')
                return None

            when=standing_hit(800,0,returned,selected)
            if when is not None:
                hits+=1
                require(not answer,'extra button')
                expected.append((when,owner,peer,16,23,13))
            else:
                misses+=1
                if answer:
                    answers+=1
                    counter=standing_hit(860,1,800+sum(actions[0][selected]['durations']),200)
                    require(counter is not None,'missing reply')
                    expected.append((counter,peer,owner,21,30,18))
            ledger=[]
            for t,a,b,g,d,r in expected:
                ledger.extend([(t,f'touch/{a}/{b}/3/1'),(t+1,f'attack/{a}/{g}'),
                               (t+1,f'damage/{b}/{d}'),(t+1,f'receive/{b}/{r}')])
            require([(t,v) for t in range(665,940) for v in events.get(('ORDER',t),[])]==ledger and
                    all(root(939,i)[0:5:4]==['0','true'] for i in (0,1)),'payment or recovery '+name)
    return (count,hits,misses,answers,near,landings,delayed,projected,extended),digest.hexdigest()


def verify(out,repeat,geometry,command,standing):
    observed,digest=audit(out,repeat,geometry,command,standing,MATRIX,CONTROLS,check_control,(0,1))
    count,hits,misses,answers,near,landings,delayed,projected,extended=observed
    require(observed==(717452,18,14,2,10,12,2,12,0) and
            digest=='4abb798ae398588825b3ac7a49d70cc6280f7d1392503087ca313a4c51fe6cb4',
            'normalized evidence drift')
    print('rows',count,'empty landings',landings,'late impacts',delayed,'ground hits',hits,
          'near',near,'misses',misses,'replies',answers,'native controls',2*len(CONTROLS),
          'sha256',digest)


def main(description,matrix,validate,extra_capture=None,ground=ground_contract):
    parser=ArgumentParser(description=description)
    for key in ('archives','engine','close','peer','out','repeat'):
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
            collect(source.resolve(),out.resolve(),matrix)
            if extra_capture:
                extra_capture(out.resolve())
    validate(args.out,args.repeat,geometry,command,ground(args.engine,args.archives,args.close))


if __name__=='__main__':
    main(__doc__,MATRIX,verify)
