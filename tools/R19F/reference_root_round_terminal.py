"""Prove same-tick native ChangeState from an already selected root prelude to own neutral.
Reuses the fixed-source host probe stubs; prelude, target and probe markers are original.
Source state body is a harness; the ChangeState controller and dispatch are unmodified.
"""
import argparse,subprocess
from pathlib import Path
from tempfile import TemporaryDirectory
from reference_root_round_host import fixed,lines,STUBS

def run(folder,go):
 s=fixed(folder/'system.go','3d1adce48d8ad64babb590fe865af41966612029')
 c=fixed(folder/'char.go','82c17cfd35a9a404979b97f0aa708b10a441e837')
 b=fixed(folder/'bytecode.go','f8e6981c11a59f191220192473ba185c3e5bb9f1')
 stub=STUBS.replace('"reflect"', '"reflect"').replace('/* valid-target-state-timing */',lines(c,6824,6826)).replace('/* state-selection */',lines(c,6925,6925))
 old='func(s *State)run(c *Char)bool{c.note(fmt.Sprintf("run(%d)",s.no));return false}'
 new='''func(s *State)run(c *Char)bool{c.note(fmt.Sprintf("run(%d)",s.no))
 if s.no==-2 && scenario==3 {(ctrlSet{{ctrlSet_value,1}}).Run(c,nil)}
 if s.no==-1 && scenario>0 && (scenario==2 || c.ctrl) {return (changeState{{changeState_value,2},{changeState_ctrl,1}}).Run(c,nil)}
 if s.no==5900 {c.cnsvar[37]++;return (changeState{{changeState_value,0},{changeState_ctrl,1}}).Run(c,nil)}
 if s.no==0 {c.note(fmt.Sprintf("target(time=%d,carry=%d,ctrl=%v)",c.ss.time,c.cnsvar[37],c.ctrl))}; return false}'''
 assert stub.count(old)==1;stub=stub.replace(old,new)
 bc='''var scenario int
type BytecodeExp int32;type instruction struct{key byte;n BytecodeExp};type StateControllerBase []instruction
func(r StateControllerBase)run(c *Char,g func(byte,[]BytecodeExp)bool){for _,x:=range r{if !g(x.key,[]BytecodeExp{x.n}){return}}}
func(x BytecodeExp)evalI(*Char)int32{return int32(x)};func(x BytecodeExp)evalSLower(*Char)string{return ""};func(x BytecodeExp)evalB(*Char)bool{return x!=0}
func getRedirectedChar(c *Char,r StateControllerBase,k byte,_ string)*Char{return c}
'''
 main='''func main(){sys=System{chars:make([][]*Char,2),cgi:make([]Info,2),reloadPreserveVars:make([]bool,2),charVarsBackup:map[int]CharVarBackup{},explods:make([][]*Explod,2)}
 for p:=0;p<2;p++{c:=makeRoot(p,int32(40-20*p));sys.chars[p]=[]*Char{c};sys.cgi[p].states[0]=&State{p,0};sys.cgi[p].data=Data{9,30};c.cnsvar[37]=int32(86+p)}
 sys.resetRootPortion();for p:=0;p<2;p++{c:=sys.chars[p][0];ck(c.ss.no==5900&&!c.ctrl&&c.ss.time==0&&c.cnsvar[37]==int32(86+p),"reset is not execution")}
 trace=nil;cl:=CharList{[]*Char{sys.chars[0][0],sys.chars[1][0]}};cl.action()
 for p:=0;p<2;p++{var mine []string;for _,v:=range trace{prefix:=fmt.Sprint(p,":");if len(v)>len(prefix)&&v[:len(prefix)]==prefix{mine=append(mine,v[len(prefix):])}}
 want:=[]string{"prepare-tick","run(-4)","run(-3)","run(-2)","run(-1)","init(5900)","run(5900)",fmt.Sprintf("select(%d,0)",p),"init(0)","run(0)",fmt.Sprintf("target(time=0,carry=%d,ctrl=true)",87+p)}
 ck(reflect.DeepEqual(mine,want),fmt.Sprint(mine));ck(sys.chars[p][0].ss.no==0&&sys.chars[p][0].ss.time==0 && sys.chars[p][0].ctrl,"state within same prefix")}
 ck(slices.Index(trace,"1:run(0)")<slices.Index(trace,"0:run(5900)"),"seat stalling")
 trace=nil;cl.action();for p:=0;p<2;p++{ck(mark(fmt.Sprintf("%d:run(5900)",p))<0&&sys.chars[p][0].cnsvar[37]==int32(87+p),"replayed initialization")}
 // Independent real -1 route: guard required, no guard, -2 CtrlSet followed by guard.
 for n:=1;n<=3;n++{scenario=n;for p:=0;p<2;p++{c:=sys.chars[p][0];sys.cgi[p].states[2]=&State{p,2};c.minus=3}
  sys.resetRootPortion();trace=nil;cl.action();for p:=0;p<2;p++{c:=sys.chars[p][0];if n==1{ck(c.ss.no==0&&mark(fmt.Sprintf("%d:run(5900)",p))>0,"ctrl checked before guarded -1 unexpectedly passed")}else{
    ck(c.ss.no==2&&mark(fmt.Sprintf("%d:run(2)",p))>0&&mark(fmt.Sprintf("%d:run(5900)",p))<0,"ungated or -2-enabled command did not preempt")}}}
 fmt.Printf("Guarded -1 stays closed before 5900; an ungated -1 or -2 CtrlSet opening the gate really preempts 5900. 2 owned actors: host selects 5900 without dispatch; on first eligible positive tick ChangeState executes own 0/Time0/ctrl1 immediately after prelude; no second init. %d checks.\\n",checks)}'''
 parts=[stub,bc,lines(b,5705,5742),lines(b,6274,6295),lines(s,7002,7051),lines(c,8444,8496),lines(c,6958,6979),lines(c,6981,7014),lines(c,7076,7084),lines(c,13949,14027),'func(s *System)resetRootPortion(){\n',lines(s,2529,2575),'}\n',lines(c,12434,12470),'}\n',main]
 with TemporaryDirectory() as tmp:
  f=Path(tmp)/'m.go';f.write_text(''.join(parts));subprocess.run([go,'run',str(f)],check=True)
if __name__=='__main__':
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True);p.add_argument('--go',default='go');a=p.parse_args();run(a.source,a.go)
