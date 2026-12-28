"""Run the actual pinned native rectangle function for the private source geometry."""
import argparse,json,os,subprocess,tempfile
from pathlib import Path
from hashlib import sha256
from geometry import COMMON,require
def extract(src,name):
    start=src.index('func '+name)
    a=src.index('{',start);nest=1;i=a+1
    while nest:
        if src[i]=='{':nest+=1
        elif src[i]=='}':nest-=1
        i+=1
    return src[start:i]
def run(geometry,engine,go,out):
    d=json.loads(geometry.read_bytes())
    require(sha256(geometry.read_bytes()).hexdigest()=='569f739191413d1ea28bbfb3b383102fce2988bd42e307c9b5cd84344ca025b1','exact geometry')
    src=(engine/'src/common.go').read_bytes();require(sha256(src).hexdigest()==COMMON,'exact native math')
    cases=[]
    for row in d['states']:
        for elem,boxes in enumerate(row['boxes'],1):
            for ai,a in enumerate(boxes):
                for hi,h in enumerate(d['hurt']):
                    lower=a[0]+h[0];upper=a[2]+h[2]
                    gaps={34,70,90,115,159,200,lower-.25,lower,lower+.25,upper-.25,upper,upper+.25,(lower+upper)/2}
                    for face in (-1,1):
                        for gap in sorted(gaps):
                            cases.append(dict(state=row['state'],element=elem,attack=ai,hurt=hi,face=face,gap=gap,A=a,H=h))
    funcs='\n\n'.join(extract(src.decode(),name) for name in ('Min[','Max[','Abs[','NormalizeRect[','RectIntersectAABB('))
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
    with tempfile.TemporaryDirectory() as td:
        file=Path(td)/'probe.go';file.write_text(program)
        result=subprocess.run([str(go.resolve()),'run',str(file)],input=json.dumps(cases).encode(),capture_output=True,
                              check=True,env={**os.environ,'GOTOOLCHAIN':'local','GO111MODULE':'off'})
    results=json.loads(result.stdout);require(len(results)==len(cases),'native result count')
    hits=sum(r['Hit'] for r in results)
    point=[(c,r) for c,r in zip(cases,results) if c['state']==215 and 7<=c['element']<=11 and c['hurt']==1]
    for c,r in point:
        if c['gap'] in (147,159,175):require(r['Hit'],'actual point boundary/interior')
        if c['gap'] in (146.75,175.25):require(not r['Hit'],'actual point outside')
    out.write_text(json.dumps(dict(cases=cases,results=results),separators=(',',':')))
    print('native AABB cases',len(cases),'hits',hits,'point samples',len(point))
if __name__=='__main__':
    p=argparse.ArgumentParser()
    for k in ('geometry','engine','go','out'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();run(a.geometry,a.engine,a.go,a.out)
