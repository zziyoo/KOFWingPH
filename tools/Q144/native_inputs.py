"""Private input fixture from the original Q135 extracted native command kernel.
Original source definitions and native command names stay in a private output.
"""
from pathlib import Path
import sys,runpy,json,tempfile,subprocess,os,hashlib
here=Path(__file__).resolve().parent
archive,command,engine,go,out=map(Path,sys.argv[1:])
sys.argv=[str(here.parent/'Q135/native_command.py'),str(archive.resolve()),str(command.resolve()),str(engine.resolve()),str(go.resolve())]
g=runpy.run_path(sys.argv[0])
names={'a','b','c','x','y','z','start','B','D','F','U','AI','/command'}
paths=list(g['paths'])
# Independent named device sample sequences, both absolute facings, all
# original buttons and dollar cardinals. Conflicting direction levels are
# admitted here as native post-device observations, not an SOCD policy.
def path(side):
    result=[]
    def put(n=1,direction='',buttons=''):
        for _ in range(n):
            b='B'in direction;f='F'in direction
            result.append(dict(U='U'in direction,D='D'in direction,B=b,F=f,L=b if side==1 else f,R=f if side==1 else b,
                A='a'in buttons,Bt='b'in buttons,C='c'in buttons,X='x'in buttons,Y='y'in buttons,Z='z'in buttons,S='s'in buttons))
    put(2)
    for k in 'abcxyzs':
        put(1,buttons=k);put(2,buttons=k);put()
    for d in ('F','B','U','D','DF','DB','UF','UB','FB','DU','DUFB',''):
        put(1,d);put(3,d);put(1,d,'a');put(1,d,'ay');put()
    put(3,buttons='abcxyzs');put(1,buttons='xyz');put(3)
    # While a direction stays held, changing any axis can retrigger the
    # native dollar-cardinal press predicate.
    for d in ('F','DF','F','UF','F','FB','F',''):
        put(2,d)
    return result
paths += [path(1),path(2)]
with tempfile.TemporaryDirectory() as td:
    p=Path(td)/'probe.go';p.write_text(g['program'])
    r=subprocess.run([str(go.resolve()),'run',str(p)],input=json.dumps(dict(Defs=g['defs'],Paths=paths)).encode(),
        capture_output=True,env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'},check=True)
    rows=json.loads(r.stdout)
assert rows[:2]==g['results'] and rows[2]==rows[3]
output={'format':1,'command':hashlib.sha256(command.read_bytes()).hexdigest(),'paths':[
    {'inputs':p,'active':[sorted(set(a)&names) for a in result]}
    for p,result in zip(paths,rows)]}
out.write_text(json.dumps(output,separators=(',',':')))
print('detector named physical samples',sum(len(r)for r in rows),'paths',len(rows),hashlib.sha256(out.read_bytes()).hexdigest())
