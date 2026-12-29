"""Sample BB step expiry and the original -1 reads after standing guard entry."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q183'))
from native_start import OBSERVED, SYSTEM, build, observe, play, require, walk, punch

# Forward steps, Back release, next Back, next release, X. All start at impact.
CASES={
    'expired':(10,593,603,610,610),
    'later':(10,593,604,610,610),
    'lock':(10,593,603,609,609),
    'normal':(10,593,603,611,611),
    'nine':(9,593,603,610,610),
    'far':(0,593,603,610,610),
    'held':(10,597,603,610,610),
    'lift-edge':(10,602,603,610,610),
    'expired-held':(10,603,604,610,610),
    'tap':(10,593,603,604,610),
    'slide':(10,603,608,609,610),
    'keep':(10,610,0,0,610),
    'outside':(-9,593,0,0,0),
}
BB={
    'before':(10,593,601,610,610),
    'last':(10,593,602,610,610),
    'held-last':(10,597,602,610,610),
    'quick':(10,601,602,610,610),
}


def instrument(out,code):
    code=observe(out,code)
    path=out/'src/bytecode.go'
    text=path.read_text()
    marker='ok = found && c.command(pno, cmdPos)'
    require(text.count(marker)==1,'command read hook changed')
    path.write_text(text.replace(marker,marker+r'''
                if c.id<=57 && c.minus == -1 && q133Tick>=592 && q133Tick<=611 {
                    switch cmdName.ToS() {
                    case "BB","x":
                        fmt.Printf("SCAN %d %d/%s/%t/%d/%t\n",q133Tick,c.id,cmdName.ToS(),ok,c.ss.no,c.ctrl())
                    }
                }'''))
    return code


def probe(out,defs):
    for name,(steps,lift,again,up,key) in (CASES|BB).items():
        rest=[walk(589,1,1,'D'),walk(592,lift-592,key='B'),walk(645,15),punch(680),punch(735,1)]
        if steps>0:
            rest.append(walk(535,steps))
        if again:
            rest.append(walk(again,up-again,key='B'))
        if key:
            rest.append(punch(key))
        for seat in (0,1):
            play(out,defs,name,seat,dist=max(-steps,0),rest=rest)



def observations(folder,name,seat,scan=True):
    rows=(folder/f'{name}-{seat}.log').read_text().splitlines()
    require('PASS' in rows,'native session failed')
    tags=OBSERVED|{'TAP'}
    if scan:
        tags.add('SCAN')
    return [r for r in rows if r.partition(' ')[0] in tags]


def verify(out,repeat=None,previous=None):
    for path,pin in [('data/system.zss',SYSTEM),
                     ('src/input.go','8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'),
                     ('data/common1.cns.zss','d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0')]:
        require(sha256((out/path).read_bytes()).hexdigest()==pin,'changed source '+path)
    if repeat:
        require(out.resolve()!=repeat.resolve(),'expected an independent capture')
    digest=sha256()
    count=0
    for name,(steps,lift,again,up,key) in (CASES|BB).items():
        for seat in (0,1):
            rows=observations(out,name,seat)
            digest.update(('\n'.join(rows)+'\n').encode())
            count+=len(rows)
            if repeat:
                require(rows==observations(repeat,name,seat),'unequal observations '+name)
            k,p=56+seat,57-seat
            events={}
            for row in rows:
                tag,_,rest=row.partition(' ')
                if tag in ('STEP','FALL','LEDGER','LIFT','TAP','KEYS','SCAN','ORDER','ELIGIBLE','NEST','ACTIVE'):
                    tick,_,value=rest.partition(' ')
                    events.setdefault((tag,int(tick)),[]).append(value)
            def own(tag,t):
                return [v.split('/')[1:] for v in events.get((tag,t),[]) if v.startswith(f'{k}/')]
            def roots(t):
                return [v.split(':')[0].split('/') for v in events['STEP',t][0].split()[6:8]]
            def flag(b):
                return str(b).lower()
            require(all(len(events.get((tag,t),[]))==1 for tag in ('STEP','FALL','LEDGER','LIFT')
                        for t in range(940)),'incomplete session')
            for t in range(592,612):
                held=t<lift or again<=t<up
                dash=name in BB and t==again
                require(own('KEYS',t)==[[flag(held),'false',flag(dash),flag(t==key)]],'command flags')
                (tap,)=own('TAP',t)
                require((int(tap[1])>0)==held and tap[2]=='10' and int(tap[-1])==int(dash),'physical buffer')
                # Compare reads made by the original -1 with the command
                # sample. A recognized BB is still read before the X tests.
                scans=own('SCAN',t)
                require(scans and scans[0][:2]==['BB',flag(dash)] and
                        all(s[1]==flag(t==key) for s in scans if s[0]=='x'),'negative state command order')
                if dash:
                    require(scans[0][2:]==['150','false'] and roots(t)[0][0]=='150','BB cannot escape shake')
                if again and name not in BB and t==again:
                    require(tap[1:6]==['1','10','0','true','false'],'second edge must start a fresh prefix')
                if t==602 and name not in BB:
                    require(tap[3:6]==['0','false','false'],'old prefix did not expire')
                if again and name not in BB and t==key:
                    require(tap[3:6]==[str(key-again),'false','false'],'X must break the strict prefix')
            require(all(roots(t)[0][0]!='105' for t in range(592,637)),'unexpected back step')
            payments=[]
            if steps<0:
                require(not own('ELIGIBLE',592) and roots(592)[0][:4]==['120','0','1','120'] and
                        roots(598)[0][:2]==['0','140'],'miss drift')
            else:
                require(own('ELIGIBLE',592)==[['120','true','true','7']] and
                        roots(592)[0][:4]==['150','120','0','120'] and
                        roots(593)[0][7:9]==['1000','23'] and roots(593)[1][8]=='171' and
                        roots(602)[0][:4]==['150','120','10','150'] and
                        roots(603)[0][:4]==['151','150','1','150'],'guard handoff or shake')
                require([s for s in own('SCAN',610) if s[0]=='BB']==[
                    ['BB','false','151','false'],['BB','false','140','true']] and
                    len(own('NEST',610))==1 and own('ACTIVE',key)==[['true','true','0']],
                    'ordinary and nested reads on return')
                require(roots(610)[0][0]==('200' if key==610 else '140') and
                        roots(611)[0][0]==('140' if key==609 else '200'),'reversal selection')
                payments.extend([f'ORDER 592 touch/{p}/{k}/3/2',f'ORDER 593 attack/{p}/8',f'ORDER 593 receive/{k}/7'])
                if key>=610 and steps==10:
                    payments.extend([f'ORDER {key+2} touch/{k}/{p}/3/1',f'ORDER {key+3} attack/{k}/16',
                                     f'ORDER {key+3} damage/{p}/23',f'ORDER {key+3} receive/{p}/13'])
            payments.extend([f'ORDER 682 touch/{k}/{p}/3/1',f'ORDER 683 attack/{k}/16',
                             f'ORDER 683 damage/{p}/23',f'ORDER 683 receive/{p}/13',
                             f'ORDER 737 touch/{p}/{k}/3/1',f'ORDER 738 attack/{p}/21',
                             f'ORDER 738 damage/{k}/30',f'ORDER 738 receive/{k}/18'])
            require([r for r in rows if r.startswith('ORDER ') and int(r.split()[1])>=590]==payments,
                    'contact, damage or meter chronology')
            require(all(f[0]=='0' and f[4]=='true' for t in (636,763,939) for f in roots(t)),
                    'incomplete recovery')
    if previous:
        for old,new in [('impact-hold','keep'),('miss','outside'),('repeat-start','last')]:
            for seat in (0,1):
                require(observations(previous,old,seat,False)==observations(out,new,seat,False),
                        'earlier evidence changed '+old)
        print('identical Q183 sessions',6)
    require(digest.hexdigest()=='4a6c52901b248fcda43dd98107983ad96222c25ea16f9095ae28bf81cc72f38b',
            'native guard or command observations changed')
    print('observations',count,digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    parser.add_argument('--repeat',type=Path,help='independent Q184 capture')
    parser.add_argument('--previous',type=Path,help='frozen Q183 capture')
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,instrument)
    probe(out,defs)
    verify(out,a.repeat,a.previous)
