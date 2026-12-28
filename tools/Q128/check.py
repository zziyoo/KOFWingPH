"""Original-source first negative prefix, no native actor or rendering claim."""
import json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import compile_opening,digest
from mugen_importer.opening_negative import compile_prefix,execute_prefix,config_prefix
archive,engine,out=map(Path,sys.argv[1:])
s,a,g,p=archive_inputs(archive,act_request='1');assert not g
ir=build_ir(s,a)
opening=compile_opening(ir,p['zipSha256'],p['definitionSha256'],engine,[5900,190,191,192,193])
product=compile_prefix(ir,opening,engine,s.sprite_source)
pin=digest(product)
assert compile_prefix(ir,opening,engine,s.sprite_source)==product
d=json.loads(product)
assert [(x['state'],len(x['rows'])) for x in d['helpers']]==[(40000,42),(7600,29),(99999,88),(9900,59)]
assert d['marker']['spritePresent'] is False
def reject(fn):
 try:fn()
 except (ValueError,KeyError,TypeError):return
 raise AssertionError('expected refusal')
cases=0
for pal in (1,2,7,12):
 for side in (1,2):
  for existing in (False,True):
   for life in (0,1):
    v=[0]*60;v[39]=life;v[55]=2;v[1]=8;v[2]=7;v[5]=1;v[9]=4
    facts=dict(pal=pal,side=side,existing=existing,life=1000,vars=v)
    a=execute_prefix(product,pin,facts)
    b=execute_prefix(product,pin,json.loads(json.dumps(facts)))
    assert a==b and len(a['visits'])==33
    assert a['vars'][55]==a['vars'][1]==a['vars'][2]==a['vars'][5]==0
    assert a['vars'][9]==4 # Native Null is not VarSet.
    assert [r['id'] for r in a['requests'] if r['kind'] in ('helper','explod')]==([] if existing else [78412,40000,7600,99999])
    assert [r['value'] for r in a['requests'] if r['kind']=='lifeset']==([249] if life else [])
    assert a['halt']==[-2,18]
    c=config_prefix(product,pin,[0]*60,a['vars'])
    assert c['local'][1]==5 and c['local'][3]==1 and c['local'][4]==0 and c['local'][10]==1 and c['local'][0]==0 and c['local'][2]==1
    assert c['parent'][57]==c['parent'][56]==6 and c['parent'][24]==0 and c['halt']==[40000,9]
    cases+=1
reject(lambda:execute_prefix(product+' '.encode(),pin,facts))
reject(lambda:execute_prefix(product,pin,{**facts,'pal':13}))
reject(lambda:execute_prefix(product,pin,{**facts,'vars':[0]*59+[1]}))
reject(lambda:execute_prefix(product,pin,{**facts,'life':0}))
out.write_bytes(product)
print(cases,'explicit observation cases',cases*33,'ordered root visits',cases*9,'config prefix visits','4 refusals',pin)
