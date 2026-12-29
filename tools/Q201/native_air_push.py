"""Compare fresh, mirrored physical controls using two private Q193 observers."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import struct
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q195'))
from native_intercept import play,walk,punch,require,TAGS,SYSTEM

# Ground steps, aerial X edge, second Forward, release, guard.
CASES={
    'nearer':(10,684,685,696,False),'push':(12,684,684,696,False),
    'skirt':(11,684,685,696,False),'single':(12,684,686,696,False),
    'double':(12,684,685,696,False),'edge':(9,684,684,696,False),
    'cross':(11,684,684,696,False),'mid':(10,684,684,696,False),
    'shift':(12,685,685,697,False),'small':(12,686,686,697,False),
    'late':(11,685,685,697,False),'grazing':(10,686,686,697,False),
    'brake':(12,684,685,695,True),'block':(12,685,686,696,True),
}
CONTROLS={'clear':(9,684,685,696,False),'early':(12,684,685,694,True),
          'front':(12,684,683,696,False),'locked':(12,683,684,696,False)}


def collect(source,out):
    require(source.is_dir() and not out.exists(),'fresh observer and private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(source/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name,(n,x,second,release,guard) in (CASES|CONTROLS).items():
        keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),walk(616,n,1),
              walk(662,1,key='B'),walk(665,1,key='B'),punch(665,1),punch(x),
              walk(682,1,1),walk(second,release-second,1)]
        if guard:
            keys.append(walk(release,1,1,'B'))
        if name in CASES:
            keys.extend([walk(735,7),punch(800)])
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys)

def source_geometry(engine,archives):
    from air_reply_product import PINS,ENGINE,archive_inputs,build_ir,section,tracks
    for file,pin in ENGINE.items():
        require(sha256((engine/file).read_bytes()).hexdigest()==pin,'VM drift '+file)
    packages={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    bodies=[]
    for role,key in enumerate(('air','ground')):
        package=packages[PINS[role][0]]
        src,air,missing,_=archive_inputs(package,ikemen_root=engine,act_request='1')
        ir=build_ir(src,air)
        size=section(ir,'size')
        require(not missing and not ir['sourceInfo'].get('coordinateScopeError') and
                size['xscale']==size['yscale']=='1' and not any('sizebox' in k for k in size) and
                int(size.get('weight','100'))==100 and float(size.get('pushfactor','1'))==1,
                'unsupported body dimensions')
        bodies.append([-int(size[key+'.back']),-int(size['height']),int(size[key+'.front']),0])
        if role==0:
            flyer,=tracks(ir,src,(600,))
        else:
            speed=float(section(ir,'velocity')['run.fwd'].split(',')[0])
            running={a['action']:a for a in tracks(ir,src,(100,101,120))}
    print('size boxes',bodies,'run speed',speed)
    return bodies,flyer,running,speed


def bits(x):
    return struct.pack('>f',x).hex()


def number(h):
    return struct.unpack('>f',bytes.fromhex(h))[0]


def f32(x):
    return number(bits(x))


def overlap(boxes,other,x,y,z):
    # In flyer-facing coordinates both inward-facing rectangles have positive
    # widths. Quantize edges individually before subtraction as in common.go.
    for left,top,right,bottom in boxes:
        for a,b,c,d in other:
            dx=f32(min(f32(x+right),f32(z-a))-max(f32(x+left),f32(z-c)))
            dy=f32(min(f32(y+bottom),d)-max(f32(y+top),b))
            if dx>=0 and dy>=0:
                return dx,dy
    return None


def verify(out,repeat,geometry):
    require(out.resolve()!=repeat.resolve(),'distinct runs required')
    for folder in (out,repeat):
        require(sha256((folder/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'wrong system')
    bodies,flyer,running,speed=geometry
    digest=sha256()
    count=pushes=hits=guards=0
    for name,(_,press,second,release,guard) in (CASES|CONTROLS).items():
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
            phases={}
            for row in rows:
                key,t,value=row.split(' ',2)
                if t.isdigit():
                    events.setdefault((key,int(t)),[]).append(value)
                    phases.setdefault(int(t),[]).append(key)
            require(all(len(events.get((k,t),[]))==1 for k in ('STEP','FALL','LEDGER','LIFT')
                        for t in range(940)),'clock drift')

            def root(t,role=0):
                return events['STEP',t][0].split()[6+role].split(':')[0].split('/')

            def pos(t,role):
                return sign*number(root(t,role)[5])

            def pair(x,z):
                return [bits(x),bits(z)] if seat==0 else [bits(-z),bits(-x)]

            sign=1-2*seat
            owner,peer=56+seat,57-seat
            order=[(t,v) for t in range(682,735) for v in events.get(('ORDER',t),[])]
            if name in ('front','locked'):
                require(not order and not any(r.startswith('PUSH ') for r in rows),'unsupported action')
                require(root(695)[0]=='5040' if name=='locked' else root(695,1)[0]=='20',
                        'unverified recovery or continuous forward')
                continue

            require(root(press)[:3]==['600','5040','1'] and root(second,1)[:3]==['100','20','1'],
                    'not the authorized recovery and run')
            contact=order[0][0]
            blocked=guard and release-second==10
            expect=[(contact,f'touch/{owner}/{peer}/3/{2 if blocked else 1}'),
                    (contact+1,f'attack/{owner}/{7 if blocked else 14}')]
            if not blocked:
                expect.append((contact+1,f'damage/{peer}/20'))
            expect.append((contact+1,f'receive/{peer}/{6 if blocked else 12}'))
            require(order==expect,'wrong payment epoch')
            if name=='early':
                require(root(release,1)[0]=='100' and root(contact,1)[:2]==['5000','101'],
                        'early exit must leave guard unlinked')
                continue
            if name=='clear':
                require(not any(r.startswith('PUSH ') for r in rows) and
                        pos(contact,1)-pos(contact,0)>34,'clear gap')
                continue
            guards+=int(blocked)
            hits+=int(not blocked)
            local=0
            for t in range(second,contact+1):
                flight=events['FLIGHT',t][0].split('/')
                x,y=sign*number(flight[2]),number(flight[3])
                require(x==f32(pos(t-1,0)+number(flight[4])),'flight origin')
                stop=blocked and t==contact
                z=f32(pos(t-1,1)-(0 if stop else speed))
                ai=int(root(t)[12])-1
                gi=int(root(t,1)[12])-1
                other=running[int(root(t,1)[3])]['hurt'][gi]
                size=overlap([bodies[0]],[bodies[1]],x,y,z)
                hurt=overlap(flyer['hurt'][ai],other,x,y,z)
                records=events.get(('PUSH',t),[])
                if size and size[0]>0 and hurt:
                    local+=1
                    before=pair(x,z)
                    dx=size[0]
                    x,z=f32(x-dx/2),f32(z+dx/2)
                    record='/'.join(['56','57',*before,bits(dx),*pair(x,z),'0.5','0.5','100','100'])
                    require(records==[record] and phases[t].index('FLIGHT')<phases[t].index('PUSH') and
                            (t!=contact or phases[t].index('PUSH')<phases[t].index('AIR')),
                            'wrong pre-hit translation')
                else:
                    require(not records,'push without body and hurt eligibility')
                require((x,z)==(pos(t,0),pos(t,1)),'displacement drift')
                strike=overlap(flyer['attack'][ai],other,x,y,z)
                if t==contact:
                    require(strike and events['AIR',t]==[f'{owner}/{peer}/{bits(strike[0])}/{bits(strike[1])}']
                            and phases[t].index('AIR')<phases[t].index('ORDER'),'strike order')
                else:
                    require(not strike and ('AIR',t) not in events,'early attack overlap')
            require(sum(r.startswith('PUSH ') for r in rows)==local,'extra push')
            pushes+=local
            require(root(contact,1)[:2]==(['150','120'] if blocked else ['5000','100']) and
                    all(root(734,i)[0:5:4]==['0','true'] for i in (0,1)) and root(800)[0]=='205' and
                    root(939,1)[7:9]==(['904','211'] if blocked else ['884','217']),'incomplete recovery')
    require((count,pushes,hits,guards)==(496444,22,24,4) and
            digest.hexdigest()=='ab575e4dc82cb826e8cf569bc509b0043abd241409e548ab601ef7a05981032b',
            'normalized evidence drift')
    print('rows',count,'pushes',pushes,'hits',hits,'guards',guards,'sha256',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('archives','engine','out','repeat'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--source',type=Path,nargs=2,help='independent private Q193 observer builds')
    args=parser.parse_args()
    geometry=source_geometry(args.engine,args.archives)
    if args.source:
        for source,out in zip(args.source,(args.out,args.repeat)):
            require(not any(out.resolve().is_relative_to(p.resolve()) for p in
                            (Path(__file__).resolve().parents[2],args.archives,args.engine)),
                    'private destination only')
            collect(source.resolve(),out.resolve())
    verify(args.out,args.repeat,geometry)
