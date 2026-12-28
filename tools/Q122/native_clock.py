"""Extract the pinned native AIR clock functions; no native duel is claimed."""
import json,subprocess,sys,tempfile,os
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q94'))
from native_aabb import extract
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.ground_body_product import BodyBank,digest,PINS
p=Path(sys.argv[1]);engine=Path(sys.argv[2]);go=Path(sys.argv[3]).resolve()
assert digest((engine/'src/anim.go').read_bytes())==PINS['src/anim.go']
raw=(engine/'src/anim.go').read_text(); common=(engine/'src/common.go').read_text()
functions='\n'.join([extract(common,'Max['),extract(raw,'(a *Animation) AnimTime('),extract(raw,'(a *Animation) AnimElemTime(')])
program='''package main
import("encoding/json";"os")
type AnimFrame struct{Time int32}
type Animation struct{frames []AnimFrame;curtime,totaltime int32}
'''+functions+'''
type Case struct{Durations []int32;Tick int32}
type Result struct{Clock int32;Elements []int32}
func main(){var q []Case;if e:=json.NewDecoder(os.Stdin).Decode(&q);e!=nil{panic(e)};out:=[]Result{}
for _,c:=range q{a:=Animation{curtime:c.Tick};for _,d:=range c.Durations{a.frames=append(a.frames,AnimFrame{d});a.totaltime+=d}
r:=Result{Clock:a.AnimTime()};for i:=range a.frames{r.Elements=append(r.Elements,a.AnimElemTime(int32(i+1)))};out=append(out,r)};json.NewEncoder(os.Stdout).Encode(out)}
'''
wire=p.read_bytes();bank=BodyBank(wire,digest(wire));spec=json.loads(wire);queries=[];refs=[]
for b in spec['bodies']:
 d=b['durations']
 for t in range(sum(d)+1):
  queries.append(dict(Durations=d,Tick=t));refs.append((b['state'],t,d))
with tempfile.TemporaryDirectory() as td:
 src=Path(td)/'probe.go';src.write_text(program)
 r=subprocess.run([str(go),'run',str(src)],input=json.dumps(queries).encode(),capture_output=True,env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'},check=True)
rows=json.loads(r.stdout);assert len(rows)==len(refs)
n=0
for row,(state,t,d) in zip(rows,refs):
 assert row['Clock']==t-sum(d)
 assert row['Elements']==[t-sum(d[:i]) for i in range(len(d))]
 n+=1+len(d)
print(len(rows),'native clock cases',n,'exact clock/element comparisons')
