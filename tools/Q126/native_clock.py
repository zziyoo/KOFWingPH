"""Exact pinned native integer RNG and AIR clock functions, not a native actor."""
import json,sys,subprocess,tempfile,os
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/MugenImporter'),str(ROOT/'tools/Q94')]
from native_aabb import extract
from mugen_importer.opening_product import OpeningBank,PINS,digest,rand
product,engine,go=map(Path,sys.argv[1:])
for key,h in PINS.items():assert digest((engine/key).read_bytes())==h
common=(engine/'src/common.go').read_text();anim=(engine/'src/anim.go').read_text()
funcs='\n'.join(extract(common,n)for n in ('Max[','Btoi(','Random()','Rand(','RandI('))
funcs+='\n'+'\n'.join(extract(anim,n)for n in ('(a *Animation) curFrame()','(a *Animation) CurrentFrame()','(a *Animation) animSeek(','(a *Animation) Action()','(a *Animation) AnimTime()','(a *Animation) AnimElemTime('))
funcs+='\n'+extract(anim,'(a *Animation) UpdateSprite()').split('// Change to a new sprite if necessary',1)[0]+'}\n'
program='''package main
import("encoding/json";"os")
const IMax=int32(^uint32(0)>>1)
type System struct{randseed int32}
var sys System
type AnimFrame struct{Time int32}
type Animation struct{frames []AnimFrame;totaltime,curtime,looptime,prelooptime,curelem,curelemtime,loopstart,loopcount int32;loopend,newframe bool}
'''+funcs+'''
type Query struct{Seed int32;Durations []int32;Air int32}
type Result struct{Seed,First,Second,Air,Element int32;Times []int32}
func main(){var q []Query;if e:=json.NewDecoder(os.Stdin).Decode(&q);e!=nil{panic(e)};out:=[]Result{}
for _,x:=range q{sys.randseed=x.Seed;r:=Result{First:RandI(0,2),Second:RandI(0,2),Seed:sys.randseed}
var a Animation;for _,t:=range x.Durations{a.frames=append(a.frames,AnimFrame{Time:t});if t<0{a.totaltime=-1}else if a.totaltime>=0{a.totaltime+=t}}
a.looptime=a.totaltime;a.newframe=true
for i:=int32(0);i<x.Air;i++{a.Action()}
r.Air=a.curtime;r.Element=a.curelem+1
for i:=range a.frames{r.Times=append(r.Times,a.AnimElemTime(int32(i+1)))}
out=append(out,r)};json.NewEncoder(os.Stdout).Encode(out)}
'''
wire=product.read_bytes();d=json.loads(wire);bank=OpeningBank(wire,digest(wire))
facts={'roundno':1,'roundsexisted':0,'teammode':'Single','p4name':'','helper7600':0,'explod78000':0,'enemy24':0}
queries=[];refs=[]
for seed in (1,2,3,17,191702,999999,2147483646):
 f=bank.start(seed,1000,'Clone Zero','ikaruga',1000,initialVar10=0,facts=facts)
 f=bank.step(f,(0,1000)).after
 while not f.returned:
  o=bank.step(f)
  if f.state in (191,192,193):
   # Feed the observed isolated air clock after ChangeAnim requests. The
   # native animation functions independently advance the source AIR.
   air=0 if any(r['kind']=='changeanim' for r in o.requests) else f.air
   ds=d['actions'][str(f.animation)]
   queries.append(dict(Seed=seed,Durations=ds,Air=air))
   refs.append((seed,f.state,air,ds,[r['kind']for r in o.requests],o.after))
  f=o.after
with tempfile.TemporaryDirectory() as td:
 path=Path(td)/'probe.go';path.write_text(program)
 p=subprocess.run([str(go.resolve()),'run',str(path)],input=json.dumps(queries).encode(),capture_output=True,env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'})
 if p.returncode:raise RuntimeError(p.stderr.decode())
native=json.loads(p.stdout);assert len(native)==len(refs)
voices=returns=0
voiceElement={191:8,192:15,193:7};endElement={191:16,192:21,193:11}
for row,(seed,state,air,ds,kinds,after) in zip(native,refs):
 first,v1=rand(seed,0,2);last,v2=rand(first,0,2)
 assert (row['Seed'],row['First'],row['Second'])==(last,v1,v2) and state==191+v2
 assert row['Air']==air and row['Times']==[air-sum(max(0,t)for t in ds[:i])for i in range(len(ds))]
 assert row['Element']==next((i+1 for i,t in enumerate(ds) if t<0 or air<sum(ds[:i+1])),len(ds))
 voice=row['Times'][voiceElement[state]-1]==0;leave=row['Times'][endElement[state]-1]>=4
 assert voice==('playsnd'in kinds) and leave==('changestate'in kinds)
 assert after.returned==leave
 voices+=voice;returns+=leave
print(len(native),'native RNG + AIR observations',sum(len(x['Times']) for x in native),'element clock values',voices,'voice condition matches',returns,'terminal matches (not native duel)')
