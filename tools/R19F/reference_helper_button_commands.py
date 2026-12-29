"""Fixed public native one-step button-buffer probe; no game/character data."""
from __future__ import annotations
import argparse,hashlib,json,os,subprocess,tempfile
from pathlib import Path

PIN='5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
BLOB='68f7f0bed4d277ee790f0c017d225ee7e3309f39'

def build(source, same_name_variants=False):
    raw=source.read_bytes()
    if hashlib.sha1(f'blob {len(raw)}\0'.encode()+raw).hexdigest()!=BLOB:
        raise ValueError('fixed reference input.go blob mismatch')
    text=raw.decode()
    def cut(a,b):
        start=text.index(a);end=text.index(b,start+len(a));return text[start:end]
    # Only these exact native types and bodies execute. Unsupported charge and greater paths panic.
    sections=[
        cut('type CommandStepKey struct {','type ShortcutScript struct {'),
        cut('type InputBuffer struct {','// Return charge time of a key'),
        cut('type CommandStep struct {','// Used to detect consecutive directions'),
        cut('type Command struct {','// This is used to first compile the commands'),
        cut('func (c *Command) Clear(bufreset bool) {','// Command List refers to'),
        cut('type CommandList struct {','// Compiles a command string'),
        cut('func (cl *CommandList) ClearName(name string) {','// Used when compiling commands'),
        cut('func (cl *CommandList) Add(c Command) {','// Used for command trigger'),
        cut('func (cl *CommandList) At(i int) []Command {','// Copy command lists'),
    ]
    stub=r'''package main
import ("encoding/json"; "os")
type InputReader struct{}
func NewInputReader()*InputReader{return &InputReader{}}
func (*InputReader) Reset(){}
func Max(x int32,args ...int32) int32{for _,a:=range args{if a>x{x=a}};return x}
func Min(x int32,args ...int32) int32{for _,a:=range args{if a<x{x=a}};return x}
func Abs(x int32)int32{if x<0{return -x};return x}
func (*InputBuffer) StateCharge(CommandStepKey)int32{panic("charge is outside this proof")}
func (*Command) GreaterCheckFail(int,*InputBuffer)bool{panic("multi-step greater is outside this proof")}
'''
    harness=r'''
// Masks are normalized physical buttons: A=x, B=a, C=y, D=b. No input assist,
// direction, charge, compatibility transformation, duplicate names, or AI.
type Def struct{ID string `json:"id"`;Press int `json:"press"`;Hold int `json:"hold"`;Release int `json:"release"`;Any bool `json:"any"`;Buffer int32 `json:"buffer"`;HP bool `json:"hitpause"`;Pause bool `json:"pauseend"`}
type Sample struct{Held int `json:"held"`;HP bool `json:"hp"`;Pause bool `json:"pause"`;Extra int32 `json:"extra"`;Timers []int32 `json:"timers"`;Active []bool `json:"active"`}
type Result struct{Reference string `json:"reference"`;Blob string `json:"blob"`;Grade string `json:"evidenceGrade"`;Definitions []Def `json:"definitions"`;Samples []Sample `json:"samples"`}
func main(){
 defs:=[]Def{{"press-a",1,0,0,false,3,true,true},{"hold-b",0,2,0,false,1,true,true},{"release-c",0,0,4,false,2,true,true},{"chord-ad",9,0,0,false,4,true,true},{"edge-hold",1,2,0,false,3,true,true},{"either",8,0,4,true,2,true,true},{"nohitpause",1,0,0,false,3,false,true},{"nopauseend",1,0,0,false,3,true,false},{"nobufferflags",8,0,0,false,3,false,false}}
 cl:=NewCommandList(NewInputBuffer());keys:=[]CommandKey{CK_x,CK_a,CK_y,CK_b}
 for _,d:=range defs{
  c:=newCommand();c.name=d.ID;c.maxtime=15;c.maxsteptime=15;c.maxbuftime=d.Buffer;c.buffer_hitpause=d.HP;c.buffer_pauseend=d.Pause;c.buffer_shared=true
  step:=CommandStep{orLogic:d.Any};for i,key:=range keys{mask:=1<<i;if d.Press&mask!=0{step.keys=append(step.keys,CommandStepKey{key:key})};if d.Hold&mask!=0{step.keys=append(step.keys,CommandStepKey{key:key,slash:true})};if d.Release&mask!=0{step.keys=append(step.keys,CommandStepKey{key:key,tilde:true})}}
  c.steps=[]CommandStep{step};c.completed=[]bool{false};c.stepTimers=[]int32{0};c.loopOrder=[]int{0};cl.Names[d.ID]=len(cl.Commands);cl.Commands=append(cl.Commands,[]Command{*c})
 }
 cl.BufReset();out:=Result{Reference:"5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0",Blob:"68f7f0bed4d277ee790f0c017d225ee7e3309f39",Grade:"native-function-measured",Definitions:defs}
 run:=func(held int,hp,pause bool,extra int32){
  cl.Buffer.updateInputTime(false,false,false,false,false,false,held&2!=0,held&8!=0,false,held&1!=0,held&4!=0,false,false,false,false,false)
  cl.Step(false,true,hp,pause,extra);s:=Sample{Held:held,HP:hp,Pause:pause,Extra:extra}
  for _,d:=range defs{s.Timers=append(s.Timers,cl.Get(d.ID)[0].curbuftime);s.Active=append(s.Active,cl.GetState(d.ID))};out.Samples=append(out.Samples,s)
 }
 for _,v:=range []int{0,1,1,0,2,3,3,2,0,9,9,15,0,4,4,0,8,0,0,0,0}{run(v,false,false,0)}
 for i:=0;i<96;i++{held:=((i*7)^(i>>1))&15;hp:=i%7==1||i%7==2;pause:=i%11==3||i%11==4;var extra int32;if hp||pause{extra=1};if hp&&i%2==0{extra++};run(held,hp,pause,extra)}
 enc:=json.NewEncoder(os.Stdout);enc.SetIndent("","  ");if err:=enc.Encode(out);err!=nil{panic(err)}
}
'''
    if same_name_variants:
        # Native Add groups by name, preserving variant order. Query every variant's
        # exact timer and the native union; the fixture is deliberately interleaved.
        old=harness[harness.index(' defs:='):harness.index(' cl:=')]
        harness=harness.replace(old, ' defs:=[]Def{{"edge",1,0,0,false,3,true,true},{"hold",0,2,0,false,1,true,true},{"edge",4,0,0,false,1,true,true},{"other",8,0,0,false,2,true,true},{"hold",0,8,0,false,2,true,true},{"edge",0,0,2,false,2,false,true},{"hold",1,0,0,false,4,true,false},{"edge",3,0,0,false,3,true,true}}\n')
        harness=harness.replace('cl.Names[d.ID]=len(cl.Commands);cl.Commands=append(cl.Commands,[]Command{*c})','cl.Add(*c)')
        harness=harness.replace('for _,d:=range defs{s.Timers=append(s.Timers,cl.Get(d.ID)[0].curbuftime);s.Active=append(s.Active,cl.GetState(d.ID))}',
            'indices:=map[string]int{};for _,d:=range defs{i:=indices[d.ID];indices[d.ID]++;s.Timers=append(s.Timers,cl.Get(d.ID)[i].curbuftime);s.Active=append(s.Active,cl.GetState(d.ID))}')
    return stub+'\n'.join(sections)+harness

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',required=True,type=Path);p.add_argument('--go',default='go');p.add_argument('--out',required=True,type=Path);p.add_argument('--same-name-variants',action='store_true');a=p.parse_args()
    source=a.source/'input.go' if a.source.is_dir() else a.source
    with tempfile.TemporaryDirectory(prefix='native-helper-buttons-') as tmp:
        probe=Path(tmp)/'main.go';probe.write_text(build(source,a.same_name_variants),encoding='utf-8')
        env={**os.environ,'GO111MODULE':'off','GOPROXY':'off','GOTOOLCHAIN':'local'}
        data=subprocess.check_output([a.go,'run',str(probe)],env=env,timeout=90)
    receipt=json.loads(data);assert receipt['reference']==PIN and receipt['blob']==BLOB and len(receipt['samples'])==117
    a.out.write_bytes(data)

if __name__=='__main__':main()
