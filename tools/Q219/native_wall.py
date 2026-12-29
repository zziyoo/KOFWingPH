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


# Source walk durations, withdrawal lengths, later physical X samples.
LATE={'free':(176,175,6,(888,)), 'repeat':(176,175,6,(888,913)),
      'slide':(175,174,0,(888,914)), 'reach':(177,172,7,(888,914)),
      'edge':(176,172,9,(888,914)), 'delay':(175,172,0,(888,915)),
      'cut':(174,172,6,(888,914)), 'expire':(173,172,7,(888,915)),
      'away':(175,173,13,(888,914)), 'miss':(176,175,14,(888,)),
      'chain':(175,174,0,(820,850,880,913)), 'series':(174,173,6,(840,876,913))}
EARLY={'locked':(176,175,6,(888,903)), 'recovering':(176,175,6,(888,911))}


# X at different phases of the previous 5001. Only physical inputs.
OVERLAP={'recovering':(176,175,6,(888,911)), 'same':(176,175,6,(888,912)),
         'edge':(176,175,6,(888,910)), 'near':(175,174,0,(888,911)),
         'far':(177,172,7,(888,911)), 'slide':(175,172,0,(888,912)),
         'whiff':(175,173,13,(888,911)), 'late-miss':(175,173,13,(888,912)),
         'repeated':(175,174,0,(820,843,866,889)), 'mixed':(174,173,6,(840,864,887)),
         'early-hit':(175,174,0,(888,910)), 'early-miss':(175,173,13,(888,910))}
BOUNDARY={'locked':(176,175,6,(888,903)), 'unlock':(176,175,6,(888,904)),
          'first':(176,175,6,(888,905)), 'before':(176,175,6,(888,909))}

INTERRUPT={
    'first':(176,175,6,(888,905)), 'before':(176,175,6,(888,909)),
    'wrap':(176,175,6,(888,906)), 'switch':(176,175,6,(888,907)),
    'brake':(176,175,6,(888,908)), 'near':(175,174,0,(888,905)),
    'near-end':(175,174,0,(888,909)), 'far':(177,172,7,(888,905)),
    'gap':(175,173,13,(888,905)), 'gap-end':(175,173,13,(888,909)),
    'chain':(175,174,0,(820,837,854,871)),
    'mixed':(174,173,6,(840,859,878)),
    'locked':(176,175,6,(888,903)), 'unlock':(176,175,6,(888,904)),
    'outside':(176,175,6,(820,837,854,871))
}

WHIFF={
    'outside':INTERRUPT['outside'],
    'four-hit':(175,174,1,(820,837,854,871)),
    'four-end':(175,174,1,(820,837,854,875)),
    'edge-hit':(176,172,7,(820,837,854)),
    'edge-miss':(175,172,7,(820,837,854)),
    'end-hit':(176,172,7,(820,837,858)),
    'end-miss':(175,172,7,(820,837,858)),
    **{'phase'+str(offset):(175,174,2,(820,837,854,871+offset)) for offset in range(5)}
}

def cases(partial,late,overlapping,interrupt,whiff):
    if whiff:
        return WHIFF
    if interrupt:
        return INTERRUPT
    if overlapping:
        return OVERLAP|BOUNDARY
    if late:
        return LATE|EARLY
    return PARTIAL|EXCLUDED if partial else CASES


def capture(build,out,partial=False,late=False,overlapping=False,interrupt=False,whiff=False):
    require(build.is_dir() and not out.exists(),'new private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(build/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    matrix=cases(partial,late,overlapping,interrupt,whiff)
    late=late or overlapping or interrupt or whiff
    for name,plan in matrix.items():
        if late:
            length,other,away,buttons=plan
            button=buttons[0]
        elif partial:
            length,other,away=plan
            button=888
        else:
            length,away,button=plan
            other=length
        keys=[walk(602,length),walk(602,other,1,'B'),punch(button)]
        if late:
            keys.extend(punch(t) for t in buttons[1:])
        if away:
            keys.append(walk(602+length+8,away,key='B'))
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys,compressed=partial or late)


def check_interruption(buttons,seat,events,root,actions,threshold,profiles):
    # Observer-only negative. No idle geometry is used for a 5001 target.
    owner,peer=56+seat,57-seat
    expected=[]
    near=0
    for i,button in enumerate(buttons):
        distance=int(events['RANGE',button][0].split('/')[-1])
        state=205 if distance<threshold else 200
        near+=int(state==205)
        require(events['CHOICE',button]==[f'{owner}/{state}/{16+16*i}'] and
                root(button-1,0)[0:5:4]==['0','true'] and
                root(button-1,1)[0]==('5001' if i else '0'),'wrong interrupt selection')
        attack=actions[0][state]
        active=next(j for j,row in enumerate(attack['attack']) if row)
        t=button+sum(attack['durations'][:active])
        prior='5001' if i else '0'
        require(events['AIR',t][0].startswith(f'{owner}/{peer}/') and
                any(line.startswith(f'{peer}/{prior}/') for line in events['POST',t]) and
                root(t,1)[:3]==['5000',prior,'0'] and int(root(t,0)[9])==profiles[state]['attackerPause']-1,
                'missing direct re-hit')
        loss=profiles[state]['loss']
        expected.extend([(t,f'touch/{owner}/{peer}/3/1'),(t+1,f'attack/{owner}/16'),
                         (t+1,f'damage/{peer}/{loss}'),(t+1,f'receive/{peer}/13')])
    require([(t,row) for t in range(590,940) for row in events.get(('ORDER',t),[])]==expected
            and root(939,1)[7:9]==['881','189'] and root(939,0)[8]=='48' and
            all(root(939,j)[0:5:4]==['0','true'] for j in (0,1)),'interruption payment')
    return near,len(buttons),0


def check_late(name,buttons,seat,events,root,pos,x,z,peer_end,actions,fronts,threshold,profiles,friction,
               overlapping=False):
    owner,peer=56+seat,57-seat
    expected=[]
    idle_start=peer_end
    ready=0
    near=hits=misses=0
    damage=power=received=0
    for t in range(buttons[0],940):
        require(events['STEP',t][0].split()[:2]==['128' if t in buttons else '0','0'],'late input')
    if overlapping and name in ('first','before'):
        return check_interruption(buttons,seat,events,root,actions,threshold,profiles)
    for button in buttons:
        if button<=ready:
            require((name in EARLY or overlapping) and root(button-1,1)[0]=='5001','unexpected interrupted return')
            if name in ('locked','unlock'):
                require(root(button-1,0)[0]=='205' and ('CHOICE',button) not in events,'active X')
                continue
            require(root(button-1,0)[0:5:4]==['0','true'] and
                    f'{owner}/x' in events['BUFFER',button] and f'{owner}/x' in events['READ',button]
                    and events['PRE',button][0].startswith(f'{owner}/0/') and
                    events['PRE',button][1].startswith(f'{peer}/5001/'),'early X')
            for k in range(button,ready):
                first,other=events['LEDGER',k][0].split()
                require(first.startswith('0/0/0/0/') and first.split('/')[6:8]==['1',str(peer)]
                        and other.split('/')[8:10]==['1',str(owner)] and ('ORDER',k) not in events,
                        'old target must remain without crediting the new attack')
        distance=int(f32(z-x)-sum(fronts))
        selected=205 if distance<threshold else 200
        near+=int(selected==205)
        state=5001 if button<=ready else 0
        require(x==pos(button,0) and z==pos(button,1) and
                f'{owner}/{state}/1/{root(button,0)[5]}/{root(button,1)[5]}/{fronts[0]}/{fronts[1]}/{distance}'
                in events['RANGE',button] and events['CHOICE',button]==[f'{owner}/{selected}/{16+power}'] and
                root(button,0)[:5]==[str(selected),'0','1',str(selected),'false'],'late selection')
        attack=actions[0][selected]
        idle=actions[1][0]
        duration=sum(attack['durations'])
        for age in range(duration):
            t=button+age
            i=cell(attack,age)
            require(int(root(t,0)[12])==i+1,'attack AIR')
            if t<idle_start:
                require(not attack['attack'][i],'unproved active box on recovering target')
                continue
            j=cell(idle,t-idle_start)
            require(int(root(t,1)[12])==j+1,'receiver AIR')
            box=overlap(attack['attack'][i],idle['hurt'][j],x,0,z)
            if box:
                require(root(t,1)[:3]==['5000','0','0'] and
                        events['AIR',t]==[f'{owner}/{peer}/{bits(box[0])}/{bits(box[1])}'],'late overlap')
                break
            require(('AIR',t) not in events,'phantom touch')
        else:
            misses+=1
            ready=button+duration
            require(all(pos(t,0)==x and pos(t,1)==z for t in range(button,940)),'whiff displacement')
            continue
        profile=profiles[selected]
        hit=t
        hits+=1
        loss=profile['loss']
        gain,taken=(int(f32(loss*f32(mul))) for mul in (.7,.6))
        expected.extend([(t,f'touch/{owner}/{peer}/3/1'),(t+1,f'attack/{owner}/{gain}'),
                         (t+1,f'damage/{peer}/{loss}'),(t+1,f'receive/{peer}/{taken}')])
        pause=profile['attackerPause']
        launch=t+profile['shakeTime']+1
        ready=launch+profile['authoredHit']+1
        idle_start=ready
        velocity=0
        offset=f32(profile['guardVelocity']*f32(1.3))
        for t in range(hit,ready+1):
            if t==hit+1:
                damage+=loss
                power+=gain
                received+=taken
            # checkCornerPush uses pre-action position and velocity. The
            # first velocity from 5001 is installed later in this slot.
            if t>=hit+pause and abs(offset)>=1:
                if f32(z+velocity)>=600:
                    x=f32(x+min(0,f32(offset+f32(600-z))))
                offset=f32(offset*f32(.7))
            if launch<=t<launch+profile['slideTime']:
                if t==launch:
                    velocity=-profile['guardVelocity']
                z=min(600,f32(z+velocity))
                velocity=f32(velocity*friction)
            else:
                velocity=0
            require((pos(t,0),pos(t,1))==(x,z) and root(t,1)[6]==bits(-velocity if velocity else 0),
                    'slide clock '+str((name,seat,t)))
            if overlapping and t==ready and ('AIR',t) in events:
                # The actual return is observable after actionRun, before
                # the next collision replaces the state in STEP.
                require(root(t,1)[:4]==['5000','0','0','0'] and
                        root(t,1)[7:9]==[str(927-damage),str(163+received)],'early re-payment')
                continue
            require(root(t,1)[0]==('5000' if t<launch else '5001' if t<ready else '0') and
                    root(t,0)[7:10]==['1000',str(16+power),str(max(0,pause-1-(t-hit)))] and
                    root(t,1)[7:10]==[str(927-damage),str(163+received),'0'],'recovery or payment')
        require(z==600 and f'{peer}/0/5001/0/0/true' in events['POST',ready] and
                (overlapping or name=='recovering' or root(ready,0)[0:5:4]==['0','true']),'late recovery')
    require([(t,row) for t in range(590,940) for row in events.get(('ORDER',t),[])]==expected,
            'late payment order')
    require(all(root(t,role)[0:5:4]==['0','true'] for role in (0,1) for t in range(ready,940)) and
            root(939,1)[7:9]==[str(927-damage),str(163+received)],'final control')
    return near,hits,misses


def reaction_air(args,packages):
    """Export geometry exclusively from the pinned peer archive, never from STEP."""
    import json
    archive,pin=PINS[1]
    src,air,missing,_=archive_inputs(packages[archive],ikemen_root=args.engine,act_request='1')
    peer=args.peer.read_bytes()
    owner=json.loads(peer)
    require(not missing and sha256(peer).hexdigest()==pin and owner['archiveSha256']==archive and
            sha256(air.encode()).hexdigest()==owner['airSha256'],'wrong reaction AIR owner')
    program=owner['normalAttack']['settlement']['groundHit']['program']
    clocks={a['action']:a['durations'] for a in program['animations']}
    body=tracks(build_ir(src,air),src,(5000,5005))
    for track in body:
        require(clocks[track['action']]==track['durations'] and all(track['hurt']) and
                not any(track['attack']) and not track['missing'],'receiver body or sprite mismatch')
    data=json.dumps(dict(owner=archive,air=owner['airSha256'],tracks=body),
                    sort_keys=True,separators=(',',':')).encode()
    require(sha256(data).hexdigest()=='5614782b63e7bb378ea5263fd79fff4af39ab4be4c10700e858894df1d9e3d88',
            'different reaction product')
    for folder in (args.out,args.repeat):
        path=folder/'reaction.json'
        if args.source:
            with path.open('xb') as f:
                f.write(data)
        require(path.read_bytes()==data,'unverified private reaction product')
    return {row['action']:row for row in body}


def check_slots(rows,buttons,events,root):
    # The receiver may change animation in its slot. Keep evidence that both
    # slots precede collision and that the two power writes straddle the
    # receiver's slot on the next tick. Inspect actual fired events only.
    phases={}
    for row in rows:
        key,t,*_=row.split(' ',2)
        if key in ('PRE','POST','ORDER','AIR','STEP'):
            phases.setdefault(int(t),[]).append(key)
    for t,order in phases.items():
        if t<buttons[0] or 'AIR' not in order or root(t,1)[1]!='5001':
            continue
        require(order==['PRE','POST','PRE','POST','AIR','ORDER','STEP'] and
                phases[t+1]==['PRE','POST','ORDER','PRE','POST','ORDER','ORDER','STEP'] and
                root(t+1,1)[6]=='00000000' and events['LEDGER',t][0].split()[1].split('/')[5]=='false',
                're-hit slot order or feedback')


def check_whiff(owner,peer,button,launch,ready,hits,events,root,pos,x,z,actions,attack,state):
    # Reconstruct the remaining attack from its AIR, including the part
    # against idle hurt boxes if 5001 returns during the active window.
    end=button+sum(attack['durations'])
    require(launch<button<ready<end and hits>0,'unknown recovery interval')
    for k in range(button,end):
        i=cell(attack,k-button)
        if k<ready:
            age=k-launch
            split=sum(actions[1][5000]['durations'])
            anim=5000 if age<split else 5005
            tick=age if anim==5000 else age-split
            j=int(tick>=actions[1][anim]['durations'][0])
            body=f'{peer}/5001/5000/{age}/{anim}/false'
        else:
            anim=0
            j=cell(actions[1][anim],k-ready)
            body=f'{peer}/0/5001/{k-ready}/0/true'
        require(events['POST',k]==[f'{owner}/{state}/0/{k-button}/{state}/false',body] and
                (pos(k,0),pos(k,1))==(x,z) and root(k,0)[12]==str(i+1) and root(k,1)[12]==str(j+1) and
                not overlap(attack['attack'][i],actions[1][anim]['hurt'][j],x,0,z) and
                not any((tag,k) in events for tag in ('AIR','ORDER')),'unverified trailing element')
        a,b=[row.split('/') for row in events['LEDGER',k][0].split()]
        require(a[:4]==['0']*4 and a[6:8]==(['1',str(peer)] if k<ready else ['0','-1']) and
                b[8:10]==(['1',str(owner)] if k<ready else ['0','-1']) and
                b[10:12]==['0',str(hits)],'wrong target retirement or damage')
    require(root(ready,1)[:3]==['0','5001','1'] and root(end,0)[:3]==['0',str(state),'1'],
            'independent returns')
    return end


def direct_hits(name,buttons,seat,events,root,pos,x,z,peer_end,actions,fronts,threshold,profiles,friction,
                whiff=False):
    owner,peer=56+seat,57-seat
    expected=[]
    near=hits=damage=power=received=0
    misses=0
    for t in range(buttons[0],940):
        require(events['STEP',t][0].split()[:2]==['128' if t in buttons else '0','0'],'physical X')
    for button in buttons:
        if hits and name in ('locked','unlock'):
            require(root(button-1,0)[0]=='205' and ('CHOICE',button) not in events,'locked input')
            continue
        prior=5001 if hits else 0
        distance=int(f32(z-x)-sum(fronts))
        state=205 if distance<threshold else 200
        near+=int(state==205)
        require((pos(button,0),pos(button,1))==(x,z) and root(button-1,0)[0:5:4]==['0','true'] and
                root(button-1,1)[0]==str(prior) and f'{owner}/x' in events['READ',button] and
                f'{owner}/x' in events['BUFFER',button] and
                events['RANGE',button]==[f'{owner}/{prior}/1/{root(button,0)[5]}/{root(button,1)[5]}/{fronts[0]}/{fronts[1]}/{distance}'] and
                events['CHOICE',button]==[f'{owner}/{state}/{16+power}'],'reaction selection')
        attack=actions[0][state]
        index=next(i for i,row in enumerate(attack['attack']) if row)
        t=button+sum(attack['durations'][:index])
        if hits:
            for k in range(button,t):
                a,b=events['LEDGER',k][0].split()
                require(a.split('/')[:4]==['0']*4 and a.split('/')[6:8]==['1',str(peer)] and
                        b.split('/')[8:10]==['1',str(owner)] and ('ORDER',k) not in events,'target transfer')
            # Read the actual receiver after its actionRun, before the contact
            # changes state. Verify that draw element against its source clock.
            age=t-launch
            anim=5000 if age<sum(actions[1][5000]['durations']) else 5005
            tick=age if anim==5000 else age-sum(actions[1][5000]['durations'])
            require(0<=age and t<ready and events['POST',t]==[
                    f'{owner}/{state}/0/{t-button}/{state}/false',
                    f'{peer}/5001/5000/{age}/{anim}/false'],'action priority or receiver exit')
        else:
            anim=0
            tick=t-peer_end
        target=actions[1][anim]
        j=cell(target,tick) if anim==0 else 0 if tick<target['durations'][0] else 1
        box=overlap(attack['attack'][index],target['hurt'][j],x,0,z)
        if not box:
            if whiff:
                require(button==buttons[-1] and hits>0,'unexpected earlier miss')
                ready=check_whiff(owner,peer,button,launch,ready,hits,events,root,pos,x,z,actions,attack,state)
                misses+=1
                continue
            require(name=='outside' and button==buttons[-1] and
                    all(('AIR',k) not in events for k in range(button,940)) and
                    root(ready,1)[:3]==['0','5001','1'] and
                    root(ready,0)[0]==str(state) and root(ready+1,0)[0]=='0','unproved miss')
            ready+=1
            misses+=1
            continue
        if hits:
            require(root(t,1)[6]==bits(-velocity if velocity else 0),'impact velocity')
        require(root(t,1)[:4]==['5000',str(prior),'0',str(anim)] and
                root(t,1)[12]==str(j+1) and root(t,0)[12]==str(index+1) and
                events['AIR',t]==[f'{owner}/{peer}/{bits(box[0])}/{bits(box[1])}'],'reaction collision')
        profile=profiles[state]
        pause,loss=profile['attackerPause'],profile['loss']
        gain,taken=(int(f32(loss*f32(mul))) for mul in (.7,.6))
        expected.extend([(t,f'touch/{owner}/{peer}/3/1'),(t+1,f'attack/{owner}/{gain}'),
                         (t+1,f'damage/{peer}/{loss}'),(t+1,f'receive/{peer}/{taken}')])
        hits+=1
        launch=t+profile['shakeTime']+1
        ready=launch+profile['authoredHit']+1
        offset=f32(profile['guardVelocity']*f32(1.3))
        velocity=0
        for k in range(t,ready+1):
            if k==t+1:
                damage+=loss
                power+=gain
                received+=taken
            if k>=t+pause and abs(offset)>=1:
                if f32(z+velocity)>=600:
                    x=f32(x+min(0,f32(offset+f32(600-z))))
                offset=f32(offset*f32(.7))
            if launch<=k<launch+profile['slideTime']:
                if k==launch:
                    velocity=-profile['guardVelocity']
                z=min(600,f32(z+velocity))
                velocity=f32(velocity*friction)
            else:
                velocity=0
            require((pos(k,0),pos(k,1))==(x,z),'interrupt recoil')
            if k>t and ('AIR',k) in events:
                break
            ledger=events['LEDGER',k][0].split()[1].split('/')
            require(root(k,1)[0]==('5000' if k<launch else '5001' if k<ready else '0') and
                    (k==t or root(k,1)[6]==bits(-velocity if velocity else 0)) and
                    root(k,0)[7:10]==['1000',str(16+power),str(max(0,pause-1-(k-t)))] and
                    root(k,1)[7:10]==[str(927-damage),str(163+received),'0'] and
                    ledger[10:12]==[str(loss if t==k else 0),str(hits)],'re-hit clocks or credits')
    require([(t,row) for t in range(590,940) for row in events.get(('ORDER',t),[])]==expected and
            all(root(t,j)[0:5:4]==['0','true'] for j in (0,1) for t in range(ready,940)),
            'interrupted payment order or control')
    return near,hits,misses


def verify(args):
    import json
    args.late=args.late or args.overlap or args.interrupt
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
    misses=0
    if args.late:
        for state,profile in profiles.items():
            body,=[s for s in ir['states'] if s['number']==state]
            site=body['controllers'][profile['controllerIndex']]
            fields=dict(site['entries'])
            require(site['type']=='hitdef' and site['line']==profile['attackerLine'] and
                    float(fields['ground.velocity'].split(',')[0])==profile['guardVelocity'],'wrong hit source')
            if args.interrupt:
                require(fields['attr'].replace(' ','').upper()=='S,NA' and
                        fields['hitflag'].upper()=='MAF' and fields['trigger1'].replace(' ','').lower()=='time=0' and
                        fields['ground.type'].lower()=='high' and fields['animtype'].lower()=='light' and
                        int(fields['ground.slidetime'])==profile['slideTime'] and
                        list(map(int,fields['pausetime'].split(',')))==[profile['attackerPause'],profile['shakeTime']],
                        'different ground HitDef')
            profile.update(loss=int(fields['damage'].split(',')[0]),authoredHit=int(fields['ground.hittime']))
    if args.interrupt:
        actions[1].update(reaction_air(args,packages))
    matrix=cases(args.partial,args.late,args.overlap,args.interrupt,args.reaction_whiff)
    digest=sha256()
    for seat in (0,1):
        frozen=control_rows(*args.prior,'wall',seat)[0]
        for name,plan in matrix.items():
            if args.late:
                length,other,away,buttons=plan
                button=buttons[0]
            elif args.partial:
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
            if args.partial or args.late:
                require(shoves and shoves==list(range(shoves[0],end+1)) and shoves[0]>=peer_end,
                        'not a continuous ground push')
                if args.late or name=='free':
                    require(not split and z<600,'expected unconstrained stop')
                else:
                    require(len(split)==1 and split[0] in (end-1,end) and z==600,'partial stop')
            else:
                require(shoves==list(range(778,end+1)) and z==600,'wrong push interval')
            pushes+=len(shoves)
            if args.late:
                inputs=(name,buttons,seat,events,root,pos,x,z,peer_end,actions,fronts,threshold,profiles,friction)
                if args.interrupt:
                    check_slots(rows,buttons,events,root)
                    n,h,m=direct_hits(*inputs,whiff=args.reaction_whiff)
                else:
                    n,h,m=check_late(*inputs,args.overlap)
                near+=n
                hits+=h
                misses+=m
                recovered+=1
                continue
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
    if args.reaction_whiff:
        require((count,pushes,hits,misses,recovered)==(332088,44,72,16,24) and shared==pushes and
                digest.hexdigest()=='2d13d270dfddbcfbaa775fe8232027fe9e405ded5c97d338aae769cca4eb9cc5',
                'recovery miss evidence drift')
        print('rows',count,'pushes',pushes,'near',near,'hits',hits,'misses',misses,
              'recovered',recovered,'SHA256',digest.hexdigest())
        return
    if args.interrupt:
        require((count,pushes,hits,misses,recovered)==(414528,42,64,2,30) and shared==pushes and
                digest.hexdigest()=='dca09d849d8ba3d285d61fb4302a6387bd0424731faf9718c2c2480fcdf1f941',
                'interruption evidence drift '+str((count,pushes,hits,misses,recovered)))
        print('rows',count,'pushes',pushes,'near',near,'hits',hits,'misses',misses,
              'recovered',recovered,'SHA256',digest.hexdigest())
        return
    if args.overlap:
        require((count,pushes,hits,misses,recovered)==(442032,50,58,8,32) and shared==pushes and
                digest.hexdigest()=='f91e6513968569fbca2e35ab0c28b23ea0e6c560255f65e370bd870a197e0c69',
                'overlapping recovery evidence drift '+str((count,pushes,hits,misses,recovered)))
        print('rows',count,'pushes',pushes,'near',near,'hits',hits,'misses',misses,
              'recovered',recovered,'SHA256',digest.hexdigest())
        return
    if args.late:
        require((count,pushes,hits,misses,recovered)==(386758,50,50,6,28) and shared==pushes and
                digest.hexdigest()=='f446ddfa1c20af035ec4f67571caae924874cbdd550b989f119a4b237b23765f',
                'late wall evidence drift '+str((count,pushes,hits,misses,recovered)))
        print('rows',count,'pushes',pushes,'near',near,'hits',hits,'misses',misses,
              'recovered',recovered,'SHA256',digest.hexdigest())
        return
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
    mode=parser.add_mutually_exclusive_group()
    mode.add_argument('--reaction-whiff',action='store_true',help='recovery continues across a missed active window')
    mode.add_argument('--interrupt',action='store_true',help='active Clsn1 during grounded hitstun')
    mode.add_argument('--overlap',action='store_true',help='startup across the prior recovery')
    mode.add_argument('--late',action='store_true',help='mid-hit wall and further standing X')
    mode.add_argument('--partial',action='store_true',help='early release, compressed private traces')
    args=parser.parse_args()
    if args.reaction_whiff:
        args.interrupt=True
    if args.source:
        for build,out in zip(args.source,(args.out,args.repeat)):
            require(not any(out.resolve().is_relative_to(p.resolve()) for p in
                            (Path(__file__).resolve().parents[2],args.archives,args.engine)),
                    'private destination required')
            capture(build.resolve(),out.resolve(),args.partial,args.late,args.overlap,args.interrupt,args.reaction_whiff)
    verify(args)
