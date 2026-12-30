"""Conditional whiff retry on the two frozen match seeds. No simulation data is exported."""
from argparse import ArgumentParser,Namespace
from hashlib import sha256
from pathlib import Path
import native_whiff_recast as prior
import native_reentry as reentry
import native_after_whiff as whiff
from native_wall import walk,punch,play,control_rows,require

# Initial power, initial walk length, fresh X. The opponent always walks 61
# samples in the linked routes. Two off-domain controls alter just one walk.
CASES={stem+suffix:(power,steps,press)
       for stem,power,steps in [('saved-low',1999,50),('dry',1000,50),
                                ('stride',1999,51),('stride-zero',1000,51)]
       for suffix,press in [('',518),('-early',517),('-late',519)]}
EXCLUDED={'over':(1999,52,518),'approach':(1999,50,518)}
BASE={'saved-low','saved','spent'}
SEEDS={1:'one-',123:'native-'}
PINS={1:('8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db',
         '8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994'),
      123:('174a9db44dd9013368786e9bb1c8983bed0f7e14064483769a847d4755c963dd',
           'ecd499c496bbf661f2d3ef600d6a33a522385e0eeed0055644b5178fd3731f6b')}


def plan(case):
    if case in BASE:
        return prior.plan(case)
    _,length,press=(CASES|EXCLUDED)[case]
    opening,_=prior.plan('saved')
    n=62 if case=='approach' else 61
    opening[:2]=[walk(386,length),walk(493-n,n,1)]
    return opening,[walk(press-3,1),walk(press-2,1,key='B'),walk(press-1,1),punch(press)]


def capture(build,out):
    require(build.is_dir() and not out.exists(),'fresh destination required')
    out.mkdir(mode=0o700)
    for k in ('chars','data','q74-headless.ini','Opening.test'):
        (out/k).symlink_to(build/k)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for case in sorted(BASE):
        for seat in (0,1):
            name=f'{case}-{seat}.log.gz'
            (out/name).symlink_to(build/name)
    for case,(power,_,_) in (CASES|EXCLUDED).items():
        if case in BASE:
            continue
        opening,keys=plan(case)
        for seat in (0,1):
            play(out,defs,case,seat,opening=opening,rest=keys,compressed=True,power=power)


def verify(a,b,seed,profiles,retreat):
    digest=sha256()
    count=hits=0
    for seat in (0,1):
        actor,peer=str(56+seat),str(57-seat)
        for case in [*CASES,*EXCLUDED,'saved','spent']:
            rows,ev,root,pos=control_rows(a,b,case,seat)
            digest.update(('\n'.join(rows)+'\n').encode())
            count+=len(rows)
            codes={'F':8>>seat,'B':4<<seat,'X':128}
            samples={}
            for role,begin,length,key in sum(plan(case),[]):
                for t in range(begin,begin+length):
                    samples[role,t]=codes[key] if role==0 or key=='X' else 12-codes[key]
            for t in range(386,940):
                require(list(map(int,ev['STEP',t][0].split()[:2]))==
                        [samples.get((i,t),0) for i in (0,1)],'direction edge')
            require(ev['STEP',0][0].split()[2]=={1:'1264817709',123:'953755623'}[seed] and
                    root(385,1)[7:9]==['950','150'],'seed or first recovery')
            if case in ('saved','spent'):
                reentry.check_cast(case,seat,ev,root)
                continue
            power,_,press=(CASES|EXCLUDED)[case]
            require(root(0,0)[8]==str(power) and ev['BUFFER',494]==[actor+'/x'] and
                    ev['READ',494]==[actor+'/x']*2 and ev['CHOICE',494]==[f'{actor}/200/{power-1000}'] and
                    ev['BUFFER',press]==[actor+'/x',actor+'/Orochinagi'],'command prefix')
            if case=='over':
                require(ev['ORDER',496]==[f'touch/{actor}/{peer}/3/1'] and root(497,0)[8]=='1015' and
                        ev['CHOICE',press]==[actor+'/2000/1015'] and root(press,0)[8]=='15' and
                        ev['ORDER',568]==[f'touch/59/{peer}/3/1'],'prior hit must change eligibility')
                continue
            require(root(502,0)[:5]==['0','200','1','0','true'] and
                    ev['READ',press]==[actor+'/Orochinagi']*2+[actor+'/x']*2 and
                    ev['CHOICE',press]==[f'{actor}/200/{power-1000}'] and
                    [(t,v) for (tag,t),v in ev.items() if tag=='ALLOC']==[(246,[actor+'/58/1'])] and
                    all(root(939,i)[0:5:4]==['0','true'] for i in (0,1)),'bad fallback or second Helper')
            paid=whiff.verify_route('fallback-'+case,seat,rows,ev,root,pos,*profiles,
                       approach=(press-3,3),turn=retreat,stock=power-1000)
            if case in CASES:
                hits+=paid
            else:
                require(paid==1,'different peer approach control')
    expected={1:(439660,'fbfd20eab7e65f192dfdb08ef50715ba6ea928a8073956632b88c939bb96a2a8'),
              123:(439662,'6b5fc132e3c1167a909eea2e32b5cf13b252575a14be446ce4211ee8b3b596e4')}
    require(hits==12 and (count,digest.hexdigest())==expected[seed],'native contact matrix')
    print('seed',seed,'rows',count,'linked',len(CASES)*2,'hits',hits,'controls',8,'digest',digest.hexdigest())


if __name__=='__main__':
    cli=ArgumentParser(description=__doc__)
    for k in ('engine','archives','close','session','peer','prior','out'):
        cli.add_argument('--'+k,type=Path,required=True)
    cli.add_argument('--reaction',type=Path,nargs=2,required=True,help='Q235 observer roots with reaction.json')
    cli.add_argument('--capture',action='store_true')
    args=cli.parse_args()
    args.out=args.out.resolve()
    require(not any(args.out.is_relative_to(path.resolve()) for path in
                    (Path(__file__).resolve().parents[2],args.prior,args.archives,args.engine)),
            'private destination required')
    args.out.mkdir(mode=0o700,exist_ok=True)
    frozen=Namespace(**vars(args))
    frozen.out,frozen.repeat=frozen.reaction
    frozen.source=False
    profiles,retreat=reentry.source(frozen)
    for seed,prefix in SEEDS.items():
        pair=[args.out/(prefix+i) for i in 'ab']
        for out,pin in zip(pair,PINS[seed]):
            build=args.prior.resolve()/out.name
            observer=build if args.capture else out
            require(sha256((observer/'Opening.test').read_bytes()).hexdigest()==pin and
                    sha256((observer/'data/system.zss').read_bytes()).hexdigest()==whiff.SYSTEM,
                    'observer or common rule mismatch')
            if args.capture:
                capture(build,out)
        verify(*pair,seed,profiles,retreat)
