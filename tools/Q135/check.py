"""Actual 99999 command timer and 30000 detection bodies with named observations."""
import json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import compile_opening,digest
from mugen_importer.opening_negative import compile_prefix
from mugen_importer.opening_menu import compile_menu
from mugen_importer.opening_actor import compile_actor,OpeningActors
from mugen_importer.opening_command import compile_command,CommandHelperHost,ai_helper_tick
archive,engine,out=map(Path,sys.argv[1:])
s,a,g,p=archive_inputs(archive,act_request='1');assert not g
ir=build_ir(s,a)
opening=compile_opening(ir,p['zipSha256'],p['definitionSha256'],engine,[5900,190,191,192,193])
prefix=compile_prefix(ir,opening,engine,s.sprite_source);menu=compile_menu(ir,prefix,opening,engine)
actor=compile_actor(ir,opening,prefix,menu,engine)
product=compile_command(ir,prefix,opening,actor,engine);pin=digest(product)
assert compile_command(ir,prefix,opening,actor,engine)==product
d=json.loads(product)
def host():return OpeningActors(actor,digest(actor),prefix,menu,4)
def session(h):return CommandHelperHost(product,pin,h)
h=host();h.create(1,1,-40);h.create(2,7,40);q=session(h)
# Source trigger names are sourced from named actual set controllers.
def setname(slot):
 r,=[x for x in d['commandBody']['rows']if x['kind']=='varset' and dict(x['params']).get('var('+str(slot)+')')=='12']
 return r['groups'][0][0]['args'][1]['value']
max_power=setname(32);charged=setname(16)
paths=visits=restores=refusals=0
for i in range(65):
 for side in (1,2):
  cmds=[]
  if side==1:
   if i==0:cmds=[max_power,'holdx','holdy','x','a']
   if i==2:cmds=['holdx']
   if 10<=i<40:cmds+=['holddown']
   if i==43:cmds+=[charged,'holdx']
   if i==50:cmds+=[charged,'holdx']
  else:
   if i==0:cmds=['b','y','recovery']
   if 1<=i<=30:cmds+=['holdback']
  old=q.snapshot();r=session(host());r.restore(old)
  a=q.tick(side,i,cmds,50 if side==1 else -50)
  b=r.tick(side,i,list(cmds),50 if side==1 else -50)
  assert a==b and q.snapshot()==r.snapshot() and len(a['visits'])==88
  v=a['vars'];f=a['fvars']
  if side==1:
   if i==0:assert v[32]==11 and v[0]==v[1]==2
   if i==1:assert v[32]==7 and v[0]==v[1]==1
   if i==2:assert v[32]==3 and v[0]==v[1]==0
   if i==3:assert v[32]==-1
   if i==39:assert f[4]==30 and f[6]==16
   if i==43:assert v[16]==11
   if i==44:assert f[4]==0 and f[6]==15
   if i==50:assert v[16]==11
   if i==64:assert f[6]==0
  else:
   if i==0:assert v[3]==v[2]==v[6]==2 and v[32]==0
   if i==30:assert f[1]==30 and f[3]==16
   if i==35:assert f[1]==0 and f[3]==15
  visits+=len(a['visits']);restores+=1
# test charged route before real charge: same named event, guard must decline.
fresh=host();fresh.create(1,1,-10);f=session(fresh)
a=f.tick(1,0,[charged,'holdx'],50);assert a['vars'][16]==0
# AI detector real duplicate command definitions; explicit observed named events.
assert ai_helper_tick(product,pin,[],0,0,0)['var59']==0
assert ai_helper_tick(product,pin,['a','AI'],0,0,0)['var59']==-1
assert ai_helper_tick(product,pin,['/command'],1,0,0)['var59']==-1
assert ai_helper_tick(product,pin,['AI'],2,0,0)['var59']==1
assert ai_helper_tick(product,pin,['a'],2,-1,0)['var59']==-1
assert ai_helper_tick(product,pin,[],2,1,1)['destroyRequested']
def reject(fn):
 global refusals
 try:fn()
 except (ValueError,KeyError,TypeError):refusals+=1;return
 raise AssertionError('expected refusal')
reject(lambda:q.tick(1,65,['not-source'],50))
reject(lambda:q.tick(1,64,[],50))
reject(lambda:q.tick(3,65,[],50))
reject(lambda:CommandHelperHost(product+b' ',pin,h))
z=json.loads(q.snapshot());z['helpers'][0]['token']=999;reject(lambda:session(host()).restore(json.dumps(z).encode()))
z=json.loads(q.snapshot());z['helpers'][0]['vars'][59]=1;reject(lambda:session(host()).restore(json.dumps(z).encode()))
out.write_bytes(product)
print(restores,'dual owner steps/restores',visits,'source controller visits','6 detector cases',refusals,'refusals',pin)
