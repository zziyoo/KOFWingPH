"""Run pinned native clsnOverlap with actual source-derived rectangles.
No native state/HitDef legality or clock is simulated here.
"""
import argparse,json,os,subprocess,tempfile,sys
from pathlib import Path
from reaction_geometry import PINS,digest,require
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q94'))
from native_aabb import extract

def build(product,engine,go,out):
    d=json.loads(product.read_bytes());require(digest(product.read_bytes())=='12b9da572e583e445e30f618dc7566d2e38cf682602682e99062d19d92f6a67f','exact product')
    for name,pin in PINS.items():require(digest((engine/name).read_bytes())==pin,'native '+name)
    c=(engine/'common.go').read_text();s=(engine/'system.go').read_text()
    funcs='\n\n'.join(extract(c,n) for n in ('Min[','Max[','Abs[','Sin(','Cos(','NormalizeRect[','RectRotate(','RectIntersect(','RectIntersectAABB(','RectIntersectSAT('))
    funcs+='\n'+extract(s,'(s *System) clsnOverlap(')
    program='''package main
import("encoding/json";"os";"math")
type System struct{}
type ClsnFinal struct{rect [4]float32;angle float32;pivot [2]float32}
'''+funcs+'''
type Case struct{ A,H [][4]float32; AF,HF float32; AX,AY,HX,HY float32 }
type Result struct{Hit bool;X,Y uint32}
func boxes(r [][4]float32) []ClsnFinal { b:=make([]ClsnFinal,0,len(r));for _,x:=range r{b=append(b,ClsnFinal{rect:NormalizeRect(x)})};return b }
func main(){var v []Case;if e:=json.NewDecoder(os.Stdin).Decode(&v);e!=nil{panic(e)};out:=make([]Result,0,len(v));sys:=System{};for _,c:=range v { hit,x,y:=sys.clsnOverlap(boxes(c.A),[2]float32{c.AX,c.AY},c.AF,boxes(c.H),[2]float32{c.HX,c.HY},c.HF);out=append(out,Result{hit,math.Float32bits(x),math.Float32bits(y)}) };if e:=json.NewEncoder(os.Stdout).Encode(out);e!=nil{panic(e)}}
'''
    queries=[];cases=[];point_controls=[];point_queries=[]
    def mirror(r,face):return r if face==1 else [-r[2],r[1],-r[0],r[3]]
    for a in d['attack']:
        for ae,A in enumerate(a['boxes'],1):
            for h in d['reaction']:
                for he,H in enumerate(h['boxes'],1):
                    for af,hf in ((1,-1),(-1,1),(1,1),(-1,-1)):
                        shifts={(90*af,0),(90*af,-40)}
                        if A and H:
                            aa=mirror(A[-1],af);hh=mirror(H[-1],hf)
                            x=aa[2]-hh[0];y=(aa[1]+aa[3]-hh[1]-hh[3])/2
                            shifts.update(((x,y),(x+.25,y),(x-.25,y),((aa[0]+aa[2]-hh[0]-hh[2])/2,y)))
                        elif he!=1 or h['action']!=0:continue
                        for dx,dy in sorted(shifts):
                            case=dict(attack=a['action'],ae=ae,action=h['action'],he=he,af=af,hf=hf,ax=32.25,ay=-7.5,hx=32.25+dx,hy=-7.5+dy)
                            cases.append(case);queries.append({**case,'A':A,'H':H})
                            if A and h['action']==5040 and he==1:
                                point_controls.append(len(cases)-1);point_queries.append({**case,'A':A,'H':H[:-1]})
    with tempfile.TemporaryDirectory() as td:
        p=Path(td)/'probe.go';p.write_text(program)
        result=subprocess.run([str(go.resolve()),'run',str(p)],input=json.dumps(queries+point_queries,separators=(',',':')).encode(),capture_output=True,check=False,env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'})
    require(result.returncode==0,result.stderr.decode())
    r=json.loads(result.stdout);require(len(r)==len(cases)+len(point_controls),'all native probes completed')
    controls=r[len(cases):];r=r[:len(cases)]
    exclusive=[i for i,c in zip(point_controls,controls) if r[i]['Hit'] and not c['Hit']]
    require(exclusive,'actual native hurt point must contribute an exclusive hit')
    out.write_text(json.dumps(dict(cases=cases,results=r,pointControls=len(point_controls),pointExclusive=exclusive),separators=(',',':')))
    print('native queries',len(cases),'hits',sum(x['Hit'] for x in r),'point controls',len(point_controls),'point-only hits',len(exclusive))
if __name__=='__main__':
    p=argparse.ArgumentParser()
    for k in ('product','engine','go','out'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();build(a.product,a.engine,a.go,a.out)
