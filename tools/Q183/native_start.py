"""Observe first Back in late guard and BB expiry on the original input stream."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q181'))
from native_contact import OBSERVED, SYSTEM, build, instrument, play, require, walk, punch

# Initial movement, first Back and lift, physical X, optional re-press and last lift.
CASES={
    'prior':(10,591,593,610,0,0),
    'impact':(10,592,593,610,0,0),
    'impact-early':(10,592,593,609,0,0),
    'impact-late':(10,592,593,611,0,0),
    'impact-hold':(10,592,610,610,0,0),
    'impact-nine':(9,592,593,610,0,0),
    'impact-far':(0,592,593,610,0,0),
    'after':(10,593,594,0,0,0),
    'none':(10,0,0,0,0,0),
    'miss':(-9,592,593,0,0,0),
    'edge':(10,591,592,610,602,610),
    'edge-late':(10,591,592,611,602,611),
    'edge-nine':(9,591,592,610,602,610),
    'safe':(10,591,592,610,603,610),
}
CONTROLS={'double':(10,591,592,610,601,610),'repeat-start':(10,592,593,610,602,610)}


def observe(out,code):
    code=instrument(out,code)
    path=out/'src/char.go'
    text=path.read_text()
    marker='fmt.Printf("KEYS %d'
    require(text.count(marker)==1,'guard command site changed')
    path.write_text(text.replace(marker,r'''if q133Tick<=611 {
                b:=c.cmd[0].Buffer
                for _,cmd:=range c.cmd[c.playerNo].Get("BB") {
                    fmt.Printf("TAP %d %d/%d/%d/%d/%d/%t/%t/%t/%d\n",q133Tick,c.id,b.Bp,b.Bb,
                        cmd.maxtime,cmd.curtime,cmd.completed[0],cmd.completed[1],cmd.completeframe,cmd.curbuftime)
                }
            }
            '''+marker))
    return code


def probe(out,defs):
    for name,(n,start,up,key,again,lift) in (CASES|CONTROLS).items():
        rest=[walk(589,1,1,'D'),walk(645,15),punch(680),punch(735,1)]
        if n>0:
            rest.append(walk(535,n))
        if start:
            rest.append(walk(start,up-start,key='B'))
        if again:
            rest.append(walk(again,lift-again,key='B'))
        if key:
            rest.append(punch(key))
        for seat in (0,1):
            play(out,defs,name,seat,dist=max(-n,0),rest=rest)



def verify(out):
    require(sha256((out/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'different system rules')
    require(sha256((out/'src/input.go').read_bytes()).hexdigest()==
            '8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37','different command timer')
    require(sha256((out/'data/common1.cns.zss').read_bytes()).hexdigest()==
            'd801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0','different guard states')
    digest=sha256()
    for name,(steps,start,up,key,again,lift) in (CASES|CONTROLS).items():
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_text().splitlines()
            k,p=56+seat,57-seat
            events={}
            for i,row in enumerate(rows):
                tag=row.partition(' ')[0]
                if tag!='TAP' and tag not in OBSERVED:
                    continue
                digest.update((row+'\n').encode())
                if tag in ('TAP','STEP','FALL','LIFT','LEDGER','ORDER','KEYS','ACTION','READY','UPDATE','AIR',
                           'ELIGIBLE','NEST','PRE','RUN','POST','PLUS','MAPS','ACTIVE','EXIT'):
                    _,tick,value=row.split(' ',2)
                    events.setdefault(tag,{}).setdefault(int(tick),[]).append((i,value))
            require('PASS' in rows and all(set(events[tag])==set(range(940)) and
                    all(len(lines)==1 for lines in events[tag].values())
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

            for t in range(590,612):
                held=start<=t<up or again<=t<lift
                dash=name in CONTROLS and t==again
                require(phase('KEYS',t)[1]==f'{k}/{flag(held)}/false/{flag(dash)}/{flag(t==key)}',
                        'unexpected direction, dash or X')
                # Clear(false) can already have reset completeframe when sampled.
                # Check both the live command (KEYS) and the remaining buffer.
                fields=phase('TAP',t)[1].split('/')
                require(fields[3]=='10' and (int(fields[2])>0)==held and int(fields[-1])==int(dash),
                        'BB input buffer mismatch')
            if again:
                def tap(t):
                    return phase('TAP',t)[1].split('/')[3:]
                first=['10','0','true','false','false','0']
                require(tap(start)==first and tap(start+9)==['10','9','false','true','false','0'],
                        'back, release prefix')
                if name in CONTROLS:
                    require(tap(again)==['10','0','false','false','false','1'],'expected BB')
                else:
                    require(tap(start+10)==['10','0','false','false','false','0'] and tap(again)==first,
                            'expired BB must restart')

            miss=steps<0
            hit=start==0 or start>592
            state=0 if hit else 120 if start==592 else 140 if up==592 else 130
            back=start<=592<up
            order=[phase(t)[0] for t in ('PRE','TAP','KEYS','RUN','POST','PLUS','ACTION','MAPS','EXIT','READY','UPDATE')]
            require(order==sorted(order),'guard pass order')
            if start!=591:
                require(phase('PRE')[1]==phase('RUN')[1]==phase('POST')[1] and
                        phase('POST')[1].startswith(f'{k}/0/') and
                        phase('PLUS')[1].startswith(f'{k}/{state}/'),'late guard must follow the idle body')
                if state==120:
                    require(phase('EXIT')[1]==f'{k}/120/0/0/120/-1/1/1/true/true','start AIR/clock')
            else:
                require(phase('RUN')[1]==f'{k}/120/0/1/120/true' and
                        phase('POST')[1]==f'{k}/{state}/{130 if state==140 else 120}/0/{state}/true','early guard transfer')
            for tag in ('ACTION','READY','UPDATE'):
                enabled=not hit if tag=='UPDATE' else back
                require(phase(tag)[1]==f'{k}/{state}/{flag(back)}/{flag(not hit)}/{flag(enabled)}',
                        'guard recomputation drift')
            payments=[]
            if miss:
                require(all(not values(tag,t) for t in range(592,604) for tag in ('AIR','ELIGIBLE')) and
                        roots(592)[0][:4]==['120','0','1','120'] and roots(593)[0][:4]==['140','130','1','140'] and
                        roots(598)[0][:2]==['0','140'] and roots(603)[1][0]=='0','unpaid miss')
            else:
                enabled=flag(not hit)
                require(values('ELIGIBLE',592)==[f'{k}/{state}/{enabled}/{enabled}/7'] and
                        order[-1]<events['AIR'][592][0][0]<phase('ELIGIBLE')[0]<events['ORDER'][592][0][0]
                        <events['STEP'][592][0][0],'collision order')
                require(roots(592)[0][:5]==['5000' if hit else '150',str(state),'0',str(state),'false'],
                        'wrong contact origin')
                payments.append(f'ORDER 592 touch/{p}/{k}/3/{1 if hit else 2}')
                if hit:
                    payments.extend([f'ORDER 593 attack/{p}/17',f'ORDER 593 damage/{k}/25',f'ORDER 593 receive/{k}/15'])
                    require(phase('RUN',593)[1]==f'{k}/5000/0/0/0/false' and
                            roots(593)[0][7:9]==['975','31'] and roots(614)[0][:2]==['0','5001'],'direct hit')
                else:
                    payments.extend([f'ORDER 593 attack/{p}/8',f'ORDER 593 receive/{k}/7'])
                    require(roots(593)[0][3]=='150' and roots(593)[0][7:9]==['1000','23'] and
                            roots(603)[0][:2]==['151','150'] and
                            phase('NEST',610)[1]==f'{k}/140/0/true/true/true/0/0/1/true/false' and
                            phase('ACTIVE',key)[1]==f'{k}/true/true/0','guard clock or X')
                    if steps==10 and key>=610:
                        payments.extend([f'ORDER {key+2} touch/{k}/{p}/3/1',f'ORDER {key+3} attack/{k}/16',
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
    require(digest.hexdigest()=='21c6082fd80d405156b14d5f9ce68536d05a4fdafed3404e49652fea8f4e8c9e',
            'native guard or command observations changed')
    print('native',digest.hexdigest())


def compare(out,repeat=None,previous=None):
    def records(folder,name,seat,tap):
        lines=(folder/f'{name}-{seat}.log').read_text().splitlines()
        tags=OBSERVED|{'TAP'} if tap else OBSERVED
        return [row for row in lines if row.partition(' ')[0] in tags]

    if repeat:
        require(out.resolve()!=repeat.resolve(),'expected an independent capture')
        count=0
        for name in CASES|CONTROLS:
            for seat in (0,1):
                rows=records(out,name,seat,True)
                require(rows==records(repeat,name,seat,True),f'repeat mismatch {name} {seat}')
                count+=len(rows)
        print('identical observations',count)
    if previous:
        # Q181 already ran these five inputs. Compare everything the older
        # observer saw, including the explicit BB refusal, without TAP.
        pairs=[('late-start','impact'),('margin','edge'),('double','double'),('after','prior'),('renew','safe')]
        for old,new in pairs:
            for seat in (0,1):
                require(records(previous,old,seat,False)==records(out,new,seat,False),
                        f'changed earlier observation {old} {seat}')
        print('identical Q181 sessions',len(pairs)*2)


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    parser.add_argument('--repeat',type=Path,help='other independent Q183 capture')
    parser.add_argument('--previous',type=Path,help='frozen Q181 capture')
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,observe)
    probe(out,defs)
    verify(out)
    compare(out,a.repeat,a.previous)
