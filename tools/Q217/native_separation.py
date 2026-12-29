"""Dual-seat measurements of an overlapping advance and retreat after pursuit."""
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q215'))
from native_push_recheck import (walk,punch,play,require,control_rows,check_push,
                                 cell,source,number,bits,overlap,f32)

# First held Back, and physical duration. No positions, branch or state inputs.
CASES={'split':(749,20),'early':(748,18),'late':(750,19),
       'near':(749,9),'far':(749,10),'edge':(749,15),'outside':(749,17),'limit':(749,18)}


def capture(build,out):
    require(build.is_dir() and not out.exists(),'new private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(build/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name,(start,length) in CASES.items():
        keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),
              walk(662,1,key='B'),walk(665,1,key='B'),punch(665,1),punch(684),
              walk(682,1,1),walk(689,11,1),walk(735,15),
              walk(start,length,1,'B'),punch(800)]
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys)

def verify(args):
    import json
    from native_active_intercept import source_contract,command_contract,SYSTEM
    out,repeat=args.out,args.repeat
    require(out.resolve()!=repeat.resolve() and
            (out/'Opening.test').read_bytes()!=(repeat/'Opening.test').read_bytes(),
            'independent original observers required')
    for folder in (out,repeat):
        require(sha256((folder/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'wrong system')
    source_contract(args.engine,args.archives)
    command_contract(args.peer)
    standing,back,friction=source(args.engine,args.archives,args.close)
    actions,fronts,threshold,step,drag,_=standing
    state,=[s for s in json.loads(args.peer.read_bytes())['states'] if s['state']==0]
    stop,=[c for c in state['controllers'] if c['kind']=='velset' and 'x' in c['effect']]
    previous=stop['groups'][2][0]
    require(not stop['all'] and stop['effect']=={'x':0} and previous['value']=='||' and
            all(e['value']=='=' and e['args'][0]['value']=='prevstateno' for e in previous['args'])
            and [e['args'][1]['value'] for e in previous['args']]==['20','21'],'unproved walk exit')
    count=pushes=near=hits=0
    digest=sha256()
    for seat in (0,1):
        before=control_rows(*args.prior,'separate',seat)[0]
        for name,(start,length) in CASES.items():
            rows,events,root,pos=control_rows(out,repeat,name,seat)
            count+=len(rows)
            digest.update(('\n'.join(rows)+'\n').encode())
            def prefix(data):
                return [r for r in data if int(r.split(' ',2)[1])<min(start,749)]
            require(prefix(before)==prefix(rows) and (name!='split' or before==rows),
                    'different Q215 opening or pursuit')
            owner,peer=56+seat,57-seat
            end=start+length
            x,z=pos(734,0),pos(734,1)
            idle_start=735-int(root(734,1)[2])
            for t in range(735,800):
                walking=t<750
                withdrawing=start<=t<end
                keys=[str((8>>seat) if held else 0) for held in (walking,withdrawing)]
                require(events['STEP',t][0].split()[:2]==keys,'physical key drift')
                advance=step if walking else f32(step*drag) if t==750 else 0
                x=f32(x+advance)
                if withdrawing:
                    z=f32(z-back)
                hurt=[]
                for role in (0,1):
                    held=withdrawing if role else walking
                    anim=20+role if held else 0
                    state=20 if held else 0
                    if role:
                        age=t-(idle_start if t<start else start if held else end)
                        prev=101 if t<start else 20-state
                    else:
                        age=t-(735 if held else 750)
                        prev=20-state
                    track=actions[role][anim]
                    i=cell(track,age)
                    actor=peer if role else owner
                    incoming=int(root(t-1,role)[3])
                    line=f'{actor}/{state}/{prev}/{age}'
                    require(root(t,role)[:5]==[str(state),str(prev),str(age+1),str(anim),'true'] and
                            int(root(t,role)[10])==(1-2*seat)*(1-2*role) and int(root(t,role)[12])==i+1 and
                            all(f'{line}/{incoming}/true' in events[tag,t] for tag in ('PRE','RUN')) and
                            f'{line}/{anim}/true' in events['POST',t],'action phase '+str((name,t,role)))
                    hurt.append(track['hurt'][i])
                x,z=check_push(seat,t,events,x,z,fronts,*hurt)
                require(pos(t,0)==x and pos(t,1)==z and root(t,0)[6]==bits(advance*drag) and
                        root(t,1)[6]==bits(back*friction if withdrawing else 0),
                        'ground displacement '+str((name,t)))
            shoves=[k for tag,k in events if tag=='PUSH']
            require(shoves==[747,748,749],'unexpected push interval')
            pushes+=len(shoves)
            distance=int(f32(z-x)-sum(fronts))
            selected=205 if distance<threshold else 200
            near+=int(selected==205)
            require(pos(800,0)==x and pos(800,1)==z and events['STEP',800][0].split()[:2]==['128','0'] and
                    f'{owner}/0/1/{root(800,0)[5]}/{root(800,1)[5]}/{fronts[0]}/{fronts[1]}/{distance}'
                    in events['RANGE',800] and f'{owner}/{selected}/41' in events['CHOICE',800] and
                    root(800,0)[:5]==[str(selected),'0','1',str(selected),'false'],'wrong selection')
            attack=actions[0][selected]
            idle=actions[1][0]
            expect=[]
            for age in range(sum(attack['durations'])):
                t=800+age
                i,j=cell(attack,age),cell(idle,t-end)
                require(int(root(t,0)[12])==i+1 and int(root(t,1)[12])==j+1,'attack clock')
                hit=overlap(attack['attack'][i],idle['hurt'][j],x,0,z)
                if hit:
                    hits+=1
                    require(root(t,1)[:3]==['5000','0','0'] and
                            events['AIR',t]==[f'{owner}/{peer}/{bits(hit[0])}/{bits(hit[1])}'],
                            'unproven overlap')
                    expect=[(t,f'touch/{owner}/{peer}/3/1'),(t+1,f'attack/{owner}/16'),
                            (t+1,f'damage/{peer}/23'),(t+1,f'receive/{peer}/13')]
                    break
                require(('AIR',t) not in events,'false connection')
            require([(t,row) for t in range(735,940) for row in events.get(('ORDER',t),[])]==expect,
                    'payment drift')
            recovered=next(t for t in range(801,940) if all(root(t,r)[0:5:4]==['0','true'] for r in (0,1)))
            require(recovered==(824 if expect else 808) and
                    root(939,0)[7:9]==['970','57' if expect else '41'] and
                    root(939,1)[7:9]==(['904','205'] if expect else ['927','192']),'recovery drift')
    require((count,pushes,near,hits)==(220816,48,2,10) and
            digest.hexdigest()=='ecb92a07d8b0e6cc26d622dbb6f19f63cd0e560d7a153e37d555e11616c63044',
            'native separation evidence drift')
    print('rows',count,'pushes',pushes,'near',near,'hits',hits,'misses',len(CASES)*2-hits,
          'SHA256',digest.hexdigest())


if __name__=='__main__':
    from argparse import ArgumentParser
    parser=ArgumentParser(description=__doc__)
    for key in ('archives','engine','close','peer','out','repeat'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--prior',type=Path,nargs=2,required=True,help='existing private Q215 observations')
    parser.add_argument('--source',type=Path,nargs=2,help='independent private Q193 builds')
    args=parser.parse_args()
    if args.source:
        for build,out in zip(args.source,(args.out,args.repeat)):
            require(not any(out.resolve().is_relative_to(p.resolve()) for p in
                            (Path(__file__).resolve().parents[2],args.archives,args.engine)),
                    'private destination required')
            capture(build.resolve(),out.resolve())
    verify(args)
