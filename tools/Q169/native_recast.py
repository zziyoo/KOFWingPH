"""Two real held-direction commands. Only the round-start power is configured."""
from argparse import ArgumentParser
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Q168'))
from native_continuous import build, instrument, require


def observe(out, code):
    code = instrument(out, code)
    source = out/'src/char.go'
    before, entry, body = source.read_text().partition('func (c *Char) destroySelf(')
    require(entry, 'unknown DestroySelf')
    for marker, trace in [
        ('h.id = sys.newCharId()', r'fmt.Printf("ALLOC %d %d/%d/%d\n",q133Tick,c.id,h.id,h.helperIndex)'),
        ('c.setCSF(CSF_destroy)', r'fmt.Printf("RETIRE %d %d/%d\n",q133Tick,c.id,c.helperId)')]:
        require(body.count(marker) == 1, 'unknown helper operation')
        body = body.replace(marker, marker+'\n\t'+trace)
    source.write_text(before+entry+body)
    return code


def cases():
    approach = [(0,386,44,'F'), (1,386,42,'F')]
    repeat = [(0,480,1,'F'), (0,481,12,'B'), (0,493,1,'F'), (0,494,1,'X')]
    close = [(0,682,45,'F'), (1,682,57,'F')]
    return {
        'paid': approach+repeat+close+[(1,790,1,'X'), (1,828,10,'F'), (0,878,1,'X')],
        'trade': approach+repeat+close+[(0,790,1,'X'), (1,790,1,'X')],
        'wide': [(0,386,46,'F'), (1,386,27,'F')]+repeat+[(0,682,55,'F'), (1,682,61,'F'), (1,810,1,'X')],
        'guard': approach+repeat+[(1,543,13,'B'), (1,660,9,'F'), (1,730,1,'X')],
        'miss': repeat+[(0,660,42,'F'), (1,660,43,'F'), (1,772,1,'X')],
        'dry': repeat,
    }


def verify(out):
    digest = sha256()
    for name in cases():
        for seat in (0,1):
            rows = (out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(r.startswith(k) for r in rows)==920
                    for k in (b'STEP ',b'LEDGER ',b'FALL ',b'AUX ')), 'incomplete native session')
            for k in (b'ALLOC ',b'RETIRE '):
                require(sum(r.startswith(k) for r in rows)==(1 if name=='dry' else 2), 'object lifetime')
            if name=='dry':
                presses=[r.split() for r in rows if r.startswith(b'STEP 494 ')]
                require(len(presses)==1 and presses[0][2]==b'128' and presses[0][8].startswith(b'200/0/1/200/')
                        and presses[0][8].split(b'/')[8]==b'0', 'unfunded command did not fall back')
            for r in rows:
                if r.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',
                                 b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ')):
                    digest.update(r+b'\n')
    print('native',digest.hexdigest())
    require(digest.hexdigest()=='63d47d070fd711e3388a9e4d7d57f0307a68057b2b7866ff261dcfca42414200','native drift')


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    for key in ('archives','engine','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    args = parser.parse_args()
    out = args.out.resolve()
    subject, peer = build(args.engine,args.archives,out,observe)
    for name, events in cases().items():
        keys = [['.']*920 for _ in range(2)]
        for role,t,n,key in events:
            require(t>198 and t+n<=920 and keys[role][t:t+n]==['.']*n,'overlapping command')
            keys[role][t:t+n]=[key]*n
        for seat in (0,1):
            env = dict(os.environ,SUBJECT=subject,CONTROL=peer,SLOT='1',SEAT=str(seat),GAP='120',
                       TURN='197',POWER='1000' if name=='dry' else '2000',HOLD='1',NOEXTRA='0',
                       AFTER_A=''.join(keys[0]),AFTER_D=''.join(keys[1]))
            with (out/f'{name}-{seat}.log').open('xb') as stream:
                subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],cwd=out,
                               stdout=stream,stderr=subprocess.STDOUT,check=True,env=env)
    verify(out)
