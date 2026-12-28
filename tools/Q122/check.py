"""Private source-product gate: no match or collision authority."""
import sys, json, hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.ground_body_product import compile_bank, BodyBank
from dataclasses import asdict, replace
archive=Path(sys.argv[1]);engine=Path(sys.argv[2]);const=Path(sys.argv[3])
s,a,g,p=archive_inputs(archive,ikemen_root=engine)
assert not g
ir=build_ir(s,a)
wire=compile_bank(ir,p['zipSha256'],[210,231,240,440],engine,const)
digest=hashlib.sha256(wire).hexdigest()
bank=BodyBank(wire,digest)
# Exact source routes and inclusive near threshold. Unadmitted route must refuse.
cases=[(210,'y',18.25,False,38,[(9,2),(12,3)]),(231,'a',18,False,16,[(1,0),(4,1)]),
       (240,'b',18.25,False,26,[(4,0),(6,1),(9,2)]),(440,'b',3,True,22,[(11,1)])]
def reject(fn):
    try:fn()
    except (ValueError,TypeError):return
    raise AssertionError('expected refusal')
for button,gap,down in [('y',18,False),('a',18.25,False),('b',18,False),('x',50,False)]:
    reject(lambda:bank.start(button,gap,down,1))
steps=0;hits=0;widths=0;filters=0;routes=0;refusals=4
for state,button,gap,down,duration,expected in cases:
    for seat in (-1,1):
        for condition in ('whiff','contactAge1','olderHit','air'):
            f=bank.start(button,gap,down,seat);assert f.state==state
            got=[];w=[];h=[];routes+=1
            while not f.returned:
                mc=1 if condition=='contactAge1' else 2 if condition=='olderHit' else 0
                mh=2 if condition=='olderHit' else 0
                p2='A' if condition=='air' else 'S'
                restored=bank.restore(json.loads(json.dumps(asdict(f))))
                assert restored==f
                o=bank.step(f,mc,mh,p2);assert o==bank.step(restored,mc,mh,p2)
                for e in o.requests:
                    if e['kind']=='hitdef':
                        got.append((f.time,e['site']))
                        assert e['payload']['hitgetpower']=={45:31,20:14,15:10,35:24,80:56}[e['payload']['damage']]
                        assert e['payload']['hitgivepower'] in (9,12,21,27,48)
                    elif e['kind']=='width':w.append((f.time,e['payload']['value']))
                    elif e['kind']=='hitby':h.append(f.time)
                steps+=1;f=o.after
            assert f.time==duration+1,(state,f.time,duration)
            exp=expected if condition in ('whiff','olderHit') or state in (231,440) else expected[:1]
            assert got==exp,(state,condition,got,exp)
            assert f.destination==(11 if down else 0)
            width_expected={210:[(t,[25,0]) for t in (1,2)]+[(t,[30,0]) for t in (3,4,5)],440:[(t,[30,0]) for t in (7,8,9,10)]}.get(state,[])
            assert w==width_expected,(state,w,width_expected)
            assert h==(list(range(duration+1)) if state==210 and condition=='olderHit' else []),(state,h)
            reject(lambda:bank.step(f,0,0,'S'));refusals+=1
            reject(lambda:bank.restore({**asdict(f),'time':f.time+1}));refusals+=1
            hits+=len(got);widths+=len(w);filters+=len(h)
f=bank.start('a',18,False,1);f=bank.step(f,0,0,'S').after
o=bank.step(f,0,0,'S');o.requests[0]['payload']['damage']=999
assert bank.step(f,0,0,'S').requests[0]['payload']['damage']==20
assert compile_bank(ir,p['zipSha256'],[210,231,240,440],engine,const)==wire
# Same compiler and evaluator, other real original single-hit bodies.
controlwire=compile_bank(ir,p['zipSha256'],[211,230,241,410,430],engine,const)
controlbank=BodyBank(controlwire,hashlib.sha256(controlwire).hexdigest())
for target,button,gap,down in [(211,'y',18,False),(230,'a',19,False),(241,'b',18,False),(410,'y',20,True),(430,'a',20,True)]:
    f=controlbank.start(button,gap,down,1);assert f.state==target
    count=0
    while not f.returned:
        o=controlbank.step(f,0,0,'S');count+=sum(x['kind']=='hitdef' for x in o.requests);f=o.after
    assert count==1
print('5 additional original single-hit portability controls')
reject(lambda:BodyBank(wire+b' ',digest));refusals+=1
print(f'{routes} source routes {steps} restore comparisons {hits} HitDef requests {widths} Width requests {filters} HitBy requests {refusals} refusals digest {digest}')
Path(sys.argv[4]).write_bytes(wire)
