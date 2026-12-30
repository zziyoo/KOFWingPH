"""Physical input only. Two independent pinned observers and source geometry."""
from pathlib import Path
from hashlib import sha256
import sys

from native_wall import (play,walk,punch,control_rows,source,require,cell,overlap,bits,f32,
                         reaction_air,PINS)
from native_active_intercept import source_contract,command_contract,SYSTEM

PLANS={
    # Approach lengths (Kyo, Krizalid), first new Forward and number of samples.
    'fresh':(50,61,518,1),'fresh-step':(50,61,519,2),
    'short':(49,60,518,3),'long':(49,60,518,4),
    'far':(50,61,520,8),'close':(50,61,520,9),
    'inside':(50,61,520,10),
}
WALL={
    # Back length after the shared walk, first new Forward and samples.
    'wall':(14,829,1),'wall-wide':(16,829,1),
    'wall-short':(16,830,2),'wall-long':(16,830,3),
    'wall-far':(14,832,7),'wall-close':(14,832,8),
    'wall-late':(17,846,4),
}
REFUSE={'early':(50,61,502,1),'command':(50,61,517,1)}


def inputs(name):
    if name in WALL:
        back,start,steps=WALL[name]
        return None,[walk(602,176),walk(602,175,1,'B'),walk(786,back,key='B'),punch(820),
                     walk(start,steps),punch(start+steps)]
    a,b,start,steps=(PLANS|REFUSE)[name]
    opening=[walk(386,a),walk(493-b,b,1),walk(480,1),walk(481,12,key='B'),walk(493,1),punch(494)]
    return opening,[walk(start,steps),punch(start+steps)]


def capture(build,out):
    require(build.is_dir() and not out.exists(),'new private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(build/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name in PLANS|WALL|REFUSE:
        opening,keys=inputs(name)
        for seat in (0,1):
            play(out,defs,name,seat,opening=opening,rest=keys,compressed=True)


def profiles(args):
    import json
    from native_wall import archive_inputs,build_ir
    source_contract(args.engine,args.archives)
    command_contract(args.peer)
    packages={sha256(p.read_bytes()).hexdigest():p for p in args.archives.glob('*.zip')}
    require(sha256(args.session.read_bytes()).hexdigest()==
            '65ef7bbd51d28bec78d9d0b71e7c46ebcafa3b60b71aa2fd18d0d34339d3efcd','wrong far profile')
    standing,_,friction=source(args.engine,args.archives,args.close)
    standing[0][1].update(reaction_air(args,packages))
    src,air,missing,_=archive_inputs(packages[PINS[0][0]],ikemen_root=args.engine,act_request='1')
    require(not missing,'missing source')
    ir=build_ir(src,air)
    result={}
    for path in (args.session,args.close):
        p=json.loads(path.read_bytes())['roots'][0]['attack']
        state=p['state']
        body,=[s for s in ir['states'] if s['number']==state]
        site=body['controllers'][p['controllerIndex']]
        fields=dict(site['entries'])
        require(site['type']=='hitdef' and site['line']==p['attackerLine'] and
                fields['attr'].replace(' ','').upper()=='S,NA' and fields['hitflag'].upper()=='MAF' and
                fields['trigger1'].replace(' ','').lower()=='time=0' and
                float(fields['ground.velocity'].split(',')[0])==p['guardVelocity'] and
                list(map(int,fields['pausetime'].split(',')))==[p['attackerPause'],p['shakeTime']]
                and int(fields['ground.slidetime'])==p['slideTime'],'unverified normal')
        result[state]=dict(p,loss=int(fields['damage'].split(',')[0]),hit=int(fields['ground.hittime']))
    program=json.loads(args.peer.read_bytes())['normalAttack']['settlement']['groundHit']['program']
    body,=[f for f in program['functions'] if f['name']=='IkSys_GetHitKnockedBack']
    branch,=[op for op in body['instructions'] if op[1]=='if' and
             op[2]==['binary','>=',['symbol','time'],['call','gethitvar',['symbol','slidetime']]]]
    mul,=branch[3]
    require(mul[1]=='velmul' and mul[2][0][0]=='x' and mul[2][0][1][0]=='number' and not branch[4],
            'unverified post-slide motion')
    return standing,result,friction,f32(float(mul[2][0][1][1]))


def verify_route(name,seat,rows,ev,root,pos,standing,profiles,friction,slide_factor,*,approach=None,turn=None,stock=0):
    tracks,fronts,threshold,speed,drag,_=standing
    owner,peer=56+seat,57-seat
    wall=name in WALL
    first=820 if wall else 494
    start,steps=approach if approach is not None else (WALL|PLANS|REFUSE)[name][-2:]
    second=start+steps
    idle_start=777 if wall else 493
    x,z=pos(first-1,0),pos(first-1,1)
    initial=(16,927,163) if wall else (stock,950,150)
    expected=[]
    for tick in range(first,940):
        key=128 if tick in (first,second) else 8>>seat if start<=tick<second else 0
        if turn and tick==start+1:key=4<<seat
        require(ev['STEP',tick][0].split()[:2]==[str(key),'0'],'physical input')
    for button in (first,second):
        if button==second:
            for t in range(start,second):
                if name=='early':
                    require(root(t,0)[:3]==['0','200','1'] and pos(t,0)==x,'still in attack at scan')
                    continue
                reverse=turn and t==start+1
                step=turn if reverse else speed
                x=f32(x+step)
                require(root(t,0)[:5]==['20','0',str(t-start+1),'21' if reverse else '20','true'] and
                        pos(t,0)==x and root(t,0)[6]==bits(step*drag) and pos(t,1)==z,'fresh stride')
            if name!='early':
                before=root(button-1,0)
                tail=f'{before[5]}/{before[6]}/false/false'
                order=[r.split()[0] for r in rows if r.split()[1]==str(button) and
                       r.split()[0] in ('BRAKE','NEG','CHOICE','ENTER')]
                require(order==['BRAKE','NEG','CHOICE','ENTER'] and
                        ev['BRAKE',button]==[f'{owner}/20/0/{steps}/{tail}'] and
                        ev['NEG',button]==[f'{owner}/0/20/0/{tail}'],'brake before -1')
            if not turn:
                require(ev['BUFFER',button]==[f'{owner}/x'] and
                        set(ev['READ',button])=={f'{owner}/x'},'old command carried')
        distance=int(f32(z-x)-sum(fronts))
        state=205 if distance<threshold else 200
        require(ev['BODY',button]==[f'{owner}/{distance}'] and
                ev['CHOICE',button]==[f'{owner}/{state}/{initial[0]}'] and
                root(button,0)[:5]==[str(state),'0','1',str(state),'false'] and
                root(button,0)[6]=='00000000' and (pos(button,0),pos(button,1))==(x,z),'selection')
        attack=tracks[0][state]
        idle=tracks[1][0]
        for age in range(sum(attack['durations'])):
            t=button+age
            i=cell(attack,age)
            j=cell(idle,t-idle_start)
            require(int(root(t,0)[12])==i+1 and int(root(t,1)[12])==j+1 and
                    (pos(t,0),pos(t,1))==(x,z),'display or displacement')
            box=overlap(attack['attack'][i],idle['hurt'][j],x,0,z)
            if box:
                require(button==second and root(t,1)[:3]==['5000','0','0'] and
                        ev['AIR',t]==[f'{owner}/{peer}/{bits(box[0])}/{bits(box[1])}'],'wrong contact')
                break
            a,b=[s.split('/') for s in ev['LEDGER',t][0].split()]
            require(('AIR',t) not in ev and a[:4]==['0']*4 and a[6:8]==['0','-1'] and
                    b[8:11]==['0','-1','0'],'miss acquired target')
        else:
            end=button+sum(attack['durations'])
            require(root(end,0)[:5]==['0',str(state),'1','0','true'],'miss recovery')
            continue
        p=profiles[state]
        loss=p['loss']
        gain,taken=(int(f32(loss*f32(scale))) for scale in (.7,.6))
        expected=[(t,f'touch/{owner}/{peer}/3/1'),(t+1,f'attack/{owner}/{gain}'),
                  (t+1,f'damage/{peer}/{loss}'),(t+1,f'receive/{peer}/{taken}')]
        pause=p['attackerPause']
        launch=t+p['shakeTime']+1
        ready=launch+p['hit']+1
        velocity=0
        offset=f32(p['guardVelocity']*f32(1.3))
        for k in range(t,ready+1):
            if k>=t+pause and abs(offset)>=1:
                if f32(z+velocity)>=600:
                    x=f32(x+min(0,f32(offset+f32(600-z))))
                offset=f32(offset*f32(.7))
            if launch<=k<ready:
                if k==launch:
                    velocity=-p['guardVelocity']
                # The last nonzero displacement is visible off the wall.
                # GetHitKnockedBack scales it before movement. Standing
                # friction and the one-unit cutoff apply after translation.
                if k-launch>=p['slideTime']:
                    velocity=f32(velocity*slide_factor)
                z=min(600,f32(z+velocity))
                velocity=f32(velocity*friction)
                if abs(velocity)<1:
                    velocity=0
            else:
                velocity=0
            require((pos(k,0),pos(k,1))==(x,z) and root(k,1)[6]==bits(-velocity if velocity else 0)
                    and root(k,0)[9]==str(max(0,pause-1-(k-t))) and
                    root(k,1)[0]==('5000' if k<launch else '5001' if k<ready else '0'),'recoil or hitstop '+str((name,seat,k,pos(k,0),pos(k,1),x,z,root(k,1)[6],bits(-velocity if velocity else 0),root(k,0)[9],root(k,1)[0])))
        require((z==600)==wall and root(ready,1)[:3]==['0','5001','1'] and
                root(button+sum(attack['durations'])+pause-1,0)[:3]==['0',str(state),'1'],'recovery')
    require([(k,v) for k in range(first,940) for v in ev.get(('ORDER',k),[])]==expected,'payment order')
    for k in range(first,940):
        pay=bool(expected and k>expected[0][0])
        amounts=(initial[0]+gain,initial[1]-loss,initial[2]+taken) if pay else initial
        require(root(k,0)[8]==str(amounts[0]) and root(k,1)[7:9]==list(map(str,amounts[1:])),
                'lost or repeated payment')
    require(all(root(939,role)[0:5:4]==['0','true'] for role in (0,1)),'incomplete recovery')
    return int(bool(expected))


def verify(args):
    builds=[(d/'Opening.test').read_bytes() for d in (args.out,args.repeat)]
    require(args.out.resolve()!=args.repeat.resolve() and builds[0]!=builds[1] and
            all(sha256((d/'data/system.zss').read_bytes()).hexdigest()==SYSTEM
                for d in (args.out,args.repeat)),'independent observers required')
    contract=profiles(args)
    digest=sha256()
    count=hits=misses=controls=0
    for seat in (0,1):
        for name in PLANS|WALL|REFUSE:
            data=control_rows(args.out,args.repeat,name,seat)
            digest.update(('\n'.join(data[0])+'\n').encode())
            count+=len(data[0])
            hit=verify_route(name,seat,*data,*contract)
            if name in REFUSE:
                require(hit==int(name=='command'),'changed excluded control')
                controls+=1
            else:
                hits+=hit
                misses+=2-hit
    require((count,hits,misses,controls)==(441130,24,32,4) and
            digest.hexdigest()=='1a3af32b0c401d4c35cfc11bc4b14471f631b55a953cd85dd7226b8848154e49',
            'different after-whiff evidence')
    print('rows',count,'hits',hits,'misses',misses,'excluded',controls,'SHA256',digest.hexdigest())


if __name__=='__main__':
    from argparse import ArgumentParser
    parser=ArgumentParser(description=__doc__)
    for key in ('archives','engine','close','session','peer','out','repeat'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--source',type=Path,nargs=2,help='two private Q193 builds')
    args=parser.parse_args()
    if args.source:
        for build,out in zip(args.source,(args.out,args.repeat)):
            require(not any(out.resolve().is_relative_to(p.resolve()) for p in
                            (Path(__file__).resolve().parents[2],args.archives,args.engine)),
                    'private destination required')
            capture(build.resolve(),out.resolve())
    verify(args)
