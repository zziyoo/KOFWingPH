"""Independent first displayed-contact calculation using pinned native AABB.
This invokes the extracted native geometry functions, not a full native duel.
All source-specific input and output remain private."""
import argparse, json, os, subprocess, sys, tempfile
from hashlib import sha256
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"Q94"))
from native_aabb import extract, COMMON, require

def build(normal, geometry, engine, go, out):
    require(sha256(normal.read_bytes()).hexdigest()=="6c4713409ba94e293a6bc39b2b87cf51d7d3c283d1b843f6a411a8529d71a37d","normal source")
    require(sha256(geometry.read_bytes()).hexdigest()=="569f739191413d1ea28bbfb3b383102fce2988bd42e307c9b5cd84344ca025b1","geometry source")
    source=(engine/"src/common.go").read_bytes()
    require(sha256(source).hexdigest()==COMMON,"native common")
    n=json.loads(normal.read_bytes()); g=json.loads(geometry.read_bytes())
    ge={s["state"]:s for s in g["states"]}
    routes=[]; queries=[]
    gaps=(34,40,55.75,56,70,85,100,114.75,115,115.25,116,120,122,123,147,159,175,200,280)
    for s in n["states"]:
        state=s["state"]; duration=s["durations"]; box=ge[state]
        require(duration==box["durations"],"body/display durations")
        start=[sum(duration[:i]) for i in range(len(duration))]
        activate={}; shift={}
        for site,c in enumerate(s["controllers"]):
            if c["kind"] not in ("hitdef","posadd"):continue
            for group in c["groups"]:
                expr,=[t for t in group if t["kind"]=="legacy-animelem"]
                require(expr["value"]=="=","source exact element offset")
                element,off=(int(o["value"]) for o in expr["args"])
                tick=start[element-1]+off
                if c["kind"]=="hitdef":
                    require(tick not in activate,"one source hitdef per tick")
                    activate[tick]=site
                else:
                    require(tick not in shift,"one source displacement per tick")
                    shift[tick]=int(c["params"]["x"])
        for gap in gaps:
            if state<400 and (gap<56)!=(state%10==5):continue
            for face in (-1,1):
                route=dict(state=state,face=face,gap=gap,begin=len(queries),pushRejected=False)
                active=None; at=None; offset=0
                for t in range(sum(duration)):
                    if t in activate:active=activate[t];at=t
                    offset+=shift.get(t,0)
                    relative=gap-offset
                    if relative<=33:
                        route["pushRejected"]=True
                        break
                    if active is None:continue
                    element=max(i for i,x in enumerate(start) if x<=t)
                    for a,A in enumerate(box["boxes"][element]):
                        for h,H in enumerate(g["hurt"]):
                            queries.append(dict(A=A,H=H,Face=face,Gap=relative,
                                meta=dict(site=active,activation=at,time=t,element=element+1,attack=a,hurt=h)))
                route["end"]=len(queries);routes.append(route)
    funcs="\n\n".join(extract(source.decode(),name) for name in ("Min[","Max[","Abs[","NormalizeRect[","RectIntersectAABB("))
    program='''package main
import ("encoding/json";"os";"math")
'''+funcs+'''
type Case struct { A,H [4]float32; Face,Gap float32 }
type Result struct { Hit bool; X,Y uint32 }
func main(){
 var cases []Case; if e:=json.NewDecoder(os.Stdin).Decode(&cases);e!=nil{panic(e)}
 results:=make([]Result,0,len(cases))
 for _,c:=range cases{
  a,h:=c.A,c.H
  if c.Face<0{a[0],a[2]=-a[2],-a[0]}else{h[0],h[2]=-h[2],-h[0]}
  h[0]+=c.Gap*c.Face;h[2]+=c.Gap*c.Face
  hit,x,y:=RectIntersectAABB(NormalizeRect(a),NormalizeRect(h))
  results=append(results,Result{hit,math.Float32bits(x),math.Float32bits(y)})
 }
 if e:=json.NewEncoder(os.Stdout).Encode(results);e!=nil{panic(e)}
}
'''
    with tempfile.TemporaryDirectory() as directory:
        gofile=Path(directory)/"probe.go";gofile.write_text(program)
        proc=subprocess.run([str(go.resolve()),"run",str(gofile)],input=json.dumps(queries).encode(),
            capture_output=True,check=True,env={**os.environ,"GOTOOLCHAIN":"local","GO111MODULE":"off"})
    answers=json.loads(proc.stdout); require(len(answers)==len(queries),"all native results")
    for route in routes:
        first=None
        for k in range(route.pop("begin"),route.pop("end")):
            a=answers[k]
            if a["Hit"]:first={**queries[k]["meta"],"x":a["X"],"y":a["Y"]};break
        route["contact"]=first
        if first is not None:route["pushRejected"]=False
    out.write_text(json.dumps(routes,separators=(",",":")))
    print("native rectangle queries",len(queries),"routes",len(routes),"contacts",sum(r["contact"]!=None for r in routes),
          "push rejects",sum(r["pushRejected"] for r in routes))
if __name__=="__main__":
    p=argparse.ArgumentParser()
    for k in ("normal","geometry","engine","go","out"):p.add_argument("--"+k,type=Path,required=True)
    a=p.parse_args();build(a.normal,a.geometry,a.engine,a.go,a.out)
