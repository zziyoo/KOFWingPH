"""Public pinned native relative dollar-cardinal single-step command probe.
Input is post-device logical U/D/B/F, not a claim about SOCD or facing host.
"""
from __future__ import annotations
import argparse, json, os, subprocess, tempfile
from pathlib import Path
from reference_helper_button_commands import build, PIN, BLOB

HARNESS=r'''
// Logical relative U/D/B/F and physical normalized attack bits; no host projection.
type Def struct {ID string `json:"id"`;Dir int `json:"dir"`;Hold bool `json:"hold"`;Press int `json:"press"`;Buffer int32 `json:"buffer"`;HP bool `json:"hitpause"`;Pause bool `json:"pauseend"`}
type Sample struct{Dir int `json:"dirs"`;Held int `json:"held"`;HP bool `json:"hp"`;Pause bool `json:"pause"`;Extra int32 `json:"extra"`;Ages uint16 `json:"directionAges"`;Timers []int32 `json:"timers"`;Active []bool `json:"active"`}
type Result struct{Reference string `json:"reference"`;Blob string `json:"blob"`;Grade string `json:"evidenceGrade"`;Definitions []Def `json:"definitions"`;Samples []Sample `json:"samples"`}
func main(){
 defs:=[]Def{{"up",1,false,0,1,true,true},{"down",2,false,0,3,true,true},{"back",4,false,0,1,false,true},{"forward",8,false,0,1,true,true},{"held-up",1,true,0,1,true,true},{"held-down",2,true,0,1,true,true},{"held-back",4,true,0,2,true,false},{"held-forward",8,true,0,1,true,true},{"choose",8,false,0,2,true,true},{"choose",0,false,1,3,true,true}}
 cl:=NewCommandList(NewInputBuffer());keys:=[]CommandKey{CK_U,CK_D,CK_B,CK_F}
 for _,d:=range defs{
  c:=newCommand();c.name=d.ID;c.maxtime=1;c.maxsteptime=1;c.maxbuftime=d.Buffer;c.buffer_hitpause=d.HP;c.buffer_pauseend=d.Pause;c.buffer_shared=true
  step:=CommandStep{}
  for i,key:=range keys{if d.Dir&(1<<i)!=0{step.keys=append(step.keys,CommandStepKey{key:key,dollar:true,slash:d.Hold})}}
  if d.Press==1{step.keys=append(step.keys,CommandStepKey{key:CK_x})}
  c.steps=[]CommandStep{step};c.completed=[]bool{false};c.stepTimers=[]int32{0};c.loopOrder=[]int{0};cl.Add(*c)
 }
 cl.BufReset();out:=Result{Reference:"5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0",Blob:"68f7f0bed4d277ee790f0c017d225ee7e3309f39",Grade:"native-function-measured",Definitions:defs}
 age:=func(n int32)uint16{if n==0{return 0};if n==1{return 1};if n>1{return 2};if n==-1{return 3};return 4}
 run:=func(dir,held int,hp,pause bool,extra int32){
  u,d,b,f:=dir&1!=0,dir&2!=0,dir&4!=0,dir&8!=0
  cl.Buffer.updateInputTime(u,d,b,f,b,f,held&2!=0,held&8!=0,false,held&1!=0,held&4!=0,false,false,false,false,false)
  cl.Step(false,true,hp,pause,extra)
  s:=Sample{Dir:dir,Held:held,HP:hp,Pause:pause,Extra:extra,Ages:age(cl.Buffer.Ub)|age(cl.Buffer.Db)<<4|age(cl.Buffer.Bb)<<8|age(cl.Buffer.Fb)<<12}
  indices:=map[string]int{};for _,d:=range defs{i:=indices[d.ID];indices[d.ID]++;s.Timers=append(s.Timers,cl.Get(d.ID)[i].curbuftime);s.Active=append(s.Active,cl.GetState(d.ID))}
  out.Samples=append(out.Samples,s)
 }
 for _,d:=range []int{0,8,8,12,12,8,9,9,8,4,4,0,1,3,3,2,0,6,6,4,0,15,15,0}{run(d,0,false,false,0)}
 for i:=0;i<112;i++{dir:=((i*7)^(i>>1))&15;held:=((i*3)^(i>>2))&15;hp:=i%7==1||i%7==2;pause:=i%11==3||i%11==4;var extra int32;if hp||pause{extra=1};if hp&&i%2==0{extra++};run(dir,held,hp,pause,extra)}
 enc:=json.NewEncoder(os.Stdout);enc.SetIndent("","  ");if err:=enc.Encode(out);err!=nil{panic(err)}
}
'''

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--source',required=True,type=Path);p.add_argument('--go',default='go');p.add_argument('--out',required=True,type=Path);a=p.parse_args()
    src=a.source/'input.go' if a.source.is_dir() else a.source
    # Shared extraction verifies the exact pinned blob and extracts unmodified native bodies.
    prefix, sep, _=build(src).partition('// Masks are normalized physical buttons:')
    if not sep: raise ValueError('native harness boundary changed')
    with tempfile.TemporaryDirectory(prefix='native-dollar-') as tmp:
        probe=Path(tmp)/'main.go';probe.write_text(prefix+HARNESS,encoding='utf-8')
        env={**os.environ,'GO111MODULE':'off','GOPROXY':'off','GOTOOLCHAIN':'local'}
        data=subprocess.check_output([a.go,'run',str(probe)],env=env,timeout=90)
    receipt=json.loads(data)
    assert receipt['reference']==PIN and receipt['blob']==BLOB and len(receipt['samples'])==136
    a.out.write_bytes(data)

if __name__=='__main__':main()
