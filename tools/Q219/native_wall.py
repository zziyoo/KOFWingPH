"""Observe real grounded screen-bound walks, push transfer and reselection."""
from pathlib import Path
from hashlib import sha256
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q215'))
from native_push_recheck import (walk,punch,play,require,control_rows,check_push,source,
                                 cell,bits,f32,overlap,PINS,archive_inputs,build_ir,tracks,section)

# Number of physical walk samples, subsequent Back samples, X sample.
CASES={'pin':(320,0,930),'stop':(210,0,888),'short':(177,0,888),
       'leave':(210,5,888),'far':(210,9,888),'edge':(210,14,888),
       'miss':(210,15,888),'away':(210,20,888)}


# Physical lengths of forward, opposing Back and the subsequent retreat.
# Keep the frozen opening, including the simultaneous Down and X.
PARTIAL={'brake':(177,174,6),'near':(179,172,6),'far':(178,173,6),
         'repin':(177,175,6),'touch':(177,174,13),'whiff':(177,174,14),
         'stop':(177,174,0),'stride':(178,174,6)}
EXCLUDED={'free':(176,175,6),'early':(180,171,6)}


def capture(build,out,partial=False):
    require(build.is_dir() and not out.exists(),'new private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(build/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    matrix=PARTIAL|EXCLUDED if partial else CASES
    for name,plan in matrix.items():
        if partial:
            length,other,away=plan
            button=888
        else:
            length,away,button=plan
            other=length
        keys=[walk(602,length),walk(602,other,1,'B'),punch(button)]
        if away:
            keys.append(walk(602+length+8,away,key='B'))
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys,compressed=partial)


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
    packages={sha256(p.read_bytes()).hexdigest():p for p in args.archives.glob('*.zip')}
    src,air,missing,_=archive_inputs(packages[PINS[0][0]],ikemen_root=args.engine,act_request='1')
    require(not missing,'missing retreat source')
    ir=build_ir(src,air)
    actions[0][21],=tracks(ir,src,(21,))
    retreat=f32(float(section(ir,'velocity')['walk.back']))
    require(sha256(args.session.read_bytes()).hexdigest()==
            '65ef7bbd51d28bec78d9d0b71e7c46ebcafa3b60b71aa2fd18d0d34339d3efcd','wrong session')
    profiles={data['state']:data for data in
              (json.loads(f.read_bytes())['roots'][0]['attack'] for f in (args.close,args.session))}
    count=pushes=near=hits=recovered=0
    shared=limited=pinned=0
    matrix=PARTIAL|EXCLUDED if args.partial else CASES
    digest=sha256()
    for seat in (0,1):
        frozen=control_rows(*args.prior,'wall',seat)[0]
        for name,plan in matrix.items():
            if args.partial:
                length,other,away=plan
                button=888
            else:
                length,away,button=plan
                other=length
            peer_end=602+other
            rows,events,root,pos=control_rows(out,repeat,name,seat)
            count+=len(rows)
            digest.update(('\n'.join(rows)+'\n').encode())
            owner,peer=56+seat,57-seat
            end=602+length
            start=end+8
            lift=start+away if away else end
            def prefix(data):
                return [r for r in data if int(r.split(' ',2)[1])<peer_end]
            require(prefix(rows)==prefix(frozen) and (name!='pin' or rows==frozen),'different Q215 prefix')
            require(events['STEP',590][0].split()[:2]==['0','130'] and
                    f'{peer}/10/0/0/0/true' in events['PRE',590] and
                    f'{peer}/10/0/0/10/true' in events['RUN',590] and
                    f'{peer}/12/10/0/10/true' in events['PRE',591] and
                    f'{peer}/12/10/0/12/true' in events['RUN',591] and
                    f'{peer}/12/10/2/12/true' in events['RUN',593] and
                    f'{peer}/0/12/0/0/true' in events['POST',593],'posture phase')
            x,z=pos(601,0),pos(601,1)
            split=[]
            for t in range(602,button):
                held=t<end
                withdrawing=t<peer_end
                leaving=start<=t<lift
                keys=[str(8>>seat if held else 4<<seat if leaving else 0),str(8>>seat if withdrawing else 0)]
                require(events['STEP',t][0].split()[:2]==keys,'input edge '+str(t))
                advance=step if held else f32(step*drag) if t==end else retreat if leaving else (
                    f32(retreat*drag) if t==lift else 0)
                x=f32(x+advance)
                if withdrawing:
                    z=min(600,f32(z-back))
                hurts=[]
                for role in (0,1):
                    actor=peer if role else owner
                    moving=withdrawing if role else held
                    anim=20+role if moving else 21 if leaving and not role else 0
                    state=20 if anim else 0
                    epoch=peer_end if role else end if t<start or not away else start if leaving else lift
                    age=t-(602 if moving else epoch)
                    track=actions[role][anim]
                    i=cell(track,age)
                    incoming=int(root(t-1,role)[3])
                    line=f'{actor}/{state}/{20-state}/{age}'
                    require(root(t,role)[:5]==[str(state),str(20-state),str(age+1),str(anim),'true'] and
                            int(root(t,role)[10])==(1-2*seat)*(1-2*role) and int(root(t,role)[12])==i+1 and
                            all(f'{line}/{incoming}/true' in events[tag,t] for tag in ('PRE','RUN')) and
                            f'{line}/{anim}/true' in events['POST',t],'motion phase '+str((name,t,role)))
                    hurts.append(track['hurt'][i])
                before=x,z
                x,z=check_push(seat,t,events,x,z,fronts,*hurts,limit=600)
                if ('PUSH',t) in events:
                    a,b=before
                    width=f32(f32(a+fronts[0])-f32(b-fronts[1]))
                    travel=f32(z-b)
                    if b==600:
                        pinned+=1
                    elif f32(travel+f32(.0001))<f32(width*.5):
                        require(z==600 and travel>0 and x==f32(a-width),'wrong free-side transfer')
                        limited+=1
                        split.append(t)
                    else:
                        shared+=1
                require(pos(t,0)==x and pos(t,1)==z and root(t,0)[6]==bits(advance*drag) and
                        root(t,1)[6]==bits(back*friction if withdrawing else 0),'displacement '+str((name,t)))
            shoves=[k for tag,k in events if tag=='PUSH']
            if args.partial:
                require(shoves and shoves==list(range(shoves[0],end+1)) and shoves[0]>=peer_end,
                        'not a continuous ground push')
                if name=='free':
                    require(not split and z<600,'expected unconstrained stop')
                else:
                    require(len(split)==1 and split[0] in (end-1,end) and z==600,'partial stop')
            else:
                require(shoves==list(range(778,end+1)) and z==600,'wrong push interval')
            pushes+=len(shoves)
            distance=int(f32(z-x)-sum(fronts))
            selected=205 if distance<threshold else 200
            near+=int(selected==205)
            require(pos(button,0)==x and pos(button,1)==z and
                    events['STEP',button][0].split()[:2]==['128','0'] and
                    f'{owner}/0/1/{root(button,0)[5]}/{root(button,1)[5]}/{fronts[0]}/{fronts[1]}/{distance}'
                    in events['RANGE',button] and f'{owner}/{selected}/16' in events['CHOICE',button] and
                    root(button,0)[:5]==[str(selected),'0','1',str(selected),'false'],'selection')
            attack=actions[0][selected]
            idle=actions[1][0]
            expect=[]
            for age in range(sum(attack['durations'])):
                t=button+age
                i,j=cell(attack,age),cell(idle,t-peer_end)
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
            require([(t,row) for t in range(590,940) for row in events.get(('ORDER',t),[])]==expect,
                    'payment drift')
            profile=profiles[selected]
            offset=f32(profile['guardVelocity']*f32(1.3))
            for t in range(button,940):
                if expect and t>=expect[0][0]+profile['attackerPause'] and abs(offset)>=1:
                    if z==600:
                        x=f32(x+offset)
                    offset=f32(offset*f32(.7))
                if name=='free' and t==button+13:
                    # Negative control only. First 5001 slide reaches the wall.
                    require(root(t,1)[:3]==['5001','5000','1'] and z<600,'late wall entry')
                    z=600
                require(pos(t,0)==x and pos(t,1)==z,'recoil '+str((name,t)))
            ready=next((t for t in range(button+1,940)
                        if all(root(t,r)[0:5:4]==['0','true'] for r in (0,1))),None)
            recovered+=int(ready is not None)
            require(ready==(None if name=='pin' else button+(24 if expect else 8)) and
                    root(939,0)[7:9]==['1000','32' if expect else '16'] and
                    root(939,1)[7:9]==(['904','176'] if expect else ['927','163']),'recovery')
    if args.partial:
        require((count,pushes,near,hits,recovered)==(275946,80,12,18,20) and
                (shared,limited,pinned)==(58,18,4) and
                digest.hexdigest()=='d2b3dab5990c150f6689e51808ca9f0373e5b0b6889d483bacc238940aa92654',
                'partial wall evidence drift')
        print('shared',shared,'partial',limited,'pinned',pinned,'control seats',len(EXCLUDED)*2)
    else:
        require((count,pushes,near,hits,recovered)==(221356,714,8,10,14) and
                digest.hexdigest()=='5fbdfbdf5222d3848200df22340fe8e27a92863784fa78216e78842614a443a2',
                'native wall evidence drift')
    print('rows',count,'pushes',pushes,'near',near,'hits',hits,'misses',len(matrix)*2-hits,
          'recovered',recovered,'SHA256',digest.hexdigest())


if __name__=='__main__':
    from argparse import ArgumentParser
    parser=ArgumentParser(description=__doc__)
    for key in ('archives','engine','close','session','peer','out','repeat'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--prior',type=Path,nargs=2,required=True,help='existing private Q215 observations')
    parser.add_argument('--source',type=Path,nargs=2,help='independent private Q193 builds')
    parser.add_argument('--partial',action='store_true',help='early release, compressed private traces')
    args=parser.parse_args()
    if args.source:
        for build,out in zip(args.source,(args.out,args.repeat)):
            require(not any(out.resolve().is_relative_to(p.resolve()) for p in
                            (Path(__file__).resolve().parents[2],args.archives,args.engine)),
                    'private destination required')
            capture(build.resolve(),out.resolve(),args.partial)
    verify(args)
