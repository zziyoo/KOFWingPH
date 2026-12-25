#!/usr/bin/env python3
"""Pinned native state dispatch on an authored closed graph, not a full engine match.

Runs exact StateBlock/StateBytecode dispatch, ChangeState/SelfState controllers,
state initialization and transition pump. Host operands replace the expression VM;
graphics/sound/StateDef side effects are empty. State lookup uses the original
lookup fragment; unsupported scale/legacy persistence branches are not simulated.
"""
import argparse
import json
from pathlib import Path
import subprocess
import reference_f44_targets as target


def build(ref):
    # Also verifies all three pinned blobs before any source extraction.
    source = target.build(ref)
    source = source[:source.index(target.MAIN)]
    ch = (ref/'char.go').read_text(encoding='utf-8')
    bc = (ref/'bytecode.go').read_text(encoding='utf-8')

    def method(text, anchor):
        start=text.index(anchor)
        return text[start:text.index('\n}',start)+2]+'\n'

    source=source.replace('"os")','"os";"math")')
    source=source.replace('type StateState struct{','type StateState struct{sb *StateBytecode;ps []int32;prevMoveType,physics int32;')
    source=source.replace('type Info struct{','type Info struct{ikemenver [2]int;')
    source=source.replace('type Char struct{','type Char struct{hover []HitOverride;minus int;currentSctrlIndex,hitStateChangeIdx int32;vars [2]int32;')
    source=source.replace('type System struct{','type System struct{changeStateNest int;ignoreMostErrors bool;workingChar *Char;workingState *StateBytecode;bcVar []BytecodeValue;bcVarStack valueStack;bcStack []BytecodeValue;loopBreak,loopContinue bool;cgi [2]corpus;explods [2][]*Explod;')
    source=source.replace('func(c *Char)selfState(no,a,b,d int32,ffx string){c.requested=no;c.ss.no=no}', '')
    source=source.replace('func(c *Char)changeStateEx(no int32,pn int,a,b int32,ffx string){c.requested=no;c.ss.no=no}', '')
    snippets=''
    for anchor in ['type StateBlock struct {','func newStateBlock()', 'func (b *StateBlock) Run(',
                   'type StateBytecode struct {','func newStateBytecode(', 'func (sb *StateBytecode) init(',
                   'func (sb *StateBytecode) run(', 'func (va varAssign) Run(',
                   'func (scb StateControllerBase) run(', 'func (sc changeState) Run(', 'func (sc selfState) Run(']:
        snippets+=method(bc,anchor)
    for anchor in ['func (c *Char) stateChange2()', 'func (c *Char) changeStateEx(',
                   'func (c *Char) changeState(', 'func (c *Char) selfState(']:
        snippets+=method(ch,anchor)
    # Actual state-library selection, not a request-recording replacement.
    start=ch.index('\tvar ok bool\n',ch.index('func (c *Char) stateChange1('))
    lookup=ch[start:ch.index('\n\t// Size "ps"',start)]
    snippets+='func(c *Char)stateChange1(no int32,pn int)bool{\nc.ss.prevno=c.ss.no;c.ss.no=no;c.ss.time=0;\n'+lookup+'\nc.ss.ps=make([]int32,len(c.ss.sb.ctrlsps));c.stchtmp=true;return true\n}\n'
    start=ch.index('\tif c.hoverIdx >= 0 && c.hoverIdx < len(c.hover) && !c.hoverKeepState {')
    override=ch[start:ch.index('\n\tif !c.pause()',start)]
    snippets+='func selectedOverride(c *Char){\n'+override+'\n}\n'
    start=ch.index('\t\t\tif hitResult > 0 {',ch.index('// Force behavior to hit, unless ForceGuard is used'))
    force=ch[start:ch.index('\n\t\t}',start)]
    snippets+='func selectedHitResult(hitResult int32,forceguard bool)int32{ho:=struct{forceguard bool}{forceguard};\n'+force+'\nreturn hitResult\n}\n'

    return source+HOST+snippets+MAIN


HOST=r'''
type HitOverride struct{stateno int32;playerNo int}
type StateType=int32
type MoveType=int32
const(ST_U int32=0;ST_N int32=16;MT_U int32=9;SCF_ctrl=1;ASF_nofacep2=8;MaxLoop=64)
type StateController interface{Run(*Char,[]int32)bool}
type stateDef []StateController
func(s stateDef)Run(c *Char){for _,v:=range s{v.Run(c,nil)}}
type BytecodeExp []func(*Char)int32
func(e BytecodeExp)evalI(c *Char)int32{return e[0](c)}
func(e BytecodeExp)evalB(c *Char)bool{return e.evalI(c)!=0}
func(e BytecodeExp)evalSLower(c *Char)string{return ""}
func(e BytecodeExp)run(c *Char)BytecodeValue{return BytecodeValue{e.evalI(c)}}
type BytecodeValue struct{v int32}
func(v BytecodeValue)ToI()int32{return v.v}
func(v *BytecodeValue)SetI(n int32){v.v=n}
type valueStack struct{}
func(s valueStack)Alloc(n int)[]BytecodeValue{return make([]BytecodeValue,n)}
func(s valueStack)Clear(){}
type varAssign struct{vari uint8;be BytecodeExp}
type scParam struct{id byte;exp []BytecodeExp}
type StateControllerBase []scParam
type changeState StateControllerBase
type selfState changeState
const(changeState_value byte=iota;changeState_ctrl;changeState_anim;changeState_continue;changeState_readplayerid;changeState_redirectid)
type corpus struct{states map[int32]*StateBytecode;def string}
type Explod struct{ownerId int32;removeonchangestate bool}
func(e *Explod)flagForRemoval(){}
type Channel struct{stopOnChangeState bool}
func(c *Channel)Reset(){}
func(c *Char)getOwnChannels(n int)[]*Channel{return nil}
func(c *Char)hitPause()bool{return c.hitPauseTime>0}
func(c *Char)stWgi()*Info{return &c.info}
func(c *Char)scf(n int)bool{return false}
func(c *Char)autoTurn(){}
func(c *Char)changeAnim(a int32,p int,b int,ffx string){}
func(c *Char)setCtrl(b bool){}
func(c *Char)panic(s string){panic(s)}
func(s *System)roundState()int{return 2}
func(s *System)printBytecodeError(v string){panic(v)}
func LogMessage(f string,args ...any){}
func getRedirectedChar(c *Char,sc StateControllerBase,p byte,n string)*Char{return c}
func literal(v int32)BytecodeExp{return BytecodeExp{func(c *Char)int32{return v}}}
type writeMark int32
func(n writeMark)Run(c *Char,ps []int32)bool{c.vars[0]+=int32(n);return false}
type trace struct{Seat,Helper int;Guard,Air,Exit bool;States,Times,Moves,Marks []int32;Targets []int}
'''

MAIN=r'''
func graph(pn int,exit bool){
 m:=map[int32]*StateBytecode{}
 for _,id:=range []int32{80,81,5000,5020,150,154}{
  sb:=newStateBytecode(pn);m[id]=sb;sb.moveType=MT_I;sb.physics=ST_N
  if id==5020||id==154{sb.stateType=ST_A}
  if id>=150{sb.moveType=MT_H;sb.ctrlsps=[]int32{0,0}
   set:=newStateBlock();set.persistentIndex=0;set.persistent=math.MaxInt32;set.ctrls=[]StateController{writeMark(id)}
   sb.block.ctrls=[]StateController{set}
   if exit{jump:=newStateBlock();jump.persistentIndex=1;jump.trigger=BytecodeExp{func(c *Char)int32{if c.ghv.hittime<=0&&c.ss.time>=10{return 1};return 0}}
    jump.ctrls=[]StateController{selfState{{changeState_value,[]BytecodeExp{literal(81)}}}}
    sb.block.ctrls=append(sb.block.ctrls,jump)
   }
  }
  if id==81{sb.block.ctrls=[]StateController{writeMark(1)}}
 }
 sys.cgi[pn]=corpus{states:m}
}
func main(){var out []trace
 for seat:=0;seat<2;seat++{for _,helper:=range []int{0,2}{for _,guard:=range []bool{false,true}{for _,air:=range []bool{false,true}{for _,exit:=range []bool{false,true}{
  graph(seat,exit);c:=&Char{playerNo:seat,helperIndex:helper,hoverIdx:-1,life:80,gethit:true,hitStateChangeIdx:-1}
  c.info.ikemenver=[2]int{1,0};c.ss.stateType=ST_S;if air{c.ss.stateType=ST_A};c.ss.no=80;c.ss.sb=sys.cgi[seat].states[80]
  c.ghv.guarded=guard;c.ghv.hittime=8;c.ghv.hitshaketime=2;enterGetHit(c);c.gethit=false
  want:=int32(5000);if air{want=5020};if guard{want=150;if air{want=154}}
  if c.ss.no!=want||c.ss.sb.playerNo!=seat||c.ss.moveType!=MT_H||c.vars[0]!=want{panic("entry did not execute receiver corpus")}
  tr:=trace{Seat:seat,Helper:helper,Guard:guard,Air:air,Exit:exit}
  for tick:=0;tick<22;tick++{
   // Host drives action admission. Native blocks independently enforce hitpause too.
   if tick<2{c.hitPauseTime=1}else{c.hitPauseTime=0}
   prev:=c.vars[0];c.ss.sb.run(c)
   if tick<2&&c.vars[0]!=prev{panic("hitpause executed state body")}
   if c.stchtmp&&!c.hitPause(){c.stateChange2();c.ss.sb.run(c)}
   if tick>=2{if c.ghv.hitshaketime>0{c.ghv.hitshaketime--};recoveryTimerFragment(c);c.ss.time++}
   tr.States=append(tr.States,c.ss.no);tr.Times=append(tr.Times,c.ss.time);tr.Moves=append(tr.Moves,c.ss.moveType);tr.Marks=append(tr.Marks,c.vars[0])
  }
  if exit{if c.ss.no!=81||c.ss.moveType!=MT_I||c.vars[0]<=want{panic("controller exit did not run")}}else{if c.ghv.hittime>0||c.ss.no!=want||c.ss.moveType!=MT_H{panic("timer invented recovery")}}
  out=append(out,tr)
 }}}}}
 for seat:=0;seat<2;seat++{for _,keep:=range []bool{false,true}{
  graph(seat,true);a:=&Char{id:10,hoverIdx:-1};c:=&Char{id:20,playerNo:seat,helperIndex:2,hoverIdx:-1,life:80,gethit:true,hitStateChangeIdx:-1,minus:3}
  c.info.data.airjuggle=15;c.info.ikemenver=[2]int{1,0};c.ss.stateType=ST_S;c.ss.no=80;c.ss.sb=sys.cgi[seat].states[80]
  c.ghv.hittime=8;c.ghv.hitshaketime=2;c.ghv.keepstate=keep
  if !keep{if selectedHitResult(2,false)!=1||selectedHitResult(1,true)!=2{panic("selected override force result")};c.hoverIdx=0;c.hover=[]HitOverride{{5000,seat}}}
  sys.players=map[int32]*Char{a.id:a,c.id:c};acquire(a,c,HitDef{},false);enterGetHit(c);selectedOverride(c);c.gethit=false
  if keep{if c.ss.no!=80||c.ss.moveType!=MT_I||len(a.targets)!=1{panic("KeepState classification")}}else{if c.ss.no!=5000||c.ss.moveType!=MT_H||len(a.targets)!=0{panic("selected override classification")}}
  tr:=trace{Seat:seat,Helper:2,Exit:true}
  tr.States=append(tr.States,c.ss.no);tr.Times=append(tr.Times,c.ss.time);tr.Moves=append(tr.Moves,c.ss.moveType);tr.Marks=append(tr.Marks,c.vars[0]);tr.Targets=append(tr.Targets,len(a.targets))
  c.minus=0
  for tick:=0;tick<3;tick++{c.stateChange2();c.ss.sb.run(c);updateRelease(c);c.ss.time++
   tr.States=append(tr.States,c.ss.no);tr.Times=append(tr.Times,c.ss.time);tr.Moves=append(tr.Moves,c.ss.moveType);tr.Marks=append(tr.Marks,c.vars[0]);tr.Targets=append(tr.Targets,len(a.targets))
  }
  if len(a.targets)!=0||len(c.ghv.targetedBy)!=0{panic("special relationship retained incorrectly")}
  if !keep&&c.vars[0]!=5000{panic("selected override did not execute real H graph")};out=append(out,tr)
 }}
 for seat:=0;seat<2;seat++{for _,dead:=range []bool{false,true}{
  graph(seat,true);a:=&Char{id:10,hoverIdx:-1};c:=&Char{id:20,playerNo:seat,helperIndex:2,hoverIdx:-1,life:80,hitStateChangeIdx:-1}
  c.info.data.airjuggle=15;c.info.ikemenver=[2]int{1,0};c.ss.stateType=ST_S;c.ss.no=80;c.ss.sb=sys.cgi[seat].states[80]
  final:=newStateBytecode(seat);final.moveType=MT_H;sys.cgi[seat].states[82]=final;sys.cgi[seat].states[5150]=final
  sys.cgi[seat].states[81].block.ctrls=[]StateController{changeState{{changeState_value,[]BytecodeExp{literal(82)}}}}
  sys.players=map[int32]*Char{a.id:a,c.id:c};acquire(a,c,HitDef{},false);c.changeStateEx(5000,seat,-1,0,"")
  tr:=trace{Seat:seat,Helper:2,Exit:dead};tr.States=append(tr.States,c.ss.no);tr.Moves=append(tr.Moves,c.ss.moveType);tr.Targets=append(tr.Targets,len(a.targets))
  if dead{c.changeStateEx(5150,seat,-1,0,"")}else{c.ss.time=10;c.ss.sb.run(c)}
  updateRelease(c);want:=int32(82);count:=1;if dead{want=5150;count=0}
  if c.ss.no!=want||c.ss.moveType!=MT_H||len(a.targets)!=count{panic("transient/final-state release")}
  tr.States=append(tr.States,c.ss.no);tr.Moves=append(tr.Moves,c.ss.moveType);tr.Targets=append(tr.Targets,len(a.targets));out=append(out,tr)
 }}
 json.NewEncoder(os.Stdout).Encode(out)
}
'''

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('reference',type=Path);p.add_argument('--go',required=True);p.add_argument('--out',required=True,type=Path);a=p.parse_args()
    code=build(a.reference);go_file=a.out.with_suffix('.go');go_file.parent.mkdir(parents=True,exist_ok=True);go_file.write_text(code,encoding='utf-8')
    result=subprocess.run([a.go,'run',str(go_file)],capture_output=True,text=True)
    if result.returncode: raise RuntimeError(result.stderr)
    rows=json.loads(result.stdout);a.out.write_text(json.dumps({'pin':target.PIN,'graphs':len(rows),'nativeMatchCount':0,'frames':sum(len(r['States']) for r in rows),'observations':rows},indent=2),encoding='utf-8')
    frames=sum(len(r['States']) for r in rows)
    print(f'{len(rows)} native-dispatch authored graphs; {frames} observed frames; full matches 0')
