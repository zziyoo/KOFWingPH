"""Compare renewed ground approach with the ordered source push pass."""
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from native_active_intercept import (audit,main,require,play,walk,punch,number,bits,overlap,
                                     f32,element,TAGS,ground_contract)
from air_reply_product import PINS,archive_inputs,build_ir,tracks,section

# Physical inputs only. The first four fields drive the pursuit and FF.
# The fifth is the walk length following recovery. The last requests a reply.
CASES={
    'slide':(0,682,690,7,15,False),'stop':(0,682,690,7,14,False),
    'edge':(0,682,689,11,12,False),'crowd':(0,682,689,11,13,False),
    'hold':(0,682,689,11,14,False),'long':(0,679,689,11,20,False),
    'late':(0,684,690,11,13,False),'coast':(0,680,690,11,12,False),
    'one':(1,682,690,11,15,False),'two':(2,682,690,11,14,False),
    'short':(0,682,690,7,25,False),'tight':(2,682,690,10,16,False),
    'three':(3,682,690,6,29,False),'four':(4,682,690,6,32,False),
    'five':(5,682,690,6,34,False),'clear':(3,680,690,7,11,True),
}
CONTROLS={
    'next':(0,682,691,7,10,False),'renew5':(0,682,689,12,10,False),
    'renew6':(0,682,690,12,10,False),'post':(4,682,690,7,10,False),
}
MATRIX=CASES|CONTROLS


def controls(out):
    separate(out)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for seat in (0,1):
        play(out,defs,'wall',seat,rest=[walk(602,320),walk(602,320,1,'B'),punch(930)])


def separate(out):
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    # Same prefix as 'hold' through two pushes. At the next physical
    # sample both owners now travel in the same world direction.
    keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),
          walk(662,1,key='B'),walk(665,1,key='B'),punch(665,1),punch(684),
          walk(682,1,1),walk(689,11,1),walk(735,15),walk(749,20,1,'B'),punch(800)]
    for seat in (0,1):
        play(out,defs,'separate',seat,rest=keys)


def source(engine,archives,close):
    standing=ground_contract(engine,archives,close)
    actions=standing[0]
    packages={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    for i,(pin,_) in enumerate(PINS):
        src,air,missing,_=archive_inputs(packages[pin],ikemen_root=engine,act_request='1')
        require(not missing,'missing walk source')
        ir=build_ir(src,air)
        action,=tracks(ir,src,(20+i,))
        actions[i][20+i]=action
        if i:
            back=f32(float(section(ir,'velocity')['walk.back']))
            friction=f32(float(section(ir,'movement')['stand.friction']))
    return standing,back,friction


def cell(track,age):
    return element(track,age%sum(track['durations']))


def check_push(seat,t,events,x,z,fronts,first,other,limit=None):
    # In walker-facing coordinates the partner is on the right. The original
    # observer prints in actor ID order, including when the walker is P2.
    def pair(u,v):
        return (bits(u),bits(v)) if seat==0 else (bits(-v),bits(-u))
    width=f32(f32(x+fronts[0])-f32(z-fronts[1]))
    actual=events.get(('PUSH',t),[])
    if width<=0:
        require(not actual,'spurious shove '+str(t))
        return x,z
    require(x<z and overlap(first,other,x,0,z) is not None,'missing Clsn2')
    half=f32(width*.5)
    a,b=f32(x-half),f32(z+half)
    if limit is not None:
        b=min(b,limit)
        if f32(f32(abs(b-z))+f32(.0001))<half:
            extra=f32(width-f32(abs(a-x)))
            if extra>0:
                a=f32(a-extra)
    expected=['56','57',*pair(x,z),bits(width),*pair(a,b),'0.5','0.5','100','100']
    require(actual==['/'.join(expected)],'push pass '+str((t,actual,expected)))
    return a,b


def check_control(name,root,events,touch,brake):
    require(touch==([695] if name=='post' else []) and
            (('AIR',802) in events)==(not touch),'adjacent contact '+name)
    if not touch:
        require(root(brake,1)[:3]==['101','100','1'] and root(brake+3,1)[:3]==['0','101','1']
                and root(800)[0]=='205','control brake '+name)
    require([t for k,t in events if k=='PUSH']==([745] if name.startswith('renew') else []),
            'adjacent push '+name)


def ordered(rows):
    phases={}
    for row in rows:
        key,t,*_=row.split(' ',2)
        if t.isdigit():
            phases.setdefault(int(t),[]).append(key)
    for t,keys in phases.items():
        if 'PUSH' in keys:
            require(keys.count('POST')==2 and keys.count('PUSH')==1 and
                    max(i for i,key in enumerate(keys) if key=='POST')<keys.index('PUSH')<keys.index('STEP'),
                    'collision phase '+str(t))


def verify(out,repeat,geometry,command,contract):
    standing,back,friction=contract
    actions,fronts,_,step,drag,_=standing
    counts=[]
    settled=[]

    def approach(name,seat,steps,returned,events,root,pos,rows):
        ordered(rows)
        x,z=pos(734,0),pos(returned,1)
        require(pos(734,1)==z,'recovery displacement')
        owner=56+seat
        for t in range(735,800):
            age=t-735
            held=age<steps
            advance=step if held else f32(step*drag) if age==steps else 0
            x=f32(x+advance)
            state=20 if held else 0
            clock=age if held else age-steps
            air=actions[0][state]
            idle=actions[1][0]
            i=cell(air,clock)
            j=cell(idle,t-returned)
            pre=int(root(t-1)[3])
            require(events['STEP',t][0].split()[:2]==[str((8>>seat) if held else 0),'0'] and
                    root(t)[:5]==[str(state),str(20-state),str(clock+1),str(state),'true'] and
                    root(t,1)[0:5:2]==['0',str(t-returned+1),'true'] and
                    [int(root(t,k)[10]) for k in (0,1)]==[1-2*seat,2*seat-1] and
                    [int(root(t,k)[12]) for k in (0,1)]==[i+1,j+1] and
                    f'{owner}/{state}/{20-state}/{clock}/{pre}/true' in events['PRE',t] and
                    f'{owner}/{state}/{20-state}/{clock}/{state}/true' in events['POST',t],
                    'walk inputs, body and AIR '+str((name,t)))
            x,z=check_push(seat,t,events,x,z,fronts,air['hurt'][i],idle['hurt'][j])
            require(pos(t,0)==x and pos(t,1)==z and root(t)[6]==bits(advance*drag) and
                    root(t,1)[6]==bits(0),'recovered walk '+str((name,t)))
        require(pos(800,0)==x and pos(800,1)==z,'post-push origin')
        phases=[r.split()[0] for r in rows if r.split(' ',2)[1]=='800' and
                r.split(' ',2)[2].startswith(str(owner)+'/') and
                r.split()[0] in ('PRE','RANGE','CHOICE','RUN','POST')]
        require(phases==['PRE','RANGE','CHOICE','RUN','POST'],'selection order')
        pushes=[t for key,t in events if key=='PUSH']
        if pushes:
            released=735+steps
            # At a change of exponent the two rounded half moves need not
            # exhaust the penetration. A stationary body is still eligible.
            require(pushes==list(range(pushes[0],pushes[-1]+1)) and released in pushes and
                    f32(x+fronts[0])<=f32(z-fronts[1]),'unsettled ground push')
            for extra in pushes:
                if extra>released:
                    require(root(extra)[6]==bits(0) and root(extra,1)[6]==bits(0),'moving residual')
                    settled.append((name,seat,extra,events['PUSH',extra][0].split('/')[4]))
        counts.append(len(pushes))
        return x

    observed,digest=audit(out,repeat,geometry,command,standing,MATRIX,CONTROLS,check_control,(1,2),approach)
    wall=check_walls(out,repeat,standing,back,friction)
    split=check_separation(out,repeat,standing,back,friction)

    require(observed==(552207,30,2,2,30,24,4,12,16) and
            digest=='16c5ac781d00864df464c0299fd8baf787ce7d0c6f80edb057e34e8077f013bc' and
            split==(27586,'0ae11cde4b840791a87fd95d93ee0049736bd6d38e9bcf00499614ad0c0ecdf9') and
            sum(counts)==118 and sum(bool(n) for n in counts)==24 and
            settled==[('three',seat,765,'37800000') for seat in (0,1)] and
            wall==(27872,'8dd72859bf41c4e6b8a666a8121bb580dace592c2bf7586046a6500c7e553e12'),
            'native ground evidence drift')
    print('rows',observed[0],'SHA256',digest,'ground hits',observed[1],'misses',observed[2],
          'replies',observed[3],'pushes',sum(counts),'routes',sum(bool(i) for i in counts),
          'residuals',len(settled),'control seats',2*len(CONTROLS)+4,
          'separation rows/SHA256',split,'wall rows/SHA256',wall)


def control_rows(out,repeat,name,seat):
    def read(folder):
        path=folder/f'{name}-{seat}.log'
        if path.exists():
            lines=path.read_text().splitlines()
        else:
            import gzip
            with gzip.open(path.with_suffix('.log.gz'),'rt') as data:
                lines=data.read().splitlines()
        require('PASS' in lines,'missing native control')
        return [r for r in lines if r.partition(' ')[0] in TAGS]
    rows=read(out)
    require(rows==read(repeat),'different native controls')
    ordered(rows)
    events={}
    for r in rows:
        key,t,value=r.split(' ',2)
        if t.isdigit():
            events.setdefault((key,int(t)),[]).append(value)
    require(all(len(events.get(('STEP',t),[]))==1 for t in range(940)),'incomplete control')

    def root(t,role):
        return events['STEP',t][0].split()[6+role].split(':')[0].split('/')

    def pos(t,role):
        return (1-2*seat)*number(root(t,role)[5])

    return rows,events,root,pos


def check_separation(out,repeat,standing,back,friction):
    actions,fronts,threshold,step,drag,_=standing
    digest=sha256()
    count=0
    for seat in (0,1):
        rows,events,root,pos=control_rows(out,repeat,'separate',seat)
        digest.update(('\n'.join(rows)+'\n').encode())
        count+=len(rows)
        hold=control_rows(out,repeat,'hold',seat)[0]
        def prefix(data):
            return [r for r in data if int(r.split(' ',2)[1])<749]
        require(prefix(rows)==prefix(hold),'divergent prefix')
        x,z=pos(748,0),pos(748,1)
        owner=56+seat
        for t in range(749,800):
            keys=[str((8>>seat) if t<stop else 0) for stop in (750,769)]
            require(events['STEP',t][0].split()[:2]==keys,'unverified separation input')
            x=f32(x+(step if t==749 else f32(step*drag) if t==750 else 0))
            z=f32(z-back) if t<769 else z
            a=actions[0][20 if t==749 else 0]
            b=actions[1][21 if t<769 else 0]
            i=cell(a,14 if t==749 else t-750)
            j=cell(b,t-(749 if t<769 else 769))
            x,z=check_push(seat,t,events,x,z,fronts,a['hurt'][i],b['hurt'][j])
            require(pos(t,0)==x and pos(t,1)==z and root(t,1)[6]==bits(back*friction if t<769 else 0)
                    and [int(root(t,k)[12]) for k in (0,1)]==[i+1,j+1],'separation drift')
        distance=int(f32(z-x)-sum(fronts))
        require([t for key,t in events if key=='PUSH']==[747,748,749] and distance>=threshold and
                f'{owner}/0/1/{root(800,0)[5]}/{root(800,1)[5]}/{fronts[0]}/{fronts[1]}/{distance}'
                in events['RANGE',800] and root(800,0)[0]=='200','separation selector')
        attack=actions[0][200]
        idle=actions[1][0]
        for age in range(sum(attack['durations'])):
            require(overlap(attack['attack'][element(attack,age)],
                            idle['hurt'][cell(idle,800+age-769)],x,0,z) is None,'phantom reach')
        require(root(808,0)[:3]==['0','200','1'] and not any(
            k in ('ORDER','AIR') and t>=749 for k,t in events),'unpaid whiff')
    return count,digest.hexdigest()


def check_walls(out,repeat,standing,back,friction):
    # A different physical input branch uses the same original screen bounds.
    # This is a native-only exclusion control. There is no host wall response.
    actions,fronts,_,step,drag,_=standing
    digest=sha256()
    count=0
    for seat in (0,1):
        rows,events,root,pos=control_rows(out,repeat,'wall',seat)
        digest.update(('\n'.join(rows)+'\n').encode())
        count+=len(rows)
        x,z=pos(601,0),pos(601,1)
        for t in range(602,930):
            held=t<922
            age=t-(602 if held else 922)
            require(events['STEP',t][0].split()[:2]==[str((8>>seat) if held else 0)]*2,'corner input')
            x=f32(x+(step if held else f32(step*drag) if age==0 else 0))
            z=min(600,f32(z-back)) if held else z
            hurts=[]
            for role in (0,1):
                anim=20+role if held else 0
                air=actions[role][anim]
                i=cell(air,age)
                require(root(t,role)[3:5]==[str(anim),'true'] and int(root(t,role)[12])==i+1,
                        'corner posture '+str(t))
                hurts.append(air['hurt'][i])
            x,z=check_push(seat,t,events,x,z,fronts,*hurts,limit=600)
            require(pos(t,0)==x and pos(t,1)==z and root(t,1)[6]==bits(back*friction if held else 0),
                    'corner displacement '+str(t))
        owner,peer=56+seat,57-seat
        require(z==600 and z-x==sum(fronts) and
                [t for key,t in events if key=='PUSH']==list(range(778,923)) and
                root(930,0)[0]=='205' and root(932,1)[0]=='5000' and
                events['ORDER',932]==[f'touch/{owner}/{peer}/3/1'] and
                events['ORDER',933]==[f'attack/{owner}/16',f'damage/{peer}/23',f'receive/{peer}/13'],
                'board contact')
    return count,digest.hexdigest()


if __name__=='__main__':
    main(__doc__,MATRIX,verify,controls,source)
