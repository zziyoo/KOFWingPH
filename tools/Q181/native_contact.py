"""Check input, guard recomputation and hit resolution in two natural root slots."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q180'))
from native_standing import SYSTEM, build, observe, play, require, walk, punch


def instrument(out,code):
    code=observe(out,code)
    path=out/'src/char.go'
    source=path.read_text()
    # Sample the real flag after actionRun processes keys and again in update.
    flag=r'''if q133Tick>=590 && q133Tick<=611 && c.id<=57 {
            fmt.Printf("TAG %d %d/%d/%t/%t/%t\n",q133Tick,c.id,c.ss.no,
                c.cmd[0].Buffer.Bb>0,c.inGuardState(),c.scf(SCF_guard))
        }
        '''
    guards='\t\t\tif c.inGuardState() {\n\t\t\t\tc.setSCF(SCF_guard)\n\t\t\t}'
    marker='// Automatically choose high or low in case of auto guard'
    require(source.count(guards)==1 and source.count(marker)==1,'guard observation drift')
    source=source.replace(guards,flag.replace('TAG','READY')+guards+'\n'+flag.replace('TAG','UPDATE'))
    mark='// Run state +1'
    require(source.count(mark)==1,'post-body site')
    source=source.replace(mark,flag.replace('TAG','ACTION')+mark)
    path.write_text(source.replace(marker,r'''if q133Tick>=590 && q133Tick<=611 && getter.id<=57 {
        fmt.Printf("ELIGIBLE %d %d/%d/%t/%t/%d\n",q133Tick,getter.id,getter.ss.no,
            getter.scf(SCF_guard),canguard,hd.guardflag)
    }
    '''+marker))
    return code


# Approach (>0 subject walks forward, <0 peer retreats), Back down/up,
# optional second press, final lift, and single X. All end times exclusive.
CASES={
    'before':(10,590,591,0,0,0),
    'before-far':(0,590,591,0,0,0),
    'on':(10,591,592,0,0,610),
    'on-short':(10,591,592,0,0,609),
    'on-late':(10,591,592,0,0,611),
    'on-nine':(9,591,592,0,0,610),
    'on-far':(0,591,592,0,0,610),
    'after':(10,591,593,0,0,610),
    'hold':(10,591,610,0,0,610),
    'renew':(10,591,592,603,610,610),
    'renew-late':(10,591,592,606,611,611),
    'renew-far':(9,591,592,608,610,610),
    'whiff':(-9,591,592,0,0,0)
}
CONTROLS={
    'double':(10,591,592,601,610,610),
    'margin':(10,591,592,602,610,610),
    'late-start':(10,592,593,0,0,610),
}


def probe(out,defs):
    for name,(n,start,end,retake,release,key) in (CASES|CONTROLS).items():
        rest=[walk(589,1,1,'D'),walk(start,end-start,key='B'),walk(645,15),punch(680),punch(735,1)]
        if n>0:
            rest.append(walk(535,n))
        if retake:
            rest.append(walk(retake,release-retake,key='B'))
        if key:
            rest.append(punch(key))
        for seat in (0,1):
            play(out,defs,name,seat,dist=max(-n,0),rest=rest)


# Select simulation observations only. VM diagnostics include unstable
# warning argument order, and the Go test runner also prints elapsed time.
OBSERVED=set(('RESET BIRTH STEP LEDGER FALL BIND HIT LIFT BANK OPERAND AUX REQUEST ORDER ALLOC RETIRE '
              'CHOICE BODY AIR PUSH BRAKE NEG ENTER READ BUFFER PRE RUN POST EXIT LOW KEYS PLUS '
              'NEST MAPS ACTIVE ACTION READY UPDATE ELIGIBLE').split())


def verify(out):
    require(sha256((out/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'different system rules')
    digest=sha256()
    for name,(steps,start,end,retake,release,key) in (CASES|CONTROLS).items():
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_text().splitlines()
            k,p=56+seat,57-seat
            events={}
            for i,row in enumerate(rows):
                tag=row.partition(' ')[0]
                if tag not in OBSERVED:
                    continue
                digest.update((row+'\n').encode())
                if tag in ('STEP','FALL','LIFT','LEDGER','ORDER','KEYS','ACTION','READY','UPDATE','AIR',
                           'ELIGIBLE','NEST','PRE','RUN','POST','PLUS','MAPS','ACTIVE','EXIT'):
                    _,tick,value=row.split(' ',2)
                    events.setdefault(tag,{}).setdefault(int(tick),[]).append((i,value))
            require('PASS' in rows and all(set(events[tag])==set(range(940))
                    for tag in ('STEP','FALL','LEDGER','LIFT')),'incomplete native run')

            def phase(tag,t=592):
                (item,)=((i,r) for i,r in events[tag][t] if r.startswith(f'{k}/'))
                return item

            def roots(t):
                return [s.partition(':')[0].split('/') for s in events['STEP'][t][0][1].split()[6:8]]

            def values(tag,t):
                return [r for _,r in events.get(tag,{}).get(t,[])]

            def flag(b):
                return str(b).lower()

            # Inspect the command sample separately from eligibility.
            early=end==591
            miss=steps<0
            state=0 if early else 120 if start==592 else 140 if end==592 else 130
            back=start<=592<end
            order=[phase(t)[0] for t in ('PRE','KEYS','RUN','POST','PLUS','ACTION','MAPS','EXIT','READY','UPDATE')]
            require(order==sorted(order),'unexpected order of the guard pass')
            for t in range(590,612):
                held=start<=t<end or retake<=t<release
                require(phase('KEYS',t)[1]==f'{k}/{flag(held)}/false/{flag(name=="double" and t==601)}/{flag(t==key)}',
                        'unexpected direction, dash or X')
            for tag in ('ACTION','READY','UPDATE'):
                enabled=not early if tag=='UPDATE' else back
                require(phase(tag)[1]==f'{k}/{state}/{flag(back)}/{flag(not early)}/{flag(enabled)}',
                        'guard recomputation drift')
            if early:
                require(phase('POST',590)[1]==f'{k}/20/0/0/21/true' and
                        phase('PRE',591)[1]==f'{k}/0/20/0/21/true' and
                        phase('POST',591)[1]==f'{k}/0/20/0/0/true','walk exit drift')
            elif state==140:
                require(phase('RUN')[1]==f'{k}/120/0/1/120/true' and
                        phase('POST')[1]==f'{k}/140/130/0/140/true','missing positive state transfers')

            payments=[]
            if miss:
                require(not values('ELIGIBLE',592) and not values('AIR',592) and
                        roots(592)[0][:4]==['140','130','1','140'] and
                        roots(597)[0][:2]==['0','140'],'guard exit without impact')
            else:
                enabled=flag(not early)
                require(values('ELIGIBLE',592)==[f'{k}/{state}/{enabled}/{enabled}/7'] and
                        order[-1]<events['AIR'][592][0][0]<phase('ELIGIBLE')[0]<events['ORDER'][592][0][0]
                        <events['STEP'][592][0][0],'eligibility or collision order')
                require(roots(592)[0][:4]==['5000' if early else '150',str(state),'0',str(state)],
                        'previous state or collision animation')
                payments.append(f'ORDER 592 touch/{p}/{k}/3/{1 if early else 2}')
                if early:
                    payments.extend([f'ORDER 593 attack/{p}/17',f'ORDER 593 damage/{k}/25',f'ORDER 593 receive/{k}/15'])
                    require(roots(614)[0][:2]==['0','5001'],'direct hit never recovered')
                else:
                    payments.extend([f'ORDER 593 attack/{p}/8',f'ORDER 593 receive/{k}/7'])
                    require(roots(593)[0][3]=='150' and roots(603)[0][:2]==['151','150'] and
                            phase('NEST',610)[1]==f'{k}/140/0/true/true/true/0/0/1/true/false' and
                            phase('ACTIVE',key)[1]==f'{k}/true/true/0','guard shake, return or input changed')
                    if steps==10 and key>=610:
                        payments.extend([f'ORDER {key+2} touch/{k}/{p}/3/1', f'ORDER {key+3} attack/{k}/16',
                                         f'ORDER {key+3} damage/{p}/23',f'ORDER {key+3} receive/{p}/13'])
            payments.extend([f'ORDER 682 touch/{k}/{p}/3/1',f'ORDER 683 attack/{k}/16',
                             f'ORDER 683 damage/{p}/23',f'ORDER 683 receive/{p}/13',
                             f'ORDER 737 touch/{p}/{k}/3/1',f'ORDER 738 attack/{p}/21',
                             f'ORDER 738 damage/{k}/30',f'ORDER 738 receive/{k}/18'])
            require([r for r in rows if r.startswith('ORDER ') and int(r.split()[1])>=590]==payments,
                    'damage, meter or payment chronology')
            require(all(f[0]=='0' and f[4]=='true' for t in (636,763,939) for f in roots(t)) and
                    roots(645)[0][0]=='20' and roots(680)[0][0] in ('200','205') and roots(735)[1][0]=='200',
                    'missing control or follow-up attacks')
    require(digest.hexdigest()=='2efbab0ffe6b9477e681257ea75e8ed7d3d1d9270a3b06197ea26c81ff09e840',
            'native contact observations changed')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,instrument)
    probe(out,defs)
    verify(out)
