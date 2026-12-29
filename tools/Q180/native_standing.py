"""Observe standing guard recovery from direct Back and lifted down-back."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q179'))
from native_reversal import SYSTEM, build, instrument, play, require, walk, punch


def observe(out,code):
    code=instrument(out,code)
    path=out/'src/char.go'
    src=path.read_text()
    mark='for _,name:=range []string{"x","Orochinagi","fwd_x","back_x"}'
    require(src.count(mark)==1,'input observer drift')
    # Count every other buffered name, including non-ASCII commands.
    # Do not rely on the horizontal-only direction proof for DB -> B.
    path.write_text(src.replace(mark,r'''if q133Tick>=608 && q133Tick<=611 {
                others:=0
                for name:=range c.cmd[c.playerNo].Names {
                    if name!="x" && name!="holdx" && c.commandByName(name) { others++ }
                }
                fmt.Printf("ACTIVE %d %d/%t/%t/%d\n",q133Tick,c.id,c.commandByName("x"),c.commandByName("holdx"),others)
            }
            '''+mark))
    return code


# Walk count, first tick without Down, first tick without Back, X edge.
# Back always starts at 591. No Down interval means a standing block.
CASES={'far':(0,591,610,610)}
for n in (9,10):
    for key in (609,610,611):
        CASES[f'walk{n}-x{key}']=(n,591,min(key,610),key)
CASES.update({
    'first-release':(10,591,593,610),
    'shake-release':(9,591,602,610),
    'hold-back':(10,591,611,611),
    'lift':(9,598,610,610),
    'lift-early':(10,598,609,609),
    'lift-both':(10,598,598,610),
    'lift-edge':(10,603,608,610),
    'lift-hold':(10,598,611,611),
})
CONTROLS={
    'too-early':(10,591,608,608),
    'off-contact':(10,591,592,610),
    'late-lift':(10,604,610,610),
}


def verify(out):
    require(sha256((out/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'different system rules')
    digest=sha256()
    for name,(steps,up,release,key) in (CASES|CONTROLS).items():
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_text().splitlines()
            require('PASS' in rows and all(sum(r.startswith(k) for r in rows)==940
                    for k in ('STEP ','FALL ','LEDGER ','LIFT ')),'incomplete native run')
            k,p=56+seat,57-seat
            require(f'ORDER 592 touch/{p}/{k}/3/2' in rows,'guard contact')
            pose='140/130/0/140' if name=='off-contact' else '130/120/0/130' if up==591 else '131/120/0/131'
            require(f'POST 592 {k}/{pose}/true' in rows,'guard origin')
            shake=150 if up==591 else 152
            slide='153/152/0/151' if name=='late-lift' else f'151/{shake}/0/150'
            require(f'POST 603 {k}/{slide}/false' in rows,'wrong knockback state')
            require([r for r in rows if r.startswith('NEST ') and r.split()[2].startswith(str(k)+'/')]==
                    [f'NEST 610 {k}/140/0/true/true/true/0/0/1/true/false'],'reversal eligibility')
            require(f'ACTIVE {key} {k}/true/true/0' in rows,'different physical command set')
            for t in (608,609,610,611):
                def phase(tag):
                    return next(i for i,r in enumerate(rows) if r.startswith(f'{tag} {t} {k}/'))
                pre,keys,run,post,plus,maps,end=map(phase,('PRE','KEYS','RUN','POST','PLUS','MAPS','EXIT'))
                require(pre<keys<run<post<plus<maps<end,'wrong root phase')
                early,late=rows[keys:run],rows[plus:maps]
                reads=f'READ {t} {k}/x'
                choose=f'CHOICE {t} {k}/200/23'
                dist=f'BODY {t} {k}/'
                require(early.count(reads)==(0 if t!=key else 4 if t<=610 else 2)
                        and late.count(reads)==(2 if t==key==610 else 0)
                        and sum(r.startswith(dist) for r in early)==int(key==t)
                        and sum(r.startswith(dist) for r in late)==int(key==t==610)
                        and early.count(choose)==int(t==key==611)
                        and late.count(choose)==int(t==key==610),'wrong -1 command phase')
            orders=[r for r in rows if r.startswith('ORDER ') and 593<=int(r.split()[1])<680]
            expected=[f'ORDER 593 attack/{p}/8',f'ORDER 593 receive/{k}/7']
            if steps==10 and key>=610:
                expected.extend([f'ORDER {key+2} touch/{k}/{p}/3/1',f'ORDER {key+3} attack/{k}/16',
                                 f'ORDER {key+3} damage/{p}/23',f'ORDER {key+3} receive/{p}/13'])
            require(orders==expected,'reversal payment chronology')
            # Include the native-only edge controls in recovery checks.
            # STEP columns are root roles, ORDER entries use engine IDs.
            frames={int(s[1]):[v.partition(':')[0].split('/') for v in s[8:10]]
                    for r in rows if r.startswith('STEP ') for s in [r.split()]}
            origin=140 if name=='off-contact' else 130 if up==591 else 131
            require(frames[592][0][:4]==list(map(str,(shake,origin,0,origin))),
                    'impact or pre-contact animation changed')
            require(all(frames[t][0][0]==str(200 if key>=610 and t>=key else 140)
                        for t in (610,611)), 'buffer or state selection changed')
            require(all(actor[0]=='0' and actor[4]=='true'
                        for t in (636,763,939) for actor in frames[t]),'missing return to control')
            require(frames[645][0][0]=='20' and frames[680][0][0]==('205' if steps else '200')
                    and frames[735][1][0]=='200', 'missing fresh input')
            require([r for r in rows if r.startswith('ORDER ') and int(r.split()[1])>=680]==[
                    f'ORDER 682 touch/{k}/{p}/3/1',f'ORDER 683 attack/{k}/16',
                    f'ORDER 683 damage/{p}/23',f'ORDER 683 receive/{p}/13',
                    f'ORDER 737 touch/{p}/{k}/3/1',f'ORDER 738 attack/{p}/21',
                    f'ORDER 738 damage/{k}/30',f'ORDER 738 receive/{k}/18'],'follow-up settlements')
            for r in rows:
                if r.partition(' ')[0] in ('RESET','BIRTH','STEP','LEDGER','FALL','BIND','HIT','LIFT','BANK',
                        'OPERAND','AUX','REQUEST','ORDER','ALLOC','RETIRE','CHOICE','BODY','AIR','PUSH','BRAKE',
                        'NEG','ENTER','READ','BUFFER','PRE','RUN','POST','EXIT','LOW','KEYS','PLUS','NEST','MAPS','ACTIVE'):
                    digest.update((r+'\n').encode())
    require(digest.hexdigest()=='a53150304dd47a051a7c80e1985f6e477e7af729bc40b7bff9221948e741d32c','standing observations changed')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,observe)
    for name,(steps,up,release,key) in (CASES|CONTROLS).items():
        rest=[walk(589,1,1,'D'),punch(key),walk(645,15),punch(680),punch(735,1)]
        if steps:
            rest.append(walk(535,steps))
        if up<release:
            rest.append(walk(up,release-up,key='B'))
        for seat in (0,1):
            play(out,defs,name,seat,up-591,rest=rest)
    verify(out)
