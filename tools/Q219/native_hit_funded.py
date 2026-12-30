"""Two-source observations of a paid ground hit between Helper lifetimes."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from native_whiff_fallback import PINS, SEEDS, plan, play, control_rows, require, whiff

# Q239 contains two independent runs of over and its one-step-shorter
# control per seed. Only the two neighbours and the empty-stock test are new.
EXTRA={'early':(1999,517),'late':(1999,519),'empty':(1000,518)}
# Native-only neighbours immediately outside the new host's input window.
ADJACENT={f'edge-{press}':(1999,press) for press in (516,520)}


def capture(prior,out,cases=EXTRA):
    out.mkdir(mode=0o700)
    for name in ('chars','data','q74-headless.ini','Opening.test'):
        (out/name).symlink_to(prior/name)
    defs=[str(next((out/'chars'/role).rglob('*.def'))) for role in ('subject','peer')]
    opening,rest=plan('over')
    for case,(stock,press) in cases.items():
        keys=[(r,t+press-518,n,k) for r,t,n,k in rest]
        for seat in (0,1):
            play(out,defs,case,seat,opening=opening,rest=keys,compressed=True,power=stock)


def verify_slots(ev,root,seat,press):
    """Compare pre-action clocks to the actual return, only in the observer."""
    fwd=8>>seat
    # Locate the sampled command and receiver exit independently. A paused
    # receiver cannot consume a ground-hit slot even when the owner moves.
    action=next(t for t in range(1,940) if root(t-1,0)[:2]==['20','0'] and
                root(t-1,1)[0] in ('5001','0') and
                int(ev['STEP',t][0].split()[0])==128 and
                any(value.endswith('/Orochinagi') for value in ev.get(('BUFFER',t),[])) and
                root(t-1,1)[1] in ('5000','5001'))
    require(action==press,'unexpected fresh X')
    keys=[fwd,12-fwd,fwd,128]
    first=action-len(keys)+1
    release=next(t for t in range(first,940) if root(t,1)[:3]==['0','5001','1'])
    paused=sum(int(ev['AUX',t][0].split('/')[0])>0 for t in range(action+1,release))
    gap=release-action-paused
    require(abs(gap)<=2,'outside measured receiver slots')
    for offset,key in enumerate(keys):
        t=first+offset
        a,b=root(t-1,0),root(t-1,1)
        require(int(ev['STEP',t][0].split()[0])==key and a[4]=='true' and
                (a[:2]==['0','200'] if not offset else
                 a[:4]==['20','0',str(offset),'20' if keys[offset-1]==fwd else '21']),
                'uncontrolled or mismatched walk edge')
        if b[0]=='5001':
            shake,hit=map(int,ev['LEDGER',t-1][0].split()[1].split('/')[12:14])
            require(shake==0 and b[4]=='false','unexpected active shake or control')
            remaining=hit+1
        else:
            require(b[:2]==['0','5001'] and b[4]=='true','missing returned control')
            remaining=-int(b[2])
        require(remaining-(len(keys)-1-offset)==gap,'receiver and physical command divergence')
    return release


def verify(a,b,case,seat,seed):
    rows,ev,r,_=control_rows(a,b,case,seat)
    actor,peer=56+seat,57-seat
    power,press=(EXTRA|ADJACENT|{'over':(1999,518)})[case]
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
    if funded:
        stages={'BRAKE','NEG','BUFFER','READ','CHOICE','ENTER','STEP','AUX'}
        observed=[line.split()[0] for line in rows if line.split()[0] in stages and line.split()[1]==str(press)]
        require(observed==['BRAKE','NEG','BUFFER','BUFFER','READ','READ','CHOICE','ENTER','STEP','AUX'] and
                ev['BRAKE',press][0].split('/')[1:6]==['20','0','3',*r(press-1,0)[5:7]] and
                ev['NEG',press][0].split('/')[1:6]==['0','20','0',*r(press-1,0)[5:7]] and
                ev['ENTER',press][0].split('/')[1:6]==['2000','0','0',r(press-1,0)[5],'00000000'] and
                ev['AUX',press][0].startswith('0/-33/32/') and ev['AUX',press+1][0].startswith('32/32/31/'),
                'release, command, pause and receiver slot order')
        frozen=press<518
        start=['5001','5000',str(press-506),'5005','false'] if frozen else [
            '0','5001',str(1+press-518),'0','true']
        targets=f'1/{peer}/0/-1 0/-1/1/{actor}' if frozen else '0/-1/0/-1 0/-1/0/-1'
        def links(t):
            return ' '.join('/'.join(v.split('/')[6:10]) for v in ev['LEDGER',t][0].split())
        require(r(press,1)[:5]==start and links(press)==targets and
                all(r(press+i,1)==r(press,1) and ev['LEDGER',press+i]==ev['LEDGER',press] and
                    r(press+i,0)[:3]==['2000','0',str(i+1)] and
                    ev['AUX',press+i][0].startswith(f'{33-i}/32/{32-i}/false/true/')
                    for i in range(1,33)) and
                ev['AUX',press+33][0].startswith('0/32/0/false/false/') and
                (links(press+33)==targets and r(press+33,1)[:5]==['5001','5000','11','5005','false']
                 if press==516 else links(press+33)=='0/-1/0/-1 0/-1/0/-1' and
                 r(press+33,1)[:5]==['0','5001',str(press-516),'0','true']),
                'receiver, target link or caster advanced in the wrong slot')
    release=verify_slots(ev,r,seat,press)
    require(release==(550 if press<518 else 518) and all(r(t,1)[0]=='5001' for t in range(507,release)) and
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
    cli.add_argument('--adjacent',action='store_true',help='also check the two native-only controls')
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
                capture(src,out/src.name,EXTRA|ADJACENT if args.adjacent else EXTRA)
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
        if args.adjacent:
            digest=sha256()
            count=0
            for seat in (0,1):
                for case in ADJACENT:
                    rows=verify(out/(prefix+'a'),out/(prefix+'b'),case,seat,seed)
                    digest.update(('\n'.join(rows)+'\n').encode())
                    count+=len(rows)
            edge_pins={1:'74a59b036f0b1509729f73b76f1653b237149970a208b2c59b7a736d9f2a0ab7',
                       123:'ec3235de888d35d1c27baa393ef25ff9537d4f12d32e9c8c54f6dde1df69cc01'}
            require(count==54244 and digest.hexdigest()==edge_pins[seed],'changed native-only edge')
            print('native-only',seed,count,digest.hexdigest())
