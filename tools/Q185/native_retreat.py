"""Verify the transition from a guarded impact to walking, attacking or backstepping."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q184'))
from native_retake import build,instrument,walk,punch,play,OBSERVED,require,SYSTEM

TAGS=OBSERVED|{"TAP","SCAN","DUST"}


def sample(out,code):
    code=instrument(out,code)
    path=out/'src/char.go'
    source=path.read_text()
    marker='e.animNo = 120\n\t\te.anim_ffx = "f"'
    require(source.count(marker)==1,'MakeDust site changed')
    path.write_text(source.replace('if q133Tick<=611 {','if q133Tick<=635 {').replace(marker,r'''if c.id<=57 && q133Tick>=600 {
            fmt.Printf("DUST %d %d/%g/%g/%g/%d\n",q133Tick,c.id,x,y,z,spacing)
        }
        '''+marker))
    path=out/'src/bytecode.go'
    source=path.read_text()
    marker='q133Tick>=592 && q133Tick<=611'
    require(source.count(marker)==1,'command observation drift')
    path.write_text(source.replace(marker,'q133Tick>=592 && q133Tick<=635'))
    return code


# Forward actions before guard, Back intervals [start, end), optional X.
CASES={
    'hold':(10,[(592,615)],0),
    'rest':(10,[(592,593)],0),
    'locked':(10,[(592,593),(609,611)],0),
    'turn':(10,[(592,593),(610,611)],0),
    'one':(10,[(592,593),(611,612)],0),
    'late':(10,[(592,593),(611,619)],0),
    'carry':(10,[(592,593),(609,614)],0),
    'renew':(10,[(592,609),(610,616)],0),
    'brief':(10,[(592,610),(611,613)],0),
    'counter':(10,[(592,593),(609,610)],610),
    'reply':(10,[(592,593),(610,611)],611),
    'far':(9,[(592,593),(610,611)],611),
    'nested':(10,[(592,593),(603,605),(610,612)],0),
    'direct':(10,[(592,593),(603,605),(611,612)],0),
}
CONTROLS={
    'stun':(10,[(592,593),(603,605),(609,612)],0),
    'post':(10,[(592,593),(603,605),(612,613)],0),
    'old':(10,[(592,593),(602,610)],610),
}


def probe(out,defs):
    for name,(steps,backs,key) in (CASES|CONTROLS).items():
        dash=name in ('nested','direct','post')
        rest=[walk(535,steps),walk(589,1,1,'D'),walk(645,46 if dash else 15),
              punch(712 if dash else 680),punch(767 if dash else 735,1)]
        rest.extend(walk(a,b-a,key='B') for a,b in backs)
        if key:
            rest.append(punch(key))
        for seat in (0,1):
            play(out,defs,name,seat,rest=rest)


def verify(out,repeat=None,previous=None):
    for name,pin in [('data/system.zss',SYSTEM),
                     ('src/input.go','8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'),
                     ('data/common1.cns.zss','d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0')]:
        require(sha256((out/name).read_bytes()).hexdigest()==pin,'source drift '+name)
    digest=sha256()
    count=0
    for name,(steps,backs,key) in (CASES|CONTROLS).items():
        for seat in (0,1):
            def capture(folder):
                rows=(folder/f'{name}-{seat}.log').read_text().splitlines()
                require('PASS' in rows,'incomplete native run')
                return [r for r in rows if r.partition(' ')[0] in TAGS]
            rows=capture(out)
            if repeat:
                require(repeat.resolve()!=out.resolve() and capture(repeat)==rows,'different capture '+name)
            if previous and name=='old':
                reference=(previous/f'last-{seat}.log').read_text().splitlines()
                # Q184 stopped its BB observers at 611. Q185 also records dust.
                older=[r for r in reference if r.partition(' ')[0] in TAGS-{'DUST'}]
                common=[r for r in rows if r.partition(' ')[0]!='DUST' and not
                        (r.partition(' ')[0] in ('TAP','SCAN') and int(r.split()[1])>611)]
                require('PASS' in reference and older==common,'Q184 control changed')
                print('Q184 matched rows',seat,len(older))
            digest.update(('\n'.join(rows)+'\n').encode())
            count+=len(rows)
            events={}
            for row in rows:
                tag,t,rest=row.split(' ',2)
                if t.isdigit():
                    events.setdefault((tag,int(t)),[]).append(rest)
            k,p=56+seat,57-seat
            def own(tag,t):
                return [v.split('/')[1:] for v in events.get((tag,t),[]) if v.startswith(f'{k}/')]
            def roots(t):
                return [v.split(':')[0].split('/') for v in events['STEP',t][0].split()[6:8]]
            require(all(len(events.get((tag,t),[]))==1 for tag in ('STEP','FALL','LEDGER','LIFT')
                        for t in range(940)),'incomplete session')
            require(roots(592)[0][:4]==['150','120','0','120'] and
                    roots(593)[0][7:9]==['1000','23'] and roots(593)[1][8]=='171','guard payment')
            bb=backs[-1][0] if len(backs)==3 or name=='old' else 0
            for t in range(592,636):
                flags=[str(x).lower() for x in (any(a<=t<b for a,b in backs),False,bb==t,t==key)]
                require(own('KEYS',t)==[flags] and own('TAP',t)[0][-1]==str(int(bb==t)),'input history')
                reads=own('SCAN',t)
                if int(roots(t-1)[0][9])>0:
                    require(not reads,'unproved command reads in hit pause')
                    continue
                require(reads and reads[0][:2]==['BB',flags[2]] and
                        all(r[1]==flags[3] for r in reads if r[0]=='x'),'command order')
            require(own('NEST',610)==[['140','0','true','true','true','0','0','1','true','false']],
                    'missing nested evaluation')
            dash=bb>=610
            if bb:
                reads=own('SCAN',bb)
                if bb<610:
                    require(reads[0][3]=='false' and len(reads)==5 and not own('CHOICE',bb),'early BB escaped')
                elif bb==610:
                    require(reads[0]==['BB','true','151','false'] and len(reads)==6 and
                            reads[-1]==['BB','true','140','true'],'nested BB order')
                else:
                    require(reads==[['BB','true','20','true']] and own('PRE',bb)[0][:2]==['20','140'],
                            'walk must precede ordinary selection')
            if dash:
                require(own('CHOICE',bb)==[['105','23']] and
                        roots(bb)[0][:3]==['105','140' if bb==610 else '20','1'] and
                        roots(bb+18)[0][:3]==['106','105','1'] and roots(bb+22)[0][:3]==['0','106','1'],
                        'retreat or landing')
                require(own('DUST',bb+18)==[['-5','-2','0','1']] and
                        events['BANK',bb+2]==[f'{seat}/s/5/1'] and events['BANK',bb+18]==[f'{seat}/s/4/0'],
                        'retreat effects')
            elif key:
                require(own('CHOICE',key)==[['200','23']],'answer selection')
            else:
                walk_end=backs[-1][1]
                if walk_end>611:
                    require(roots(611)[0][:4]==['20','140','1','21'] and
                            roots(walk_end)[0][:3]==['0','20','1'],'walk and release')
                else:
                    require(roots(615)[0][:3]==['0','140','1'],'released return')
            order=[f'ORDER 592 touch/{p}/{k}/3/2',f'ORDER 593 attack/{p}/8',f'ORDER 593 receive/{k}/7']
            def paid(t,a,b,ap,hp,rp):
                order.extend([f'ORDER {t} touch/{a}/{b}/3/1',f'ORDER {t+1} attack/{a}/{ap}',
                              f'ORDER {t+1} damage/{b}/{hp}',f'ORDER {t+1} receive/{b}/{rp}'])
            if key and steps==10:
                paid(key+2,k,p,16,23,13)
            paid(714 if dash else 682,k,p,16,23,13)
            paid(769 if dash else 737,p,k,21,30,18)
            require([r for r in rows if r.startswith('ORDER ') and int(r.split()[1])>=590]==order,'settlement '+name)
            require(all(f[0]=='0' and f[4]=='true' for t in (636,803,939) for f in roots(t)),'recovery')
    require(digest.hexdigest()=='624cb8b78ded25cc87e4bdfd5668561dc38fda89bfbee4ada5220b5cce0d6bef',
            'unexpected native observations')
    print('observations',count,digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('engine','archives','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--repeat',type=Path)
    parser.add_argument('--previous',type=Path)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,sample)
    probe(out,defs)
    verify(out,a.repeat,a.previous)
