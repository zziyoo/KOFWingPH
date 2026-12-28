"""Compare actual Core host snapshots to pinned native AIR display clock and overlap.
No full native fight runs here; all live observations originate in BattleSimulation.Step.
"""
import argparse,json,os,subprocess,sys,tempfile
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q113'))
from reaction_geometry import PINS,digest,require
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q94'))
from native_aabb import extract

def build(product,engine,go,live):
    raw=product.read_bytes();require(digest(raw)=='12b9da572e583e445e30f618dc7566d2e38cf682602682e99062d19d92f6a67f','exact source product')
    d=json.loads(raw);observed=json.loads(live.read_bytes())
    for name,pin in PINS.items():require(digest((engine/name).read_bytes())==pin,'native '+name)
    c=(engine/'common.go').read_text();s=(engine/'system.go').read_text();a=(engine/'anim.go').read_text()
    funcs='\n\n'.join(extract(c,n) for n in ('Min[','Max[','Abs[','Sin(','Cos(','NormalizeRect[','RectRotate(','RectIntersect(','RectIntersectAABB(','RectIntersectSAT('))
    funcs+='\n'+extract(s,'(s *System) clsnOverlap(')
    funcs+='\n'+'\n'.join(extract(a,n) for n in ('(a *Animation) curFrame()','(a *Animation) CurrentFrame()','(a *Animation) animSeek(','(a *Animation) Action()'))
    # The real UpdateSprite timing part is used; only the explicitly later
    # sprite/SFF/interpolation drawing part is omitted, not the timing logic.
    funcs+='\n'+extract(a,'(a *Animation) UpdateSprite()').split('// Change to a new sprite if necessary',1)[0]+'}\n'
    program='''package main
import("encoding/json";"os";"math")
type System struct{}
type ClsnFinal struct{rect [4]float32;angle float32;pivot [2]float32}
type AnimFrame struct{Time int32}
type Animation struct{ frames []AnimFrame; totaltime,curtime,looptime,prelooptime,curelem,curelemtime,loopstart,loopcount int32;loopend,newframe bool }
'''+funcs+'''
type Case struct{ A,H [][][4]float32; AT,HT []int32; AttackTick,ReceiverTick int; AF,HF float32; AX,HX uint32 }
type Result struct{AE,HE int;Hit bool;X,Y uint32}
func boxes(r [][4]float32) []ClsnFinal{b:=make([]ClsnFinal,0,len(r));for _,x:=range r{b=append(b,ClsnFinal{rect:NormalizeRect(x)})};return b}
func display(times []int32,tick int) int {
 var a Animation;for _,t:=range times{a.frames=append(a.frames,AnimFrame{Time:t});if t<0 {a.totaltime=-1}else if a.totaltime>=0{a.totaltime+=t}}
 a.looptime=a.totaltime;a.newframe=true
 if tick<1||(a.totaltime>0&&tick>int(a.totaltime)){panic("unproved finite display clock")}
 displayed:=0
 for i:=0;i<tick;i++ {f:=a.CurrentFrame();if f==nil{panic("missing native frame")};displayed=int(a.curelem);a.Action()}
 return displayed
}
func main(){var cases []Case;if e:=json.NewDecoder(os.Stdin).Decode(&cases);e!=nil{panic(e)};out:=make([]Result,0,len(cases));sys:=System{};for _,c:=range cases{
 ae,he:=display(c.AT,c.AttackTick),display(c.HT,c.ReceiverTick)
 hit,x,y:=sys.clsnOverlap(boxes(c.A[ae]),[2]float32{math.Float32frombits(c.AX),0},c.AF,boxes(c.H[he]),[2]float32{math.Float32frombits(c.HX),0},c.HF)
 out=append(out,Result{ae+1,he+1,hit,math.Float32bits(x),math.Float32bits(y)})}
 if e:=json.NewEncoder(os.Stdout).Encode(out);e!=nil{panic(e)}}
'''
    attack={x['action']:x for x in d['attack']};hurt={x['action']:x for x in d['reaction']};queries=[]
    for o in observed:
        aa=attack[o['AttackAction']];hh=hurt[o['ReceiverAction']]
        queries.append(dict(A=aa['boxes'],H=hh['boxes'],AT=aa['durations'],HT=hh['durations'],AttackTick=o['AttackTick'],ReceiverTick=o['ReceiverTick'],AF=o['AttackerFacing'],HF=o['ReceiverFacing'],AX=o['AttackerX'],HX=o['ReceiverX']))
    with tempfile.TemporaryDirectory() as td:
        p=Path(td)/'probe.go';p.write_text(program)
        proc=subprocess.run([str(go.resolve()),'run',str(p)],input=json.dumps(queries,separators=(',',':')).encode(),capture_output=True,env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'})
        require(proc.returncode==0,proc.stderr.decode())
    results=json.loads(proc.stdout);require(len(results)==len(observed),'native count')
    for o,r in zip(observed,results):
        require((o['AttackElement'],o['ReceiverElement'],o['Probe']['Hit'],o['Probe']['OverlapX'],o['Probe']['OverlapY'])==(r['AE'],r['HE'],r['Hit'],r['X'],r['Y']),f'actual native display/geometry difference: {o} vs {r}')
    print('actual host-to-native display and collision:',len(observed),'hits',sum(x['Hit'] for x in results),'receiver actions',sorted({o['ReceiverAction'] for o in observed}),'source elements',len({(o['ReceiverAction'],o['ReceiverElement']) for o in observed}))
if __name__=='__main__':
    p=argparse.ArgumentParser()
    for k in ('product','engine','go','live'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();build(a.product,a.engine,a.go,a.live)
