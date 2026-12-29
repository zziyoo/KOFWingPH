"""Probe the physical X edge in hit recovery, including the post-physics landing."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import struct
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q192'))
from native_close_retreat import build,observe,walk,punch,play,TAGS,require,SYSTEM

# Relative physical inputs: approach duration, peer punch delay, reply, follow-up walk.
CASES={
    'near':(12,0,684,22), 'far':(5,0,684,30), 'order':(8,0,684,26),
    'first':(10,0,684,24), 'shift':(11,2,686,29), 'next':(10,0,685,25),
    'later':(10,0,695,30), 'sound':(10,0,698,30), 'short':(10,0,699,30),
    'cross':(10,0,702,30), 'past':(10,0,703,31),
}
CONTROLS={'locked':(10,0,683,0),'dash':(10,7,666,0),'foot':(10,7,684,0),
          'landed':(10,0,704,0),'repeat':(10,0,684,0)}


def sample(out,code):
    code=observe(out,code)
    path=out/'src/bytecode.go'
    src=path.read_text()
    for controller in ('hitDef','playSnd'):
        marker='func (sc '+controller+') Run(c *Char, _ []int32) bool {'
        require(src.count(marker)==1,'controller drift')
        src=src.replace(marker,marker+r'''
        if c.ss.no==600 && c.id<=57 {
            fmt.Printf("EFFECT %d %d/%d/'''+controller+r'''\n",q133Tick,c.id,c.ss.time)
        }''')
    path.write_text(src)
    path=out/'src/char.go'
    src=path.read_text()
    marker='c.posUpdate()\n\t\t\t// Land from aerial physics'
    require(src.count(marker)==1,'landing drift')
    path.write_text(src.replace(marker,r'''c.posUpdate()
            if c.ss.no==600 && c.id<=57 {
                h:=c.hitdef
                fmt.Printf("FLIGHT %d %d/%d/%08x/%08x/%08x/%08x/%d/%d/%d/%d/%d/%d/%d/%d\n",
                    q133Tick,c.id,c.ss.time,math.Float32bits(c.pos[0]),math.Float32bits(c.pos[1]),
                    math.Float32bits(c.vel[0]),math.Float32bits(c.vel[1]),h.attr,h.hitflag,h.guardflag,
                    h.priority,h.hitdamage,h.guarddamage,h.pausetime[0],h.pausetime[1])
            }
            // Land from aerial physics'''))
    marker='        tick++'
    require(code.count(marker)==1,'action clock')
    return code.replace(marker,r'''        if a.ss.no==600 || (a.ss.no==52 && a.ss.prevno==600 && a.ss.time==1) {
            atk:=a.getClsnWorld(1)
            hurt:=d.getClsnWorld(2)
            fmt.Printf("BOX %d %d/%d/%d/%d/%d/%d/%d\n",tick,a.id,a.ss.no,a.curFrame.Group,a.curFrame.Number,
                len(atk),len(hurt),a.hitdef.attr)
            for _,b:= range atk {
                fmt.Printf("STRIKE %d %g/%g/%g/%g\n",tick,b.rect[0],b.rect[1],b.rect[2],b.rect[3])
            }
        }
        tick++''')


def probe(out,defs):
    for name,(steps,delay,x,after) in (CASES|CONTROLS).items():
        keys=[walk(535,10),walk(589,1,1,'D'),walk(592,1,key='B'),walk(616,steps,1),
              walk(662,1,key='B'),walk(665,1,key='B'),punch(665+delay,1),punch(x)]
        if after:
            keys.extend([walk(735,after),punch(800),punch(860,1)])
        if name=='repeat':
            keys.append(punch(x+5))
        for seat in (0,1):
            play(out,defs,name,seat,rest=keys)


def verify(out,peer_path,reply_path,repeat=None):
    from air_reply_product import PINS
    peer_bytes,reply_bytes=peer_path.read_bytes(),reply_path.read_bytes()
    require(sha256(peer_bytes).hexdigest()==PINS[1][1] and sha256(reply_bytes).hexdigest()==
            '800c89ee045e573883f07a2d55fb054f706b0ed6ad9e6b68bf88b93f87410045','different source inputs')
    idle,=[a for a in json.loads(peer_bytes)['normalAttack']['contactGeometry']['actions'] if a['action']==0]
    # A conservative independent bound, using the furthest Clsn2 over *all*
    # idle elements, in addition to the per-element collision test in Core.
    reach=max(box[2] for frame in idle['hurt'] for box in frame)
    reply=json.loads(reply_bytes)
    air=reply['animation']
    strike,=[op['effect'] for op in reply['ops'] if op['kind']=='hitdef']
    expected=['68','23','5',str(strike['priority']),str(strike['damage']),'0',*map(str,strike['pause'])]
    gaps=[]

    def position(root):
        return struct.unpack('>f',bytes.fromhex(root[5]))[0]

    digest=sha256()
    total=actions=active=nested=0
    tags={*TAGS,'ARM','RANGE','BOX','STRIKE','FLIGHT','EFFECT'}
    for name,(_,delay,x,_) in (CASES|CONTROLS).items():
        for seat in (0,1):
            def read(folder):
                raw=(folder/f'{name}-{seat}.log').read_text().splitlines()
                require('PASS' in raw and sha256((folder/'data/system.zss').read_bytes()).hexdigest()==SYSTEM,
                        'incomplete or mismatched run')
                return [line for line in raw if line.partition(' ')[0] in tags]
            rows=read(out)
            if repeat:
                require(out.resolve()!=repeat.resolve() and rows==read(repeat),'non-reproducible '+name)
            total+=len(rows)
            digest.update(('\n'.join(rows)+'\n').encode())
            events={}
            for row in rows:
                key,t,data=row.split(' ',2)
                if t.isdigit():
                    events.setdefault((key,int(t)),[]).append(data)
            owner,peer=56+seat,57-seat

            def root(t,index=0):
                return events['STEP',t][0].split()[6+index].split(':')[0].split('/')

            def own(key,t):
                return [v.split('/')[1:] for v in events.get((key,t),[]) if v.startswith(f'{owner}/')]

            require(all(len(events.get((key,t),[]))==1 for key in ('STEP','FALL','LEDGER','LIFT')
                        for t in range(940)) and own('KEYS',x)[0][-1]=='true','clock or press')
            require(root(592)[0]=='150' and root(665)[:2]==['105','20'],'prior guard or BB')
            if name in CONTROLS:
                if name=='repeat':
                    require(own('CHOICE',x)==[['600','41']] and not own('CHOICE',x+5) and
                            root(x+5)[:3]==['600','5040','6'],'second punch unexpectedly transferred')
                else:
                    control={'locked':'5030','dash':'105','foot':'106','landed':'52'}[name]
                    require(root(x)[0]==control and not own('CHOICE',x) and
                            not any(row.startswith('FLIGHT ') for row in rows),'unverified control '+name)
                continue
            contact=667+delay
            require(root(contact)[:3]==['5020','105','0'] and root(contact+1)[7:9]==['970','41']
                    and root(contact+11)[:3]==['5030','5020','1'],'air hit')
            first=x==contact+17
            nested+=int(first)
            require(own('CHOICE',x)==[['600','41']] and bool(own('NEST',x))==first and
                    own('PRE',x)[0][0]==('5030' if first else '5040') and
                    own('POST',x)[0][0]==('5040' if first else '600'),'regular or nested X slot')
            land=next(i for i in range(x,720) if root(i)[0]=='52')
            for t in range(x,land+1):
                age=t-x
                actions+=1
                require(own('FLIGHT',t)[0][5:]==expected and
                        own('EXIT',t)[0][:8]==['600','5040',str(age),'600',str(age+1),'4','4','false'],
                        'active HitDef or physics')
                ops=['hitDef'] if age==0 else ['playSnd','playSnd'] if age==4 else []
                require(own('EFFECT',t)==[[str(age),op] for op in ops],'controller order')
                boxes=own('BOX',t)[0]
                element=next(i for i,n in enumerate(air['durations']) if n<0 or age<sum(air['durations'][:i+1]))
                attack=air['attack'][element] if t<land else []
                require(int(boxes[3])==len(attack) and
                        events.get(('STRIKE',t),[])==['/'.join(map(str,b)) for b in attack],'committed Clsn1')
                if attack:
                    active+=1
                    me,them=root(t),root(t,1)
                    require(them[0]==them[3]=='0' and int(me[10])==-int(them[10]),'non-idle or turned peer')
                    gap=(position(them)-position(me))*int(me[10])-max(b[2] for b in attack)-reach
                    require(gap>0,'cannot certify the aerial miss')
                    gaps.append(gap)
                if t<land:
                    require(root(t)[:5]==['600','5040',str(age+1),'600','false'] and boxes[-1]=='68','body')
            require(own('BOX',land)==[['52','40','0','0','3','0']] and
                    root(land)[:5]==['52','600','1','47','false'] and
                    own('DUST',land+1)==[['0','0','0','3']] and root(land+3)[4]=='true' and
                    root(land+4)[:3]==['0','52','1'],'post-physics landing')
            order=[]
            for t,a,b,gain,damage,give in [(contact,peer,owner,21,30,18),
                                           (802,owner,peer,16,23,13),(862,peer,owner,21,30,18)]:
                order.extend([f'ORDER {t} touch/{a}/{b}/3/1',f'ORDER {t+1} attack/{a}/{gain}',
                              f'ORDER {t+1} damage/{b}/{damage}',f'ORDER {t+1} receive/{b}/{give}'])
            require([r for r in rows if r.startswith('ORDER ') and int(r.split()[1])>600]==order and
                    all(root(939,i)[0]=='0' and root(939,i)[4]=='true' for i in (0,1)) and
                    root(939)[7:9]==['940','75'] and root(939,1)[7:9]==['904','226'],'retired ledger')
    require((actions,active,nested)==(208,116,10) and digest.hexdigest()==
            'd96cd2e6261cb418a26bfffca47ace0c126e382aaec413cf019f25a79686a6f4','capture drift')
    print('observations',total,digest.hexdigest(),'actions',actions,'active',active,'nested',nested,'minimum gap',min(gaps))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('engine','archives','out','peer','reply'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--repeat',type=Path)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,sample)
    probe(out,defs)
    verify(out,a.peer,a.reply,a.repeat)
