"""Real original source selections and bounded positive requests; no host simulation."""
import json,sys,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import compile_opening, OpeningBank
archive,engine,out=map(Path,sys.argv[1:])
s,a,g,p=archive_inputs(archive,act_request='1');assert not g
ir=build_ir(s,a)
wire=compile_opening(ir,p['zipSha256'],p['definitionSha256'],engine,[5900,190,191,192,193])
d=json.loads(wire);digest=hashlib.sha256(wire).hexdigest()
bank=OpeningBank(wire,digest)
assert [(r['state'],r['selected']['line'],r['suppressed'][0]['line'])for r in d['precedence']]==[(190,881,1355),(191,930,1372)]
assert [(n['state'],len(n['rows'])) for n in d['negative']]==[(-3,15),(-2,193),(-1,236)]
assert sum(len(r['all'])+sum(map(len,r['groups'])) for n in d['negative'] for r in n['rows'])==3530
def reject(fn):
    try:fn()
    except (ValueError,TypeError,KeyError):return
    raise AssertionError('expected refusal')
facts={'roundno':1,'roundsexisted':0,'teammode':'Single','p4name':'','helper7600':0,'explod78000':0,'enemy24':0}
def start(seed,life,var10=0):return bank.start(seed,1000,'Clone Zero','ikaruga',life,initialVar10=var10,facts=facts)
def advance(f,readbacks=()):
    import dataclasses
    r=bank.restore(json.loads(json.dumps(dataclasses.asdict(f))))
    assert r==f
    a=bank.step(f,readbacks);assert a==bank.step(r,readbacks)
    return a
reject(lambda:bank.step(start(1,1000),()))
reject(lambda:bank.step(start(1,1000),(1,1)))
reject(lambda:bank.start(1,1000,'Geese Howard','ikaruga',1000,initialVar10=0,facts=facts))
reject(lambda:bank.start(1,1000,'Andy Bogard','ikaruga',1000,initialVar10=0,facts=facts))
reject(lambda:OpeningBank(wire+b' ',digest))
reject(lambda:bank.start(1,1000,'Clone Zero','ikaruga',1000,initialVar10=0,facts={**facts,'helper7600':1}))
reject(lambda:bank.start(1,1000,'Clone Zero','ikaruga',1000,initialVar10=0,facts={**facts,'roundno':2}))
tests=0;steps=0;intro={};requests=0;voices=0
for seed in (1,2,3,17,191702,999999,2147483646):
 for firstLife in (0,1,1000):
  for var10 in (0,2):
    f=start(seed,1000,var10)
    p=advance(f,(firstLife,1000));steps+=1;requests+=len(p.requests)
    assert p.after.state==190 and p.after.life==1000 and p.after.vars[39]==int(firstLife==1)
    assert [r['kind']for r in p.requests]==(['changeanim'] if var10==2 else [])+['varrangeset','varrangeset','lifeset']+(['varset'] if firstLife==1 else [])+['lifeset','changestate']
    f=p.after
    import dataclasses
    forged=dataclasses.asdict(f);forged['zeroReadback']=0 if firstLife==1 else 1
    reject(lambda:bank.restore(forged))
    while not f.returned:
        p=advance(f);steps+=1;requests+=len(p.requests);voices+=sum(r['kind']=='playsnd' for r in p.requests);f=p.after
        if f.state in (191,192,193):
            intro[f.state]=intro.get(f.state,0)+int(f.time==0)
        assert steps<20000
    assert f.state==0 and f.draws==2 and f.life==1000
    reject(lambda:bank.step(f,()))
    tests+=1
assert set(intro)=={191,192,193}
assert compile_opening(ir,d['archive'],d['definition'],engine,[5900,190,191,192,193])==wire
out.write_bytes(wire)
print(tests,'isolated positive paths',steps,'checkpoint comparisons',intro,requests,'ordered requests',voices,'voice requests',tests*2+7,'refusals',digest)
