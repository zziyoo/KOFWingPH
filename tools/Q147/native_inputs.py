"""Original native command compiler/buffer differential for complete 88-row CMD bank.
Private source names and traces are not committed.
"""
from pathlib import Path
import sys,runpy,json,tempfile,subprocess,os,hashlib,random,re
HERE=Path(__file__).resolve().parent
archive,old,product,engine,go,native,out=map(Path,sys.argv[1:])
# Reuse the exact extracted native implementation, not a Python recognizer.
sys.argv=[str(HERE.parent/'Q135/native_command.py'),str(archive),str(old),str(engine),str(go)]
g=runpy.run_path(sys.argv[0])
p=json.loads(product.read_bytes());defs=[]
for x in p['definitions']:
    e=dict(x['entries']);defs.append(dict(Name=x['name'],Cmd=e['command'],Time=int(e['time']),Buf=1))
assert len(defs)==88
names={d['Name']for d in defs}
def frame(bits,face):
    U,D,L,R,A,Bt,C,X,Y,Z,S=(bool(bits&(1<<i))for i in range(11))
    return dict(U=U,D=D,L=L,R=R,B=L if face==1 else R,F=R if face==1 else L,A=A,Bt=Bt,C=C,X=X,Y=Y,Z=Z,S=S)
def absolute(direction,buttons,face):
    m={'U':1,'D':2,'B':4 if face==1 else 8,'F':8 if face==1 else 4,'a':16,'b':32,'c':64,'x':128,'y':256,'z':512,'s':1024}
    return sum(m[k]for k in set(direction+buttons))
def path(defn,face):
    # Physical test stimuli independently derived from the declaration.
    # Neutral gaps, simultaneous direction/button, and release/charge are
    # inputs only; native Go decides whether any command activates.
    result=[0,0];cur=''
    for step in defn['Cmd'].split(','):
        keys=[];release=[]
        for tok in step.split('+'):
            tok=tok.strip();m=re.fullmatch(r'([~/]?)([0-9]*)(\$?)([UDBFaxyzbcs]+)',tok);assert m,tok
            pre,n,_,key=m.groups()
            if pre=='~':
                result += [absolute(key,'',face)]*max(2,int(n or 0))
                result += [0];cur=''
            else:keys.append(key)
        if keys:
            direction=''.join(k for k in keys if k.isupper())
            btn=''.join(k for k in keys if k.islower())
            if direction and direction==cur:result.append(0)
            if direction:cur=direction
            v=absolute(cur,btn,face)
            result.append(v)
            if btn:result.append(absolute(cur,'',face))
    result += [0,0]
    return [(v,face)for v in result]
labels=[];samples=[];truth=[]
for face in (1,-1):
    for i,d in enumerate(defs):
        labels.append(f'decl-{face}-{i}');samples.append(path(d,face));truth.append({})
    # Deterministic mixed inputs including simultaneous conflicting direction
    # levels (post-device scope only), held diagonals and button chords.
    for seed in (17,9871):
        rng=random.Random(seed);rows=[]
        for _ in range(200):
            bits=rng.choice([0,1,2,4,8,6,9,10,5,12,3,15])|rng.choice([0,16,32,64,128,256,512,1024,128+256,16+32,128+16+256])
            rows.extend([(bits,face)]*rng.randint(1,4))
        labels.append(f'mixed-{face}-{seed}');samples.append(rows);truth.append({})
    # Kain and Grant with long pauses and deliberate cancellation.
    for keyseq in ('UUDDUD','DDUUDU'):
        r=[(0,face)]
        for k in keyseq:r.extend([(absolute(k,'',face),face),(0,face)])
        r.extend([(absolute('F','',face),face),(0,face),(1024,face),(0,face)])
        labels.append(f'menu-{face}-{keyseq}');samples.append(r);truth.append({})
    # Actual command kernel checks facing changes while the absolute input
    # levels stay held; the game-side auto-turn itself is not simulated.
    r=[]
    for i in range(24):
        v=absolute('F' if i<12 else 'B','a' if i in (5,13,21)else '',face)
        actualFace=face if i<6 or 12<=i<18 else -face
        r.append((v,actualFace))
    labels.append(f'facing-flip-{face}');samples.append(r);truth.append({})
    # The long gap and extra directional edge must be interpreted by the
    # source timer/greater checks rather than by a literal sequence matcher.
    for gap,sequence in ((125,'UUDDUD'),(1,'UFUDDUD')):
        r=[(0,face)]
        for k in sequence:r.extend([(absolute(k,'',face),face),*[(0,face)]*gap])
        labels.append(f'menu-interference-{face}-{gap}');samples.append(r);truth.append({})
for path0 in sorted(native.glob('*.log')):
    data={};obs={};limit=0;births={}
    seat=int(path0.stem.split('-')[1])
    for line in path0.open():
        if line.startswith('Q142READY '):limit=int(line.split()[1])
        if line.startswith('Q143ALLOC '):
            _,t,id,_,_,_=line.split();births[int(id)]=int(t)
        if line.startswith('Q142 '):
            o=json.loads(line[5:])
            if o['stage']=='pre':
                root=next(x for x in o['roots'] if x['seat']==seat)
                data[o['tick']]=(o['input'][0],root['facing'])
        if line.startswith('Q145BODY '):
            q=json.loads(line[9:])
            if q['seat']==seat and q['stage']=='pre' and q['helper'] in (7600,99999,30000):
                active={bytes.fromhex(n).decode('latin1')for n in q['commands']}&names
                obs.setdefault(q['id'],{})[q['tick']]=(sorted(active),q['facing'])
    if path0.stem.endswith('idle'):limit=420
    assert limit
    # Native keyctrl helpers allocate/reset their own command lists. Their
    # first sample occurs on the *next* commandUpdate, not the birth tick.
    # A live helper has its own clock, even while its physical input comes
    # from the root's device. Never feed the current root's matched names.
    for actor,by_tick in sorted(obs.items()):
        born=births[actor];visible={t:v for t,v in by_tick.items()if t<limit}
        if not visible:continue
        assert all(f==data[t][1] for t,(_,f) in visible.items()),"unproved per-actor facing"
        if born in visible:assert visible[born][0]==[],"fresh reset clock not empty"
        later={t:[v] for t,(v,f) in visible.items()if t>born}
        if not later:continue
        last=max(later);assert last<limit
        labels.append(path0.stem+f'/actor-{actor}')
        samples.append([data[t]for t in range(born+1,last+1)])
        truth.append({t-born-1:v for t,v in later.items()})
paths=[[frame(v,f)for v,f in rows]for rows in samples]
with tempfile.TemporaryDirectory() as td:
    src=Path(td)/'probe.go';src.write_text(g['program'])
    r=subprocess.run([str(go),'run',str(src)],input=json.dumps(dict(Defs=defs,Paths=paths)).encode(),
      capture_output=True,env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'},check=True)
    native_named=json.loads(r.stdout)
checks=0;diff=[]
for label,rs,ts in zip(labels,native_named,truth):
    for t,values in ts.items():
        for v in values:
            checks+=1
            if sorted(rs[t])!=v:diff.append((label,t,sorted(rs[t]),v))
assert not diff,diff[:5]
out.write_text(json.dumps(dict(format=1,program=hashlib.sha256(product.read_bytes()).hexdigest(),
    paths=[dict(label=n,samples=s,active=[sorted(a)for a in r])for n,s,r in zip(labels,samples,native_named)]),separators=(',',':')))
reached=set(n for path0 in native_named for r in path0 for n in r)
print('native kernel samples',sum(map(len,samples)),'paths',len(samples),'live helper observations',checks,'reached names',len(reached),'of',len(names),'hash',hashlib.sha256(out.read_bytes()).hexdigest())
print('unreached source name count',len(names-reached))
