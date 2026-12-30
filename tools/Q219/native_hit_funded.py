"""Two-source observations of a paid ground hit between Helper lifetimes."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from native_whiff_fallback import PINS, SEEDS, plan, play, control_rows, require, whiff

# Q239 contains two independent runs of over and its one-step-shorter
# control per seed. Only the two neighbours and the empty-stock test are new.
EXTRA={'early':(1999,517),'late':(1999,519),'empty':(1000,518)}


def capture(prior,out):
    out.mkdir(mode=0o700)
    for name in ('chars','data','q74-headless.ini','Opening.test'):
        (out/name).symlink_to(prior/name)
    defs=[str(next((out/'chars'/role).rglob('*.def'))) for role in ('subject','peer')]
    opening,rest=plan('over')
    for case,(stock,press) in EXTRA.items():
        keys=[(r,t+press-518,n,k) for r,t,n,k in rest]
        for seat in (0,1):
            play(out,defs,case,seat,opening=opening,rest=keys,compressed=True,power=stock)


def verify(a,b,case,seat,seed):
    rows,ev,r,_=control_rows(a,b,case,seat)
    actor,peer=56+seat,57-seat
    power,press=EXTRA.get(case,(1999,518))
    opening,rest=plan('over')
    expected={}
    for role,begin,n,key in opening+[(i,t+press-518,n,k) for i,t,n,k in rest]:
        fwd=8>>(role^seat)
        for t in range(begin,begin+n):
            expected[role,t]={'F':fwd,'B':12-fwd,'X':128}[key]
    require(ev['STEP',0][0].split()[2]=={1:'1264817709',123:'953755623'}[seed] and
            all(list(map(int,ev['STEP',t][0].split()[:2]))==
                [expected.get((i,t),0) for i in (0,1)] for t in range(386,940)),'seed or physical input')
    def events(tag):
        return [(t,s) for (k,t),v in ev.items() if k==tag for s in v]
    funded=power==1999
    carry=power-1000
    x,cmd=f'{actor}/x',f'{actor}/Orochinagi'
    require(events('CHOICE')==[(198,f'{actor}/2000/{power}'),(494,f'{actor}/200/{carry}'),
                                (press,f'{actor}/{2000 if funded else 200}/{carry+16}')] and
            ev['BUFFER',494]==[x] and ev['READ',494]==[x,x] and ev['BUFFER',press]==[x,cmd] and
            ev['READ',press]==[cmd,cmd]+([] if funded else [x,x]),'source command or stock')
    require(r(385,1)[7:9]==['950','150'] and r(496,1)[:3]==['5000','0','0'] and
            r(497,1)[7:9]==['927','163'] and r(510,0)[:3]==['0','200','1'] and
            ev['AIR',496]==[f'{actor}/{peer}/3e055c00/41900000'],'first hit')
    if case=='over':
        stages={'BRAKE','NEG','BUFFER','READ','CHOICE','ENTER','STEP','AUX'}
        observed=[line.split()[0] for line in rows if line.split()[0] in stages and line.split()[1]=='518']
        require(observed==['BRAKE','NEG','BUFFER','BUFFER','READ','READ','CHOICE','ENTER','STEP','AUX'] and
                ev['BRAKE',518][0].split('/')[1:6]==['20','0','3',*r(517,0)[5:7]] and
                ev['NEG',518][0].split('/')[1:6]==['0','20','0',*r(517,0)[5:7]] and
                ev['ENTER',518][0].split('/')[1:6]==['2000','0','0',r(517,0)[5],'00000000'] and
                ev['AUX',518][0].startswith('0/-33/32/') and ev['AUX',519][0].startswith('32/32/31/') and
                r(517,1)[0]=='5001' and r(518,1)[:5]==['0','5001','1','0','true'],
                'release, command, pause and receiver slot order')
    release=550 if case=='early' else 518
    require(all(r(t,1)[0]=='5001' for t in range(507,release)) and
            r(release,1)[:3]==['0','5001','1'],'ground reaction handoff')
    alloc=[(246,f'{actor}/58/1')]
    retire=[(298,'58/2000')]
    writes=[(248,f'touch/58/{peer}/3/1'),(249,f'damage/{peer}/250'),(249,f'receive/{peer}/150'),
            (496,f'touch/{actor}/{peer}/3/1'),(497,f'attack/{actor}/16'),
            (497,f'damage/{peer}/23'),(497,f'receive/{peer}/13')]
    if funded:
        alloc.append((press+48,f'{actor}/59/1'))
        retire.append((press+100,'59/2000'))
        writes.extend([(press+50,f'touch/59/{peer}/3/1'),(press+51,f'damage/{peer}/250'),
                       (press+51,f'receive/{peer}/150')])
        require(r(press,0)[:3]==['2000','0','1'] and r(press+34,0)[:3]==['2010','2000','1'] and
                r(press+118,0)[:3]==['0','2010','1'] and r(press+187,1)[:3]==['0','5120','1'] and
                r(press+50,1)[7:9]==['927','163'] and r(press+51,1)[7:9]==['677','313'] and
                len(events('PUSH'))==8,'second contact, slide or recovery')
    require(events('ORDER')==writes and events('ALLOC')==alloc and events('RETIRE')==retire and
            all(r(t,0)[8]==str(power-1000*(t>=198)+16*(t>=497)-1000*(funded and t>=press))
                for t in range(940)) and all(r(939,i)[0:5:4]==['0','true'] for i in (0,1)),
            'debit, lifetime or duplicated hit')
    return rows


if __name__=='__main__':
    cli=ArgumentParser(description=__doc__)
    cli.add_argument('--prior',type=Path,required=True,help='verified Q239 sample directory')
    cli.add_argument('--out',type=Path,required=True)
    cli.add_argument('--capture',action='store_true')
    args=cli.parse_args()
    out=args.out.resolve()
    prior=args.prior.resolve()
    require(not out.is_relative_to(Path(__file__).resolve().parents[2]) and
            not out.is_relative_to(prior),'use a private directory outside Q239')
    out.mkdir(mode=0o700,exist_ok=True)
    for seed,prefix in SEEDS.items():
        digest=sha256()
        count=0
        for i,pin in zip('ab',PINS[seed]):
            src=prior/(prefix+i)
            require(sha256((src/'Opening.test').read_bytes()).hexdigest()==pin and
                    sha256((src/'data/system.zss').read_bytes()).hexdigest()==whiff.SYSTEM,'observer')
            if args.capture:
                capture(src,out/src.name)
        for seat in (0,1):
            for case in ['over',*EXTRA]:
                base=prior if case=='over' else out
                rows=verify(base/(prefix+'a'),base/(prefix+'b'),case,seat,seed)
                digest.update(('\n'.join(rows)+'\n').encode())
                count+=len(rows)
        expected={1:(108950,'b257c832050ae6d05d192b6b0d97889217dc6f070db7ad0dc8777863f66201b2'),
                  123:(108952,'6728cd077efef430bd83d08d369d29e98e77dc656e59b808c162147627b9eaf3')}
        require((count,digest.hexdigest())==expected[seed],'changed hit-funded sample')
        print(seed,count,digest.hexdigest())
