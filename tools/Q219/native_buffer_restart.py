"""Observe command completion, a new edge after consumption, and actual expiry."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys
import native_after_whiff as prev
from native_wall import play,walk,punch,control_rows,require

# Previous release F494. Each input script starts at the actual opening.
CASES={
    'restart': (50,61,517,1),'one-before': (50,61,516,1),'one-after': (50,61,518,1),
    'first': (50,61,505,1),'middle': (50,61,510,1),
    'miss': (49,60,515,3),'stride': (49,60,514,4),
    'far': (50,61,510,8),'near': (50,61,509,9),
}
LIMITS={'locked':(50,61,502,1),'earliest':(50,61,503,1),'guard':(50,61,504,1)}
EXTRA={'back':(517,'B'),'changed':(517,'FB'),'repeat':(515,'FBF')}
STOCK={'stock':2000,'below':1999}
DELAY={'time24':24,'time25':25,'time26':26,'tail24':36,'tail25':37,'tail26':38}
TURN={'turn24':24,'turn25':25,'turn26':26}
NAMES=tuple(CASES|LIMITS|EXTRA|STOCK|DELAY|TURN)

def plan(name):
    a,b,start,n=(CASES|LIMITS).get(name,(50,61,517,1))
    base=[walk(386,a),walk(493-b,b,1),walk(480,1),walk(481,12,key='B'),walk(493,1),punch(494)]
    if name in STOCK:return base,[]
    if name in TURN:
        n=TURN[name]
        return [walk(480,1),walk(481,n,key="B"),walk(481+n,1),punch(482+n)],[]
    if name in DELAY:
        return [walk(480,1),walk(481,12,key='B'),walk(493,1),punch(481+DELAY[name])],[]
    if name in EXTRA:
        start,keys=EXTRA[name]
        return base,[walk(start+i,1,key=k) for i,k in enumerate(keys)]+[punch(start+len(keys))]
    return base,[walk(start,n),punch(start+n)]

def capture(build,out):
    require(build.is_dir() and not out.exists(),'new private destination required')
    out.mkdir(mode=0o700)
    for item in ('Opening.test','chars','data','q74-headless.ini'):
        (out/item).symlink_to(build/item)
    defs=[str(next((out/'chars'/x).rglob('*.def'))) for x in ('subject','peer')]
    for name in NAMES:
        keys,rest=plan(name)
        for seat in (0,1):
            play(out,defs,name,seat,opening=keys,rest=rest,compressed=True,power=STOCK.get(name,1000))


def contract(args):
    import re
    from native_wall import PINS,archive_inputs,build_ir
    sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q173'))
    from release_product import compile_release
    require(sha256(compile_release(args.archives,args.engine)).hexdigest()==
            '2b382580a9a03a5c0644dad9f3fa649465c2b7e7b142f90b6390b4a53e546ecc','different CMD profile')
    path,=[p for p in args.archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PINS[0][0]]
    src,air,missing,_=archive_inputs(path,ikemen_root=args.engine,act_request='1')
    require(not missing,'incomplete command source')
    state,=[s for s in build_ir(src,air)['states'] if s['number']==-1]
    links=[(c['line'],dict(c['entries'])['value'],
            [re.sub(r'\s+','',v.lower()) for k,v in c['entries'] if k=='triggerall'])
           for c in state['controllers'] if c['type']=='changestate' and c['line'] in (511,1090,1101)]
    require([(line,target) for line,target,_ in links]==[(511,'2000'),(1090,'205'),(1101,'200')],
            'different -1 order')
    require('command="orochinagi"' in links[0][2] and
            '(var(5)=1&&lifemax/life>4)||(power>=1000&&var(7)<=0)' in links[0][2] and
            all('command="x"' in t for _,_,t in links[1:]) and 'p2bodydistx<18' in links[1][2],
            'different command or stock criteria')
    return prev.profiles(args)


def verify(args):
    pins=['8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db',
          '8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994']
    require([sha256((p/'Opening.test').read_bytes()).hexdigest() for p in (args.out,args.repeat)]==pins
            and all(sha256((p/'data/system.zss').read_bytes()).hexdigest()==prev.SYSTEM
                    for p in (args.out,args.repeat)),'different observers or rules')
    profiles=contract(args)
    digest=sha256()
    count=hits=compared=0
    for seat in (0,1):
        actor=str(56+seat)
        for case in NAMES:
            rows,ev,root,pos=control_rows(args.out,args.repeat,case,seat)
            digest.update(('\n'.join(rows)+'\n').encode())
            count+=len(rows)
            codes={'F':8>>seat,'B':4<<seat,'X':128}
            samples={}
            for role,begin,length,key in sum(plan(case),[]):
                for t in range(begin,begin+length):
                    samples[role,t]=codes[key] if role==0 or key=='X' else 12-codes[key]
            for t in range(386,940):
                require(list(map(int,ev['STEP',t][0].split()[:2]))==
                        [samples.get((i,t),0) for i in (0,1)],'unexpected physical sample')
            buttons=sorted(t for (role,t),k in samples.items() if role==0 and k==128)
            for i,t in enumerate(buttons):
                special=(case=='repeat' or i==0 and case not in ('turn25','turn26','tail26'))
                amount=STOCK.get(case,1000)-1000
                request=[actor+'/x']+[actor+'/Orochinagi']*int(special)
                read=[actor+'/Orochinagi']*int(special)*2+[actor+'/x']*(0 if amount==1000 else 1 if i==1 and case=='near' else 2)
                action=2000 if amount==1000 else 205 if i==1 and case=='near' else 200
                require(ev['BUFFER',t]==request and ev['READ',t]==read and
                        ev['CHOICE',t]==[f'{actor}/{action}/{amount}'] and int(root(t,0)[0])==action,
                        'command or transfer '+str((case,seat,t)))
                if t==518 and case=='restart':
                    order=[r.split()[0] for r in rows if r.split(' ')[1]=='518' and
                           r.split()[0] in ('BRAKE','NEG','BUFFER','READ','BODY','CHOICE','ENTER','STEP')]
                    require(order==['BRAKE','NEG','BUFFER','READ','BODY','READ','CHOICE','ENTER','STEP'],
                            'wrong same-frame order')
            if case in CASES or case in ('earliest','guard'):
                hits+=prev.verify_route(case,seat,rows,ev,root,pos,*profiles,
                                        approach=(CASES|LIMITS)[case][-2:])
                compared+=1
            elif case=='stock':
                require(root(494,0)[8]=='0' and ev['ORDER',545]==[f'damage/{57-seat}/250',f'receive/{57-seat}/150'],
                        'missing second super payment')
            elif case=='repeat':
                require(('AIR',520) in ev and root(521,1)[7]=='927','repeated full command fallback')
            else:
                require(not any(k=='ORDER' and t>=480 for k,t in ev),'unproved extra payment')
            require(all(root(939,r)[0:5:4]==['0','true'] for r in (0,1)),'native recovery')
    require((len(NAMES)*2,count,compared,hits)==(52,715570,22,20) and
            digest.hexdigest()=='032bf39fd6e0bdc066818c39dd8ae5930561f3584d05e12e416c604be2227bce',
            'changed command evidence')
    print('cases',len(NAMES)*2,'rows',count,'compared',compared,'hits',hits,'SHA256',digest.hexdigest())


if __name__=='__main__':
    cli=ArgumentParser(description=__doc__)
    for key in ('archives','engine','close','session','peer','out','repeat'):
        cli.add_argument('--'+key,type=Path,required=True)
    cli.add_argument('--source',type=Path,nargs=2,help='private independent Q193 observer directories')
    args=cli.parse_args()
    if args.source:
        for build,out in zip(args.source,(args.out,args.repeat)):
            require(not any(out.resolve().is_relative_to(p.resolve()) for p in
                            (Path(__file__).resolve().parents[2],args.archives,args.engine)),
                    'private destination required')
            capture(build.resolve(),out.resolve())
    verify(args)
