"""Observe normal attacks against an opponent moving through the air."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q187'))
from native_neutral import build,extend,walk,punch,play,TAGS,require,SYSTEM

# Approach duration, X offset relative to second Back, hold duration.
CASES={
    'early': (5,0,1),
    'held': (5,0,11),
    'opening': (0,1,1),
    'short': (0,2,1),
    'near': (5,2,11),
    'last': (5,3,1),
    'late': (5,4,11),
    'land': (5,16,1),
    'recover': (5,18,1),
}
CONTROLS={'stand':(5,0,11),'close':(10,0,1)}


def observe_contact(out,code):
    code=extend(out,code)
    for file in ('char.go','bytecode.go'):
        path=out/'src'/file
        s=path.read_text()
        require('q133Tick<=674' in s,'command observer drift')
        path.write_text(s.replace('q133Tick<=674','q133Tick<=719').replace('q133Tick<675','q133Tick<720'))
    return code


def probe(out,defs):
    for name,(forward,offset,hold) in (CASES|CONTROLS).items():
        rest=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),walk(665,hold,key='B'),punch(665+offset,1)]
        if name!='stand':
            rest.append(walk(662,1,key='B'))
        if forward:
            rest.append(walk(616,forward,1))
        if name in CASES:
            rest.extend([walk(725,42),punch(790),punch(850,1)])
        for seat in (0,1):
            play(out,defs,name,seat,rest=rest)


def verify(out,repeat=None):
    for path,pin in [('data/system.zss',SYSTEM),
                     ('src/input.go','8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'),
                     ('data/common1.cns.zss','d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0')]:
        require(sha256((out/path).read_bytes()).hexdigest()==pin,'engine drift '+path)

    def capture(folder,name,seat):
        lines=(folder/f'{name}-{seat}.log').read_text().splitlines()
        require('PASS' in lines,'incomplete native session')
        return [line for line in lines if line.partition(' ')[0] in TAGS]

    digest=sha256()
    total=hits=misses=0
    for name,(_,offset,hold) in (CASES|CONTROLS).items():
        for seat in (0,1):
            rows=capture(out,name,seat)
            if repeat:
                require(out.resolve()!=repeat.resolve() and rows==capture(repeat,name,seat),'repeat '+name)
            total+=len(rows)
            digest.update(('\n'.join(rows)+'\n').encode())
            events={}
            for row in rows:
                tag,t,data=row.split(' ',2)
                if t.isdigit():
                    events.setdefault((tag,int(t)),[]).append(data)
            subject,peer=56+seat,57-seat

            def own(tag,t):
                return [s.split('/')[1:] for s in events.get((tag,t),[]) if s.startswith(f'{subject}/')]

            def root(t,index=0):
                return events['STEP',t][0].split()[6+index].split(':')[0].split('/')

            require(all(len(events.get((tag,t),[]))==1 for tag in ('STEP','FALL','LEDGER','LIFT')
                        for t in range(940)),'session length')
            require(root(592)[:4]==['150','120','0','120'] and root(610)[0]=='140','guard origin')
            require(own('KEYS',665)==[['true','false',str(name!='stand').lower(),'false']],'relative back')
            press=665+offset
            require(events['CHOICE',press].count(f'{peer}/'+('201' if name=='close' else '200')+'/171')==1,
                    'normal selection')
            if name=='stand':
                require(root(665)[0]=='20' and root(666)[0]=='120' and root(667)[:2]==['150','130'] and
                        events['ORDER',667]==[f'touch/{peer}/{subject}/3/2'] and
                        events['ORDER',668]==[f'attack/{peer}/10',f'receive/{subject}/9'],'ground control')
                continue
            require(own('PRE',665)==[['20','0','0','0','true']] and own('CHOICE',665)==[['105','23']]
                    and root(665)[:5]==['105','20','1','105','false'],'retreat entry')
            if name=='close':
                require(root(667)[0]=='5020' and root(667,1)[0]=='201','alternate normal')
                continue
            order=[f'ORDER 592 touch/{peer}/{subject}/3/2',f'ORDER 593 attack/{peer}/8',
                   f'ORDER 593 receive/{subject}/7']
            hit=name in ('early','held','opening','near','last')
            expected=[]
            if hit:
                hits+=1
                t=press+2
                require(root(t)[:5]==['5020','105','0','105','false'] and
                        root(t,1)[9]=='9' and root(t+1)[7:9]==['970','41'] and
                        root(t+10)[:3]==['5020','105','10'] and root(t+11)[:3]==['5030','5020','1'] and
                        root(t+17)[:5]==['5040','5030','1','5040','true'],'air hit')
                land=next(i for i in range(t+18,720) if root(i)[0]=='52')
                require(root(land)[:5]==['52','5040','1','47','false'] and
                        root(land+4)[:5]==['0','52','1','0','true'],'source landing')
                expected.append((t,peer,subject,21,30,18))
            else:
                misses+=1
                require(root(683)[:3]==['106','105','1'] and root(687)[:3]==['0','106','1'],'intact landing')
            require(all(own('KEYS',t)[0][0]==str(t<665+hold).lower() for t in range(665,720)),'held back')
            for t,a,b,attack,damage,gain in expected+[(792,subject,peer,16,23,13),(852,peer,subject,21,30,18)]:
                order.extend([f'ORDER {t} touch/{a}/{b}/3/1',f'ORDER {t+1} attack/{a}/{attack}',
                              f'ORDER {t+1} damage/{b}/{damage}',f'ORDER {t+1} receive/{b}/{gain}'])
            require([r for r in rows if r.startswith('ORDER ') and int(r.split()[1])>=590]==order,'payment')
            require(all(root(t,i)[0]=='0' and root(t,i)[4]=='true' for t in (724,939) for i in (0,1)) and
                    root(939)[7:9]==(['940','75'] if hit else ['970','57']) and
                    root(939,1)[7:9]==(['904','226'] if hit else ['904','205']),'recovery')
    require(digest.hexdigest()=="20ebf345a38d7935073901259b68d0c57a1f8704c481af4a08f3173178ef682d","normalized observation drift")
    print('observations',total,digest.hexdigest(),'air hits',hits,'misses',misses,'controls',len(CONTROLS)*2)


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('engine','archives','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--repeat',type=Path)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,observe_contact)
    probe(out,defs)
    verify(out,a.repeat)
