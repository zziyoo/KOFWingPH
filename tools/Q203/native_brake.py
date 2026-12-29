"""Physical FF releases vs an aerial X, using two independent Q193 observers."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q201'))
from native_air_push import play,walk,punch,require,TAGS,SYSTEM,source_geometry,number,bits,overlap,f32

# Approach, X, second Forward, forward duration, back duration, optional edge.
CASES={
    'early':(12,684,685,9,1,''),'stop':(12,684,685,9,0,''),
    'far':(9,684,685,9,0,''),'left':(10,684,685,8,0,''),
    'tap':(11,684,685,8,1,''),'hold':(12,684,685,9,2,''),
    'holdfar':(9,684,685,8,3,''),'resume':(11,684,685,9,0,'B'),
    'head':(9,684,684,9,0,''),'headclose':(12,684,684,9,0,''),
    'firstguard':(10,684,684,9,2,''),'next':(9,685,685,9,0,''),
    'third':(9,686,686,9,0,''),'nextguard':(10,685,685,9,2,''),
    'slide':(11,685,686,9,1,''),'brake':(12,686,686,9,2,''),
}
CONTROLS={
    'run':(12,684,686,9,0,''),'retain':(12,684,685,10,0,''),
    'press':(12,684,685,9,0,'X'),'renew':(12,684,685,9,0,'F'),
    'wide':(0,684,685,9,0,''),'delay':(9,690,685,9,0,''),
}


def collect(source,out):
    require(source.is_dir() and not out.exists(),'fresh private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(source/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name,(n,x,second,duration,back,edge) in (CASES|CONTROLS).items():
        keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),
              walk(662,1,key='B'),walk(665,1,key='B'),punch(665,1),punch(x),
              walk(682,1,1),walk(second,duration,1)]
        if n:
            keys.append(walk(616,n,1))
        if back:
            keys.append(walk(second+duration,back,1,'B'))
        if edge:
            keys.append(punch(second+10,1) if edge=='X' else walk(second+10,1,1,edge))
        if name in CASES:
            keys.extend([walk(735,7),punch(800)])
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys)


def source_contract(engine,archives):
    from air_reply_product import PINS,archive_inputs,build_ir,section,select
    geometry=source_geometry(engine,archives)
    package,=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PINS[1][0]]
    src,air,missing,prov=archive_inputs(package,ikemen_root=engine,act_request='1')
    require(not missing,'missing brake source')
    ir=build_ir(src,air)
    run,brake=(select(ir,prov,state) for state in (100,101))
    release,=[dict(c['entries']) for c in run['controllers'] if dict(c['entries']).get('value')=='101']
    condition,threshold=release['trigger1'].split('>=')
    require(condition.strip()=='command != "holdfwd" && Time' and release['ctrl']=='1' and
            dict(run['entries'])['movetype']=='A' and brake['headerAxes']['movetype']['value']=='I' and
            dict(brake['entries'])==dict(type='S',physics='S',anim='101',velset='0') and
            [dict(c['entries']) for c in brake['controllers']]==
            [dict(type='ChangeState',trigger1='AnimTime = 0',value='0',ctrl='1')],'unlinked brake')
    return (*geometry,int(threshold),f32(float(section(ir,'movement')['stand.friction'])))


def verify(out,repeat,geometry):
    require(out.resolve()!=repeat.resolve() and
            not (out/'Opening.test').samefile(repeat/'Opening.test'),'distinct runs required')
    for folder in (out,repeat):
        require(sha256((folder/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'wrong system')
    bodies,flyer,running,speed,release,friction=geometry
    digest=sha256()
    count=pushes=hits=guards=0
    gaps=[]
    for name,(_,press,second,duration,back,edge) in (CASES|CONTROLS).items():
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
                return sign*number(root(t,role)[5])

            sign=1-2*seat
            owner,peer=56+seat,57-seat
            contact=second+release
            order=[(t,v) for t in range(682,735) for v in events.get(('ORDER',t),[])]
            require(root(press)[:3]==['600','5040','1'] and root(second,1)[:3]==['100','20','1'],
                    'recovery or run failed')
            if name=='wide':
                require(root(665,1)[0]=='200' and not order and
                        all(root(t,1)[:5]==['101','100',str(t-contact+1),'101','true'] and
                            root(t,1)[6]=='00000000' for t in range(contact,contact+3)) and
                        root(contact+3,1)[:3]==['0','101','1'] and root(701)[0]=='0' and
                        root(939,1)[7:9]==['927','192'],'unverified far prefix or whiff')
                continue
            require(root(665,1)[0]=='201','wrong opening punch')
            if name in ('press','renew','run'):
                t=contact-int(name=='run')
                interrupted='201' if name=='press' else '100'
                require(root(t,1)[:2]==['5000',interrupted] and
                        events['LEDGER',t][0].split()[0].startswith('1/1/0/1/true/') and
                        order[0]==(t,f'touch/{owner}/{peer}/3/1'),'wrong counter-hit')
                continue
            blocked=duration+back>release or edge=='B'
            post=f'{peer}/101/100/0/101/true'
            end='120/101/0/120/-2' if blocked else '101/100/0/101/-3'
            phases=[f'RUN {contact} {peer}/100/20/10/100/false',f'POST {contact} {post}',
                    f'EXIT {contact} {peer}/{end}/1/1/true/true']
            phases.extend([next(row for row in rows if row.startswith(f'{key} {contact} '))
                           for key in ('AIR','ORDER','STEP')])
            sequence=[rows.index(row) for row in phases]
            require(sequence==sorted(sequence),'wrong action order')
            expected=[(contact,f'touch/{owner}/{peer}/3/{2 if blocked else 1}'),
                      (contact+1,f'attack/{owner}/{7 if blocked else 14}')]
            if not blocked:
                expected.append((contact+1,f'damage/{peer}/20'))
            expected.append((contact+1,f'receive/{peer}/{6 if blocked else 12}'))
            require(order==expected,'aerial settlement')
            require(root(contact,1)[:5]==(['150','120','0','120','false'] if blocked else
                                          ['5000','101','0','101','false']) and
                    root(contact,1)[6:9]==['00000000','927','192'] and root(contact)[9]=='7' and
                    events['LEDGER',contact][0].split()[0].split('/')[3:5]==['0','false'] and
                    all(root(734,i)[0:5:4]==['0','true'] for i in (0,1)),'idle guard or hit flags')
            if name in CONTROLS:
                continue

            # Recompute widths, collisions and the first live overlap from
            # independent source boxes. Core never reads these coordinates.
            for t in range(second,contact+1):
                stopped=t==contact
                held=second+duration<=t<second+duration+back or edge=='B' and stopped
                key=(8 if seat==0 else 4) if held else (4 if seat==0 else 8) if t<second+duration else 0
                require(int(events['STEP',t][0].split()[1])==key and
                        (stopped or root(t,1)[0:7:2]==['100',str(t-second+1),'false',bits(speed*friction)]),
                        'release, control or velocity mismatch')
                flight=events['FLIGHT',t][0].split('/')
                x,y=sign*number(flight[2]),number(flight[3])
                require(x==f32(pos(t-1,0)+number(flight[4])),'flight origin')
                z=f32(pos(t-1,1)-(0 if stopped else speed))
                ai,gi=int(root(t)[12])-1,int(root(t,1)[12])-1
                other=running[int(root(t,1)[3])]['hurt'][gi]
                size=overlap([bodies[0]],[bodies[1]],x,y,z)
                push=size and size[0]>0 and overlap(flyer['hurt'][ai],other,x,y,z)
                if push:
                    require(not stopped and len(events['PUSH',t])==1,'unexpected brake push')
                    pushes+=1
                    x,z=f32(x-size[0]/2),f32(z+size[0]/2)
                else:
                    require(('PUSH',t) not in events,'unexpected body displacement')
                require((x,z)==(pos(t,0),pos(t,1)),'position drift')
                strike=overlap(flyer['attack'][ai],other,x,y,z)
                if stopped:
                    require(len(other)==(2 if blocked else 4) and strike and
                            events['AIR',t]==[f'{owner}/{peer}/{bits(strike[0])}/{bits(strike[1])}'],
                            'wrong contact geometry')
                    gaps.append(z-x)
                else:
                    require(not strike and ('AIR',t) not in events,'early strike')
            guards+=int(blocked)
            hits+=int(not blocked)
            require(root(800)[0]==('200' if name=='third' else '205') and
                    events['ORDER',803]==[f'attack/{owner}/16',f'damage/{peer}/23',f'receive/{peer}/13'] and
                    root(939,1)[7:9]==(['904','211'] if blocked else ['884','217']) and
                    all(root(939,i)[0:5:4]==['0','true'] for i in (0,1)),'follow-up')
    require((count,pushes,hits,guards)==(606689,2,20,12) and
            digest.hexdigest()=='834e8dd65b20cb98ac7c4a664f295529f9440aff0be086a863cf3f270c5cafdf',
            'normalized evidence drift')
    print('rows',count,'pushes',pushes,'hits',hits,'guards',guards,'gap',min(gaps),max(gaps),'sha256',digest.hexdigest())

if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('archives','engine','out','repeat'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--source',type=Path,nargs=2,help='independent private Q193 observer builds')
    args=parser.parse_args()
    geometry=source_contract(args.engine,args.archives)
    if args.source:
        for source,out in zip(args.source,(args.out,args.repeat)):
            require(not any(out.resolve().is_relative_to(p.resolve()) for p in
                            (Path(__file__).resolve().parents[2],args.archives,args.engine)),
                    'private destination only')
            collect(source.resolve(),out.resolve())
    verify(args.out,args.repeat,geometry)
