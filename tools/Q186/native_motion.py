"""Check directional and button control throughout a source guard animation."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q185'))
from native_retreat import build,sample,walk,punch,play,TAGS,require,SYSTEM


def observe(out,code):
    code=sample(out,code)
    for name in ('char.go','bytecode.go'):
        path=out/'src'/name
        source=path.read_text()
        require('q133Tick<=635' in source,'tap observation drift')
        if name=='char.go':
            require(source.count('q133Tick>=592 && q133Tick<=612')==3 and
                    source.count('q133Tick>=608 && q133Tick<=611')==1,'guard observers changed')
            source=source.replace('q133Tick>=592 && q133Tick<=612','q133Tick>=592 && q133Tick<=639')
            source=source.replace('q133Tick>=608 && q133Tick<=611','q133Tick>=608 && q133Tick<=615')
        path.write_text(source.replace('q133Tick<=635','q133Tick<=639'))
    return code

# Each tuple gives initial approach, Back intervals [start, end), X edge, and expected BB.
CASES={
    'post': (10,[(592,593),(603,605),(612,613)],0,612),
    'limit': (10,[(592,593),(603,605),(613,615)],0,613),
    'shift': (10,[(592,593),(604,609),(614,615)],0,614),
    'end': (10,[(592,593),(605,608),(615,616)],0,615),
    'expired': (10,[(592,593),(603,605),(614,617)],0,0),
    'expired-end': (10,[(592,593),(604,606),(615,616)],0,0),
    'step': (10,[(592,593),(612,613)],0,0),
    'step-end': (10,[(592,611),(615,623)],0,0),
    'button': (10,[(592,593)],612,0),
    'button-end': (10,[(592,593),(603,605)],615,0),
    'miss': (9,[(592,593)],614,0),
}
CONTROLS={
    'neutral': (10,[(592,593),(606,608),(616,617)],0,616),
    'walk-release': (10,[(592,593),(611,612),(613,614)],0,613),
    'same': (10,[(592,593),(603,605),(610,612)],0,610),
    'first': (10,[(592,593),(603,605),(611,612)],0,611),
}
def probe(out,defs):
    for name,(steps,backs,key,bb) in (CASES|CONTROLS).items():
        rest=[walk(535,steps),walk(589,1,1,'D'),walk(645,46 if bb else 15),
              punch(712 if bb else 680),punch(767 if bb else 735,1)]
        rest.extend(walk(a,b-a,key='B') for a,b in backs)
        if key:
            rest.append(punch(key))
        for seat in (0,1):
            play(out,defs,name,seat,rest=rest)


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
    total=common=0
    pairs={'same':'nested','first':'direct','post':'post'}
    for name,(steps,backs,key,bb) in (CASES|CONTROLS).items():
        for seat in (0,1):
            rows=capture(out,name,seat)
            if repeat:
                require(out.resolve()!=repeat.resolve() and rows==capture(repeat,name,seat),'repeat '+name)
            if previous and name in pairs:
                limits={'TAP':635,'SCAN':635,'ACTIVE':611,'NEST':612,'PLUS':612,'MAPS':612}
                older=[row for row in rows if row.partition(' ')[0] not in limits or
                       int(row.split()[1])<=limits[row.split()[0]]]
                require(older==capture(previous,pairs[name],seat),'old control '+name)
                common+=len(older)
            digest.update(('\n'.join(rows)+'\n').encode())
            total+=len(rows)
            events={}
            for row in rows:
                tag,t,data=row.split(' ',2)
                if t.isdigit():
                    events.setdefault((tag,int(t)),[]).append(data)
            subject,peer=56+seat,57-seat
            def own(tag,t):
                return [s.split('/')[1:] for s in events.get((tag,t),[]) if s.startswith(f'{subject}/')]
            def roots(t):
                return [v.split(':')[0].split('/') for v in events['STEP',t][0].split()[6:8]]
            require(all(len(events.get((tag,t),[]))==1 for tag in ('STEP','FALL','LEDGER','LIFT')
                        for t in range(940)),'session length')
            require(roots(592)[0][:4]==['150','120','0','120'] and
                    roots(593)[0][7:9]==['1000','23'] and roots(593)[1][8]=='171','first guard')
            require(own('NEST',610)==[['140','0','true','true','true','0','0','1','true','false']],
                    'guard recovery')
            for t in range(592,640):
                keys=[str(x).lower() for x in (any(a<=t<b for a,b in backs),False,bb==t,key==t)]
                require(own('KEYS',t)==[keys] and own('TAP',t)[0][-1]==str(int(bb==t)),'command edge')
                reads=own('SCAN',t)
                if int(roots(t-1)[0][9])>0:
                    require(not reads,'command in hit pause')
                else:
                    require(reads and reads[0][:2]==['BB',keys[2]] and
                            all(r[1]==keys[3] for r in reads if r[0]=='x'),'command order')
            if name in CASES:
                edge=bb or key or backs[-1][0]
                for t in range(611,edge):
                    require(own('PRE',t)==[['140','130',str(t-610),'140','true']],'inactive guard')
                if not key:
                    require(own('PRE',edge)==[['20','140','0','140','true']],'pre-body walk')
            if bb:
                require(own('CHOICE',bb)==[['105','23']] and
                        (bb==610 or own('SCAN',bb)==[['BB','true','20','true']]) and
                        roots(bb+18)[0][:3]==['106','105','1'] and
                        roots(bb+22)[0][:3]==['0','106','1'],'retreat priority or recovery')
                require(own('DUST',bb+18)==[['-5','-2','0','1']] and
                        events['BANK',bb+2]==[f'{seat}/s/5/1'] and events['BANK',bb+18]==[f'{seat}/s/4/0'],
                        'retreat effects')
            elif key:
                require(own('PRE',key)==[['140','130',str(key-610),'140','true']] and
                        own('ACTIVE',key)==[['true','true','0']] and own('CHOICE',key)==[['200','23']] and
                        roots(key)[0][:4]==['200','140','1','200'],'direct punch')
            else:
                start,up=backs[-1]
                require(roots(start)[0][:4]==['20','140','1','21'] and
                        roots(up)[0][:3]==['0','20','1'],'normal walk and brake')
            order=[f'ORDER 592 touch/{peer}/{subject}/3/2',f'ORDER 593 attack/{peer}/8',f'ORDER 593 receive/{subject}/7']
            def paid(t,a,b,ap,hp,rp):
                order.extend([f'ORDER {t} touch/{a}/{b}/3/1',f'ORDER {t+1} attack/{a}/{ap}',
                              f'ORDER {t+1} damage/{b}/{hp}',f'ORDER {t+1} receive/{b}/{rp}'])
            if key and steps==10:
                paid(key+2,subject,peer,16,23,13)
            paid(714 if bb else 682,subject,peer,16,23,13)
            paid(769 if bb else 737,peer,subject,21,30,18)
            require([r for r in rows if r.startswith('ORDER ') and int(r.split()[1])>=590]==order,'payment '+name)
            require(all(f[0]=='0' and f[4]=='true' for t in (639,803,939) for f in roots(t)),'recovery')
    require(digest.hexdigest()=='a90c18abce3fea18b97dc8669dcdbe824cbf977fcf442580abcf8c2b11bc59c9',
            'unexpected native observations')
    print('observations',total,digest.hexdigest(),'prior rows',common)


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('engine','archives','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--repeat',type=Path)
    parser.add_argument('--previous',type=Path)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,observe)
    probe(out,defs)
    verify(out,a.repeat,a.previous)
