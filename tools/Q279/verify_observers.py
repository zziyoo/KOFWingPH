"""The only allowed observer difference is the extra read-only register field."""
from argparse import ArgumentParser
from pathlib import Path
import re
def normalized(path,observed):
    rows=[line for line in path.read_bytes().splitlines() if line.startswith(b'Q80 ')]
    if not rows:raise ValueError('no native rows')
    if observed:
        if any(len(re.findall(rb' q279=[^ ]+',line))!=1 for line in rows):raise ValueError('missing or duplicate register field')
        rows=[re.sub(rb' q279=[^ ]+',b'',line) for line in rows]
    return rows
if __name__=='__main__':
    p=ArgumentParser();p.add_argument('--evidence',type=Path,required=True);a=p.parse_args()
    count=0
    for gap in (50,75,100,125,150):
        for seat in (0,1):
            plain=a.evidence/f'plain-{gap}-{seat}';observe=a.evidence/f'observe-{gap}-{seat}'
            if (plain/'input.txt').read_bytes()!=(observe/'input.txt').read_bytes():raise ValueError('physical tape changed')
            rows=normalized(plain/'native.log',False)
            if rows!=normalized(observe/'native.log',True):raise ValueError(f'observer altered execution {gap}:{seat}')
            count+=len(rows)
    print(f'10 physical tapes, {count} unchanged native rows')
