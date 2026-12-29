"""Compare both action orders at near/far selection and controlled airborne recovery."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q190'))
from native_pursuit import build,observe_contact,walk,punch,play,TAGS,require,SYSTEM

# Physical intervals only. First role is the retreating root.
# Approach length, peer X delay, held Back, first and last+1 Forward during recovery.
CASES={
    'order':(8,0,1,0,0),
    'limit':(9,0,11,0,0),
    'close':(10,0,1,0,0),
    'split':(10,2,1,0,0),
    'reach':(11,2,11,0,0),
    'delay':(12,3,1,0,0),
    'outside':(10,7,1,0,0),
    'ground':(10,16,1,0,0),
    'landed':(10,18,1,0,0),
    'release':(10,0,1,684,707),
    'carry':(10,0,1,684,710),
    'resume':(10,0,1,706,710),
}
CONTROLS={'push':(13,0,1,0,0),'air-x':(10,0,1,0,0),'prior-x':(10,0,1,0,0)}


def observe(out,code):
    code=observe_contact(out,code)
    file=out/'src/bytecode.go'
    raw=file.read_text()
    marker='value := c.p2BodyDistX(oc)'
    require(raw.count(marker)==1,'distance site drift')
    file.write_text(raw.replace(marker,marker+r"""
        if c.minus == -1 && q133Tick>=615 && c.id<=57 {
            o:=c.p2()
            fmt.Printf("RANGE %d %d/%d/%d/%08x/%08x/%g/%g/%g\n", q133Tick,c.id,o.ss.no,o.ss.stateType,
                math.Float32bits(c.pos[0]),math.Float32bits(o.pos[0]),
                c.getClsnLocal(3)[0].rect[2],o.getClsnLocal(3)[0].rect[2],value.ToF())
        }"""))
    marker='        tick++'
    require(code.count(marker)==1,'action clock drift')
    return code.replace(marker,r"""        if tick>=615 && tick<720 {
            h:=d.hitdef
            fmt.Printf("ARM %d %d/%d/%d/%d/%d/%g/%g/%d/%d\n",tick,d.id,h.hitflag,h.guardflag,
                h.air_type,h.air_hittime,h.sparkxy[0],h.sparkxy[1],h.pausetime[0],h.pausetime[1])
        }
        tick++""")


def probe(out,defs):
    for name,(approach,offset,hold,start,end) in (CASES|CONTROLS).items():
        rest=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),walk(616,approach,1),
              walk(662,1,key='B'),walk(665,hold,key='B'),punch(665+offset,1)]
        if start:
            rest.append(walk(start,end-start))
        if name in CASES:
            rest.extend([walk(725,42),punch(790),punch(850,1)])
        elif name.endswith('-x'):
            rest.append(punch(684 if name=='air-x' else 683))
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
        return [line for line in lines if line.partition(' ')[0] in {*TAGS,'RANGE','ARM'}]

    digest=sha256()
    total=hits=misses=near=near_hits=0
    for name,(_,offset,hold,_,_) in (CASES|CONTROLS).items():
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
            require(own('PRE',665)==[['20','0','0','0','true']] and own('CHOICE',665)==[['105','23']]
                    and root(665)[:5]==['105','20','1','105','false'],'retreat entry')
            press=665+offset
            sample,=events['RANGE',press]
            actor,state,posture,_,_,front,width,distance=sample.split('/')
            require(actor==str(peer) and front=='18' and (state,posture,width) in
                    [('105','4','12'),('20','1','16'),('106','1','16')],'visible posture')
            close=int(distance)<=18
            normal='201' if close else '200'
            require(f'{peer}/{normal}/171' in events['CHOICE',press] and root(press,1)[0]==normal,
                    'ordered selection')
            t=press+2
            spark='-5/-80' if close else '0/-73'
            require(events['ARM',t]==[f'{peer}/23/7/1/5/{spark}/10/10'],'effective HitDef')
            if name in CONTROLS:
                if name=='push':
                    require(len(events['PUSH',628])==1,'first approach push')
                else:
                    require(root(683)[0]=='5030' and own('NEST',684)[0][:3]==['5040','0','true']
                            and root(684)[0]==('600' if name=='air-x' else '5040'),'aerial edge')
                continue
            near+=int(close)
            hit=root(t)[0]=='5020'
            require(all(own('KEYS',i)[0][0]==str(i<665+hold).lower() for i in range(665,720)),'back')
            if name in ('split','delay'):
                require((close,hit)==(seat==1,seat==0),'motion order')
            if name=='order':
                require((int(distance),close)==((16,True) if seat else (20,False)),'width order')
            order=[f'ORDER 592 touch/{peer}/{subject}/3/2',f'ORDER 593 attack/{peer}/8',
                   f'ORDER 593 receive/{subject}/7']
            expected=[]
            if hit:
                hits+=1
                near_hits+=int(close)
                require(root(t)[:5]==['5020','105','0','105','false'] and
                        root(t,1)[9]=='9' and root(t+1)[7:9]==['970','41'] and
                        root(t+10)[:3]==['5020','105','10'] and root(t+11)[:3]==['5030','5020','1'] and
                        root(t+17)[:5]==['5040','5030','1','5040','true'] and
                        own('NEST',t+17)[0][:3]==['5040','0','true'],'air clocks')
                land=next(i for i in range(t+18,720) if root(i)[0]=='52')
                walk_out=name in ('carry','resume')
                target='20' if walk_out else '0'
                require(root(land)[:5]==['52','5040','1','47','false'] and
                        root(land+3)[:5]==['52','5040','4','47','true'] and
                        root(land+4)[:5]==[target,'52','1',target,'true'],'landing handoff')
                if walk_out:
                    require(own('PRE',land+4)==[['20','52','0','47','true']],'prepared walk')
                expected.append((t,peer,subject,21,30,18))
            else:
                misses+=1
                require(root(683)[:3]==['106','105','1'] and root(687)[:3]==['0','106','1'],'intact landing')
            for t,a,b,attack,damage,gain in expected+[(792,subject,peer,16,23,13),(852,peer,subject,21,30,18)]:
                order.extend([f'ORDER {t} touch/{a}/{b}/3/1',f'ORDER {t+1} attack/{a}/{attack}',
                              f'ORDER {t+1} damage/{b}/{damage}',f'ORDER {t+1} receive/{b}/{gain}'])
            require([r for r in rows if r.startswith('ORDER ') and int(r.split()[1])>=590]==order,'payment')
            require(all(root(t,i)[0]=='0' and root(t,i)[4]=='true' for t in (724,939) for i in (0,1)) and
                    root(939)[7:9]==(['940','75'] if hit else ['970','57']) and
                    root(939,1)[7:9]==(['904','226'] if hit else ['904','205']),'recovery')
    require((hits,misses,near,near_hits)==(16,8,15,13),'selection or settlement totals')
    require(digest.hexdigest()=='8d64164ccac7dfa27b1d70f310dc139d192747c0fde834f6b4b72bd466bfe36b',
            'normalized observation drift')
    print('observations',total,digest.hexdigest(),'air hits',hits,'misses',misses,
          'near',near,'near hits',near_hits,'controls',len(CONTROLS)*2)


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('engine','archives','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--repeat',type=Path)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,observe)
    probe(out,defs)
    verify(out,a.repeat)
