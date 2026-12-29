"""Observe +1 and physical X at the exit of guard stun. Keep output private."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q178'))
from native_edges import build, observe, play, require, walk, punch

SYSTEM='50c1264c0cf5f4e0fb86860b5fef9c3e60c614de0004e7cdc701557d294d56a5'


def instrument(out,code):
    code=observe(out,code)
    path=out/'src/char.go'
    source=path.read_text()
    for marker,tag in [('// Run state +1','PLUS'),('// Set minus back to normal','MAPS'),
                       ('// Execute the actual state bytecode','NEST')]:
        require(source.count(marker)==1,'missing '+tag)
        line=r'''if q133Tick>=592 && q133Tick<=612 && c.id<=57 {
            fmt.Printf("TAG %d %d/%d/%d/%t/%t/%t/%d/%g/%g/%t/%t\n",q133Tick,c.id,c.ss.no,c.ss.time,
                c.ctrl(),c.ss.moveType==MT_I,c.inRunState,c.pauseTimeTrigger(),
                c.mapArray["_iksys_reversal_prevctrl"].Num,c.mapArray["_iksys_reversal_gothit"].Num,
                c.ss.sb.playerNo==c.playerNo,c.stchtmp)
        }
        '''
        if tag=='NEST':
            line=line.replace('c.id<=57','c.id<=57 && no == -1')
        source=source.replace(marker,line.replace('TAG',tag)+marker)
    path.write_text(source)
    return code


def cases():
    for steps in (0,8,9):
        for key in (609,610,611):
            for seat in (0,1):
                yield f'walk{steps}-x{key}',steps,key,seat


def verify(out):
    require(sha256((out/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,'different system rules')
    digest=sha256()
    for name,steps,key,seat in cases():
        rows=(out/f'{name}-{seat}.log').read_text().splitlines()
        require('PASS' in rows and all(sum(r.startswith(k) for r in rows)==940
                for k in ('STEP ','FALL ','LEDGER ','LIFT ')),'incomplete native run')
        k,p=56+seat,57-seat
        require(f'ORDER 592 touch/{p}/{k}/3/2' in rows,'expected low block')
        require([r for r in rows if r.startswith('NEST ') and r.split()[2].startswith(str(k)+'/')]==
                [f'NEST 610 {k}/140/0/true/true/true/0/0/1/true/false'],'reversal eligibility')
        for t in (609,610,611):
            def phase(tag):
                return next(i for i,r in enumerate(rows) if r.startswith(f'{tag} {t} {k}/'))
            pre,keys,run,post,plus,maps,end=map(phase,('PRE','KEYS','RUN','POST','PLUS','MAPS','EXIT'))
            require(pre<keys<run<post<plus<maps<end,'wrong root phase')
            early=rows[keys:run]
            late=rows[plus:maps]
            reads=f'READ {t} {k}/x'
            choose=f'CHOICE {t} {k}/200/23'
            require(early.count(reads)==(0 if t!=key else 4 if t<=610 else 2)
                    and late.count(reads)==(2 if key==t==610 else 0)
                    and early.count(choose)==int(t==key==611)
                    and late.count(choose)==int(t==key==610),'wrong -1 command phase')
        hit=steps==9 and key>609
        orders=[r for r in rows if r.startswith('ORDER ') and 593<=int(r.split()[1])<680]
        expected=[f'ORDER 593 attack/{p}/8',f'ORDER 593 receive/{k}/7']
        if hit:
            expected.extend([f'ORDER {key+2} touch/{k}/{p}/3/1',f'ORDER {key+3} attack/{k}/16',
                             f'ORDER {key+3} damage/{p}/23',f'ORDER {key+3} receive/{p}/13'])
        require(orders==expected,'wrong payment chronology')
        for r in rows:
            if r.partition(' ')[0] in ('RESET','BIRTH','STEP','LEDGER','FALL','BIND','HIT','LIFT','BANK',
                    'OPERAND','AUX','REQUEST','ORDER','ALLOC','RETIRE','CHOICE','BODY','AIR','PUSH','BRAKE',
                    'NEG','ENTER','READ','BUFFER','PRE','RUN','POST','EXIT','LOW','KEYS','PLUS','NEST','MAPS'):
                digest.update((r+'\n').encode())
    require(digest.hexdigest()=='ad6f0b1ba50a91c0b6e7d20abf7c4cb5347f4d370b94bc7b7cf504e1df738bee','native drift')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,instrument)
    for name,steps,key,seat in cases():
        rest=[walk(589,1,1,'D'),punch(key),walk(645,15),punch(680),punch(735,1)]
        if steps:
            rest.append(walk(535,steps))
        play(out,defs,name,seat,min(610,key)-591,rest=rest)
    verify(out)
