"""Physical far-punch FF boundary and idle 101 in two private Ikemen builds."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q203'))
from native_brake import play,walk,punch,require,TAGS,SYSTEM,source_contract,number,bits,overlap,f32

# Approach length, first forward, second forward, second hold, initial hold.
MATRIX={
    'wide':(0,682,685,9,1),'one':(1,682,685,9,1),'two':(2,682,685,9,1),
    'three':(3,682,685,9,1),'four':(4,682,685,9,1),'five':(5,682,685,9,1),
    'tail':(0,683,685,9,1),'held':(0,682,685,9,2),'short':(0,681,685,8,1),
    'later':(0,682,686,9,1),'threshold':(0,682,685,10,1),
    'edge':(0,675,685,9,1),'inside':(0,676,685,9,1),'expired':(0,674,685,9,1),
    'after':(0,677,685,9,1),'early':(0,682,684,9,1),'locked':(0,681,683,9,1),
    'join':(0,683,684,10,1),'dash':(0,684,686,9,1),
    'clip':(4,682,685,9,1),'closer':(5,682,685,9,1),
    'long':(0,682,685,12,1),'first':(0,678,685,9,1),'empty':(0,682,685,0,1)
}


HITS={'clip','closer'}
CONTROLS={'four','five','long','later','expired','early','locked','join','dash','empty'}


def collect(source,out):
    require(source.is_dir() and not out.exists(),'fresh private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(source/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    probe(out,defs,MATRIX)


def probe(out,defs,cases):
    for name,(n,first,second,duration,hold) in cases.items():
        keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),
              walk(662,1,key='B'),walk(665,1,key='B'),punch(665,1),punch(684),
              walk(first,hold,1),walk(735,7),punch(800)]
        if name not in HITS:
            keys.append(punch(860,1))
        if duration:
            keys.append(walk(second,duration,1))
        if n:
            keys.append(walk(616,n,1))
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys)

def command_contract(peer):
    import json
    from air_reply_product import PINS
    raw=peer.read_bytes()
    require(sha256(raw).hexdigest()==PINS[1][1],'unbound peer product')
    data=json.loads(raw)
    ff,=[c for c in data['horizontalInput']['commands'] if c['name']=='FF']
    states={s['state']:s['controllers'] for s in data['states']}
    order,=[c for c in states[-1] if c['effect']=={'value':100}]
    strike,end=states[200]
    require(ff['kind']=='double-forward' and ff['sha256']==order['sha256'] and
            order['groups'][0][-1]['value']=='ctrl' and not order['ignoreHitPause'] and
            end['effect']=={'value':0,'ctrl':1} and end['groups'][0][0]['args'][0]['value']=='animtime',
            'wrong FF or far return')
    pause=int(strike['effect']['payload']['pausetime'].split(',')[0])
    return ff['time'],sum(data['normalAttack']['durations']),pause


def verify(out,repeat,geometry,command):
    require(out.resolve()!=repeat.resolve() and
            not (out/'Opening.test').samefile(repeat/'Opening.test'),'distinct runs required')
    for folder in (out,repeat):
        require(sha256((folder/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'wrong system')
    bodies,flyer,running,speed,release,friction=geometry
    window,duration,pause=command
    ready=665+duration+pause
    brake=sum(running[101]['durations'])
    digest=sha256()
    count=hits=misses=0
    gaps={}
    for name,(n,first,second,length,hold) in MATRIX.items():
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

            owner,peer=56+seat,57-seat
            sign=1-2*seat
            for t in range(665,ready):
                require(root(t,1)[0:5:4]==(['200','false'] if t<ready-1 else ['0','true']),
                        'premature control or cancel')
            require(f'{peer}/200/0/{duration}/200/false' in events['RUN',ready-1] and
                    f'{peer}/0/200/0/0/true' in events['POST',ready-1] and
                    root(ready-1)[:3]==['600','5040','1'],'wrong return scan')
            for t in range(first,second+length+1):
                held=first<=t<first+hold or second<=t<second+length
                require(int(events['STEP',t][0].split()[1])==((4 if seat==0 else 8) if held else 0),
                        'physical direction drift')
            choices=[t for t in range(first,700) if f'{peer}/100/192' in events.get(('CHOICE',t),[])]
            valid=length>0 and first+hold<second and second-first<=window and second>=ready
            require(choices==([second] if valid else []),'FF boundary '+name)
            if not valid:
                require(root(ready,1)[0]==('0' if name=='empty' else '20'),'consumed input or false run')
                continue
            require(f'{peer}/20/0/0/0/true' in events['PRE',second] and
                    f'{peer}/100/20/0/100/false' in events['RUN',second],'wrong FF action slot')
            contact=second+release
            if name in CONTROLS:
                require(root(695,1)[:2]==['5000','101' if name in ('four','five') else '100'] and
                        events['ORDER',695]==[f'touch/{owner}/{peer}/3/1'],'unexpected control collision')
                continue
            for t in range(second,contact):
                require(root(t,1)[0:7:2]==['100',str(t-second+1),'false',bits(speed*friction)] and
                        pos(t,1)==f32(pos(t-1,1)-speed),'velocity or release')
            require(f'{peer}/101/100/0/101/true' in events['POST',contact] and
                    not any(r.startswith('PUSH ') for r in rows),'unexpected transfer or push')

            # Repeat the geometry check from the authenticated AIR tracks.
            hit=name in HITS
            end=contact if hit else contact+brake-1
            for t in range(second,end+1):
                flight=events['FLIGHT',t][0].split('/')
                x,y=sign*number(flight[2]),number(flight[3])
                z=pos(t,1)
                require(x==pos(t,0) and z-x>=bodies[0][2]+bodies[1][2],'body separation')
                if t>=contact:
                    require(pos(t,1)==pos(contact-1,1) and root(t,1)[6]=='00000000' and
                            f'{peer}/101/100/{t-contact}/101/{t-contact-brake}/1/1/true/true'
                            in events['EXIT',t],'moving brake or cursor drift')
                if root(t)[0]=='52':
                    require(t==end and events['BOX',t]==[f'{owner}/52/40/0/0/4/0'],'live strike on landing')
                    continue
                ai,gi=int(root(t)[12])-1,int(root(t,1)[12])-1
                hurt=running[int(root(t,1)[3])]['hurt'][gi]
                strike=overlap(flyer['attack'][ai],hurt,x,y,z)
                if t==contact:
                    gaps.setdefault(n,set()).add(z-x)
                if hit and t==contact:
                    require(strike and events['AIR',t]==[f'{owner}/{peer}/{bits(strike[0])}/{bits(strike[1])}'],
                            'overlap drift')
                else:
                    require(not strike and ('AIR',t) not in events,'false hit')

            expected=[(667,peer,owner,21,30,18),(802,owner,peer,16,23,13)]
            if hit:
                hits+=1
                expected.insert(1,(contact,owner,peer,14,20,12))
                require(root(contact,1)[:2]==['5000','101'] and root(contact)[9]=='7','wrong receiver')
            else:
                misses+=1
                expected.append((862,peer,owner,21,30,18))
                require(all(root(t,1)[:5]==['101','100',str(t-contact+1),'101','true'] and
                            root(t)[7:10]==['970','41','0'] and root(t,1)[7:10]==['927','192','0']
                            for t in range(contact,contact+brake)) and
                        root(contact+brake,1)[:5]==['0','101','1','0','true'] and
                        root(contact+brake-1)[:3]==['52','600','1'],'false settlement or missed return')
            ledger=[]
            for t,a,b,g,d,r in expected:
                ledger.extend([(t,f'touch/{a}/{b}/3/1'),(t+1,f'attack/{a}/{g}'),
                               (t+1,f'damage/{b}/{d}'),(t+1,f'receive/{b}/{r}')])
            require([(t,v) for t in range(665,940) for v in events.get(('ORDER',t),[])]==ledger and
                    root(939)[7:9]==(['970','71'] if hit else ['940','75']) and
                    root(939,1)[7:9]==(['884','217'] if hit else ['904','226']) and
                    all(root(939,i)[0:5:4]==['0','true'] for i in (0,1)),'payment or recovery')
    require(all(len(v)==1 for v in gaps.values()),'asymmetric contact gap')
    require((count,hits,misses)==(663930,4,24) and
            digest.hexdigest()=='cfdfa7d3a177149e20ddef0f11459f4d93378a873d2b26d334d9e89350e00f06',
            'normalized evidence drift')
    print('rows',count,'hits',hits,'misses',misses,'sha256',digest.hexdigest())
    print('distances',sorted((k,next(iter(v))) for k,v in gaps.items()))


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
    verify(args.out,args.repeat,geometry,command)
