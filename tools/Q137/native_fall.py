"""Extend the Q133 native probe through the receiver's first free input."""
from argparse import ArgumentParser
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent/'Q133'))
from native_chain import build, customize, require

CASES = [(300,1000,197,1),(120,1000,197,1),(120,0,197,1),
         (300,1000,199,38),(120,1000,199,38)]


def observe(out, code):
    code = customize(out, code)
    # Observe the three evaluated clipboard operands in their actual action
    # slot. Never re-evaluate an expression just to print its value.
    bytecode=out/'src/bytecode.go'
    text=bytecode.read_text()
    start=text.index('func (sc displayToClipboard) Run')
    end=text.index('type appendToClipboard',start)
    old='params = append(params, e.run(c).ToAny())'
    require(text[start:end].count(old)==1,'clipboard observer')
    new=r'''value:=e.run(c)
                fmt.Printf("OPERAND %d %d/%d/%d\n",q133Tick,c.playerNo,len(params),value.ToI())
                params = append(params,value.ToAny())'''
    bytecode.write_text(text[:start]+text[start:end].replace(old,new)+text[end:])
    marker = '        tick++'
    require(code.count(marker)==1 and code.count('step(key,0)')==1, 'unknown native loop')
    code = code.replace(marker, r'''
        fmt.Printf("FALL %d %08x/%08x %08x/%08x/%08x/%08x %d/%d/%d/%d/%t/%t/%d/%d %d/%d/%d/%d/%d/%d %d/%d\n",
            tick,math.Float32bits(a.pos[1]),math.Float32bits(a.vel[1]),
            math.Float32bits(d.pos[1]),math.Float32bits(d.vel[1]),math.Float32bits(d.ghv.yaccel),
            math.Float32bits(d.ghv.fall_yvelocity),d.ghv.hitshaketime,d.ghv.hittime,d.ghv.fall_time,
            d.ghv.fallcount,d.ghv.fallflag,d.canRecover(),d.ghv.down_recovertime,d.sysVarGet(1).ToI(),
            d.ss.stateType,d.ss.moveType,d.hitby[0].time,d.hitby[0].flag,d.hitby[1].time,d.hitby[1].flag,
            d.ghv.damage,d.ghv.hitcount)
        tick++''')
    code = code.replace('q127Sounds+=',r'''if p.ffx!="" {fmt.Printf("BANK %d %d/%s/%d/%d\n",q133Tick,c.playerNo,p.ffx,p.group,p.number)}
    q127Sounds+=''')
    return code.replace('for tick<400 {','''last:=400
    if os.Getenv("FOLLOW")=="1" {last=490}
    for tick<last {''').replace('step(key,0)', '''var peer InputBits
        if tick>=400 && tick<412 {peer=back}
        if tick==464 {peer=IB_X}
        step(key,peer)''')


def run(out, subject, peer):
    old = [sha256(),sha256()]
    digest = sha256()
    operands = sha256()
    for index,(gap,power,turn,held) in enumerate(CASES):
        follow = gap==120 and power>0
        for seat in (0,1):
            path=out/f'{gap}-{power}-{turn}-{held}-{seat}.log'
            env=dict(os.environ,SUBJECT=subject,CONTROL=peer,SLOT='1',SEAT=str(seat),GAP=str(gap),
                     TURN=str(turn),POWER=str(power),HOLD=str(held),NOEXTRA='0',FOLLOW=str(int(follow)))
            with path.open('xb') as stream:
                subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],cwd=out,
                               stdout=stream,stderr=subprocess.STDOUT,check=True,env=env)
            rows=path.read_bytes().splitlines()
            require(sum(r.startswith(b'FALL ') for r in rows)==(490 if follow else 400),'native clock')
            for r in rows:
                if r.startswith(b'OPERAND '):
                    operands.update(r+b'\n')
                if r.startswith((b'BIRTH ',b'RESET ',b'STEP ',b'AUX ')) and int(r.split()[1])<400:
                    old[index//3].update(r+b'\n')
                if r.startswith((b'FALL ',b'BANK ',b'BIND ',b'HIT ',b'STEP ',b'AUX ')):
                    digest.update(r+b'\n')
            print(path.name,flush=True)
    require([h.hexdigest() for h in old]==[
        '3466a3b949398c75ef622b9b995c930d34da58d5186c70dc8511e217e569f724',
        '5c37f2a8a851e7213c1ed6781658257de196ea214573f7893551e18ac3e0e2d7'],'Q133 observation drift')
    ledger=sha256()
    for path in sorted(out.glob('*.log')):
        for row in path.read_bytes().splitlines():
            if row.startswith((b'BIND ',b'HIT ')):
                ledger.update(row+b'\n')
    require(ledger.hexdigest()=='8b5fc47edb7a727c866967b276f4c34e294397fa98ab8834cadf539013f7b4c5',
            'Q133 target or binding drift')
    require(operands.hexdigest()=='23ef86dd92bd8ded07b351413356dae05d4996a87476201f430df2ee44f7791e',
            'native operand drift')
    print('native',digest.hexdigest(),operands.hexdigest())
    require(digest.hexdigest()=="96e8628a2683e4cdae9cb847f992c9670922c7b21e2ff025fd4b482a5a71dd40","native fall drift")


if __name__=='__main__':
    p=ArgumentParser()
    for k in ('out','engine','archives'):
        p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args()
    out=a.out.resolve()
    run(out,*build(a.engine,a.archives,out,observe))
