"""Observe second physical borrowed contact and freeze its actual input tape."""
from argparse import ArgumentParser
from pathlib import Path
from hashlib import sha256
import json
import os
import subprocess
from tempfile import TemporaryDirectory

def rows(raw):
    result=[]
    for line in raw.splitlines():
        if not line.startswith(b'Q80 '):continue
        words=line.decode().split()
        tick=int(words[1])
        if tick!=len(result):raise ValueError("native tick discontinuity")
        fields={}
        for w in words[2:]:
            k,v=w.split('=',1)
            if k in fields:raise ValueError("duplicate native observation")
            fields[k]=v.split('/')
        result.append(fields)
    if not result:raise ValueError("no actual native rows")
    return result

def observe(raw):
    r=rows(raw)
    if not any(x['mode'][0]=='2' for x in r):raise ValueError('original Grant missing')
    states=[int(x['A'][0]) for x in r]
    if not all(n in states for n in (1550,1551,1552)):raise ValueError('original physical chain missing')
    nx=lambda x:int(x['D'][0])
    contacts=[i for i in range(1,len(r)) if nx(r[i])==5620 and nx(r[i-1])!=5620]
    if len(contacts)!=1:raise ValueError('expected one actual custom-state contact')
    i=contacts[0];before,hit,paid=r[i-1],r[i],r[i+1]
    if int(hit['A'][0])!=1552 or int(hit['life'][1])!=int(before['life'][1]) or int(paid['life'][1])>=int(hit['life'][1]) or hit['owners'][2]!='false':
        raise ValueError('custom-state entry without actual authored attacker contact')
    body=[]
    for tick in range(i,len(r)):
        x=r[tick]
        if nx(x) not in (5620,5621,5622):break
        if x['owners'][2]!='false':raise ValueError('borrowed state lost issuer seat')
        body.append((tick,x))
    else:raise ValueError('receiver did not return')
    if set(nx(x) for _,x in body)!={5620,5621,5622}:raise ValueError('incomplete actual borrowed body chain')
    if nx(r[tick])!=5120 or r[tick]['owners'][2]!='true':raise ValueError('receiver did not selfstate into own live common')
    if not any(nx(x)==5622 and int(x['D'][1])>=21 and x['owners'][3]=='true' for _,x in body):
        raise ValueError('foreign state with own AIR never observed')
    # High-level proof of actual damage, ownership and return; do not assume
    # this is a complete source-derived host or use native output as gameplay.
    return dict(frames=len(r),contact=i,returnTick=tick,borrowedGlobalFrames=len(body),
                hitLoss=int(hit['life'][1])-int(paid['life'][1]),attackerPause=int(hit['pause'][0]),receiverPause=int(hit['pause'][1]),
                hitshake=int(hit['shake'][0]),hitX=hit['ghv'][0],
                ownerBefore=before['owners'][2],ownerAfter=r[tick]['owners'][2],
                bodyTransitions=[dict(tick=j,state=nx(x),time=int(x['D'][1]),pause=x['pause'][1],shake=x['shake'][0])
                    for j,x in body if j==i or nx(x)!=nx(r[j-1])])

def tape(raw):
    return ''.join(' '.join(x['input'])+'\n' for x in rows(raw)).encode()

def capture(build,seat,gap,tape_path=None):
    with TemporaryDirectory() as d:
        cwd=Path(d)
        for k in ('data','chars'):(cwd/k).symlink_to(build/k,target_is_directory=True)
        env=dict(os.environ,SWAP=str(seat),NOEXTRA='0',Q92GAP=str(gap),Q92ACTOR='zero',Q270WAKE='1',GOMAXPROCS='1')
        if tape_path:env['Q275_TAPE']=str(tape_path.resolve())
        return subprocess.run([build/'Q275Native.test','-test.run','^TestQ92$','-test.v'],cwd=cwd,env=env,
                              stdout=subprocess.PIPE,stderr=subprocess.STDOUT)

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    p.add_argument('--build',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    p.add_argument('--seat',choices=(0,1),type=int,required=True);p.add_argument('--gap',type=int,required=True)
    p.add_argument('--tape',type=Path);a=p.parse_args()
    if a.out.resolve().is_relative_to(Path(__file__).resolve().parents[2]):p.error('private output only')
    a.out.mkdir(mode=0o700)
    r=capture(a.build.resolve(),a.seat,a.gap,a.tape)
    (a.out/'native.log').write_bytes(r.stdout)
    if r.returncode or r.stdout.splitlines()[-1]!=b'PASS':raise SystemExit('native probe did not finish; inspect private log')
    print(json.dumps(observe(r.stdout),sort_keys=True))
    schedule=tape(r.stdout);(a.out/'input.txt').write_bytes(schedule)
    print('physical input SHA-256',sha256(schedule).hexdigest())
