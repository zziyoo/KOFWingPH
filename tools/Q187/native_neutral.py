"""Two live roots, fresh direction edges after the guard owner has retired."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q186'))
from native_motion import build,observe,walk,punch,play,TAGS,require,SYSTEM


def extend(out,code):
    code=observe(out,code)
    for file in ('char.go','bytecode.go'):
        path=out/'src'/file
        s=path.read_text()
        require('q133Tick<=639' in s,'command observer drift')
        path.write_text(s.replace('q133Tick<=639','q133Tick<=674').replace('q133Tick<640','q133Tick<675'))
    return code


# Input only. Expected BB edges are assertions, never given to the engine.
CASES={
    'neutral': ([(606,608),(616,617)], [616]),
    'walk-release': ([(611,612),(613,614)], [613]),
    'outside': ([(605,608),(616,619)], []),
    'fresh': ([(616,619),(626,627)], [626]),
    'late': ([(616,619),(627,630)], []),
    'held': ([(616,618),(619,630)], [619]),
    'twice': ([(606,608),(616,617),(640,641),(642,643)], [616,642]),
    'twice-limit': ([(611,612),(613,614),(637,639),(647,648)], [613,647]),
    'twice-fresh': ([(616,617),(618,619),(641,643),(644,645)], [618,644]),
    'twice-late': ([(606,608),(616,617),(640,641),(651,653)], [616]),
}


def inputs(backs,plan):
    onset,count,x,y=[(645,15,680,735),(645,46,712,767),(675,82,781,827)][plan]
    if plan==1 and backs[-1][0]>620:
        onset,count=656,45
    rest=[walk(535,10),walk(589,1,1,'D'),walk(onset,count),punch(x),punch(y,1)]
    rest.extend(walk(a,b-a,key='B') for a,b in [(592,593)]+backs)
    return rest


def probe(out,defs):
    for name,(backs,_) in CASES.items():
        plan=2 if name in ('twice','twice-limit','twice-fresh') else 0 if name in ('outside','late') else 1
        for seat in (0,1):
            play(out,defs,name,seat,rest=inputs(backs,plan))


def verify(out,repeat=None,previous=None):
    for path,pin in [('data/system.zss',SYSTEM),
                     ('src/input.go','8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'),
                     ('data/common1.cns.zss','d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0')]:
        require(sha256((out/path).read_bytes()).hexdigest()==pin,'engine drift '+path)

    def capture(folder,name,seat):
        lines=(folder/f'{name}-{seat}.log').read_text().splitlines()
        require('PASS' in lines,'incomplete native session')
        return [line for line in lines if line.partition(' ')[0] in TAGS]

    digest=sha256()
    total=common=jumps=0
    for name,(backs,commands) in CASES.items():
        for seat in (0,1):
            rows=capture(out,name,seat)
            if repeat:
                require(out.resolve()!=repeat.resolve() and rows==capture(repeat,name,seat),'repeat '+name)
            if previous and name in ('neutral','walk-release'):
                extra={'TAP','SCAN','NEST','PLUS','MAPS','KEYS'}
                old=[r for r in rows if r.partition(' ')[0] not in extra or int(r.split()[1])<640]
                require(old==capture(previous,name,seat),'lost control '+name)
                common+=len(old)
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
            for t in range(610,675):
                edge=t in commands
                keys=[str(x).lower() for x in (any(a<=t<b for a,b in backs),False,edge,False)]
                require(own('KEYS',t)==[keys] and own('TAP',t)[0][-1]==str(int(edge)),'input '+name)
                if t>610:
                    require(own('SCAN',t)[0][:2]==['BB',keys[2]],'command priority')
                if any(a==t for a,b in backs) and not edge and t>615:
                    require(root(t)[:4]==['20','0','1','21'],'walk instead of BB')
                require((root(t)[:3]==['105','20','1'])==edge,'extra start')
            for edge in commands:
                jumps+=1
                require(root(edge-1)[0]=='0' and own('PRE',edge)==[['20','0','0','0','true']] and
                        own('SCAN',edge)==[['BB','true','20','true']] and own('CHOICE',edge)==[['105','23']],
                        'source selection')
                vx=root(edge-1)[6]
                require(vx in ('00000000','bfe73334') and root(edge)[6]==root(edge+1)[6]==vx and
                        root(edge+2)[6]=='c0b9999a','braking or impulse')
                require(root(edge+18)[:3]==['106','105','1'] and root(edge+22)[:3]==['0','106','1'] and
                        own('DUST',edge+18)==[['-5','-2','0','1']] and
                        events['BANK',edge+2]==[f'{seat}/s/5/1'] and events['BANK',edge+18]==[f'{seat}/s/4/0'],
                        'landing effects')
            x,y=[(682,737),(714,769),(783,829)][len(commands)]
            order=[f'ORDER 592 touch/{peer}/{subject}/3/2',f'ORDER 593 attack/{peer}/8',
                   f'ORDER 593 receive/{subject}/7']
            for t,a,b,attack,damage,gain in [(x,subject,peer,16,23,13),(y,peer,subject,21,30,18)]:
                order.extend([f'ORDER {t} touch/{a}/{b}/3/1',f'ORDER {t+1} attack/{a}/{attack}',
                              f'ORDER {t+1} damage/{b}/{damage}',f'ORDER {t+1} receive/{b}/{gain}'])
            require([r for r in rows if r.startswith('ORDER ') and int(r.split()[1])>=590]==order,'payment')
            require(all(root(939,i)[0]=='0' and root(939,i)[4]=='true' for i in (0,1)) and
                    root(939)[7:9]==['970','57'] and root(939,1)[7:9]==['904','205'],'recovery')
    require(digest.hexdigest()=='be437d80d5049c650f37a4f57b92f2fa6880d5556d67666d405958f66bf09263',
            'unexpected native observations')
    print('observations',total,digest.hexdigest(),'prior rows',common,'jumps',jumps)


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('engine','archives','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--repeat',type=Path)
    parser.add_argument('--previous',type=Path)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,extend)
    probe(out,defs)
    verify(out,a.repeat,a.previous)
