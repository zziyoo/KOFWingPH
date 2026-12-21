#!/usr/bin/env python3
"""Execute fixed public input, RNG, AIR, and cleanup methods with authored host stubs."""
import argparse
from pathlib import Path
import subprocess
import tempfile

PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
BLOBS = {
    "common.go":"a741eab79603480e04b31b126971a21dcec71e7c",
    "compiler.go":"d83faf938e32869c1da03ee37be7405e14140a58",
    "input.go":"68f7f0bed4d277ee790f0c017d225ee7e3309f39",
    "char.go":"82c17cfd35a9a404979b97f0aa708b10a441e837",
    "system.go":"3d1adce48d8ad64babb590fe865af41966612029",
    "bytecode.go":"f8e6981c11a59f191220192473ba185c3e5bb9f1",
    "anim.go":"5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6",
}


def program(checked):
    def git(*args):
        return subprocess.check_output(["git","-C",str(checked),*args], text=True)
    texts = {}
    for name, blob in BLOBS.items():
        path = f"{PIN}:src/{name}"
        if git("rev-parse",path).strip()!=blob:
            raise ValueError(f"wrong reference blob for {name}")
        texts[name] = git("show",path).splitlines()
    return program_from_sources(texts)


def program_from_sources(texts):
    def take(name,a,b):
        return "\n".join(texts[name][a-1:b])+"\n"
    def src(name):
        return lambda a,b:take(name,a,b)
    inp,bc,ch,sys,cm,an=(src(i) for i in ("input.go","bytecode.go","char.go","system.go","common.go","anim.go"))
    return "\n".join([
        GO_MAIN,
        cm(25,45), cm(68,84),
        inp(16,53), inp(674,760), inp(2017,2021), inp(2088,2102), inp(2528,2724), inp(2981,3028), inp(3051,3075),
        "func (__ *InputBuffer) State(ck CommandStepKey) int32 {\n"+inp(1286,1321)+inp(1323,1376)+"return 0 }",
        ch(9546,9561), ch(5686,5712)+"}\n return false }",
        # Bytecode dispatch bodies used by the fixed compiler's emitted short jumps, IfElse, and Random.
        """func (be BytecodeExp) run(c *Char) BytecodeValue {
        sys.bcStack=Stack{}
        for i:=1;i<=len(be);i++ {
          opc:=be[i-1]
          switch opc {
          case FIXTURE_TRUE:sys.bcStack.PushI(1)
          case FIXTURE_FALSE:sys.bcStack.PushI(0)
        """+bc(2237,2248)+bc(2475,2485)+bc(2675,2676)+"""
          default: panic(opc)
          }
        }
        return sys.bcStack.Pop()
        }""",
        bc(5059,5095)+bc(5193,5210)+bc(5212,5216),
        an(615,632), an(699,701), an(915,960),
        sys(2367,2394), sys(2683,2692),
    ])


GO_MAIN=r'''
package main
import("fmt";"math")

type OpCode byte
const (
    OC_jz8 OpCode=1+iota
    OC_jnz8
    OC_jmp8
    OC_ifelse
    OC_pop
    OC_random
    FIXTURE_TRUE
    FIXTURE_FALSE
)
type BytecodeExp []OpCode
type BytecodeValue int32
func(v BytecodeValue)ToB()bool{return v!=0}
func(e BytecodeExp)evalB(c *Char)bool{return e.run(c).ToB()}
type Stack []BytecodeValue
func(s *Stack)PushI(v int32){*s=append(*s,BytecodeValue(v))}
func(s *Stack)Pop()BytecodeValue{v:=s.Top();*s=(*s)[:len(*s)-1];return *v}
func(s *Stack)Top()*BytecodeValue{return &(*s)[len(*s)-1]}
type Info struct {ikemenver [2]int}
type Char struct {
 special uint32; cmd []*CommandList; keyctrl [3]bool;controller,helperIndex,cpucmd int
 currentSctrlIndex,hitStateChangeIdx int32; hitpaused bool
 targets []int;preserve, destroyed bool
}
func(c *Char) asf(flag uint32)bool{return c.special&flag!=0}
func(c *Char) stWgi() Info{return Info{ikemenver:[2]int{1,0}}}
func(c *Char) hitPause()bool{return c.hitpaused}
func(c *Char) destroy(){c.destroyed=true}
const (ASF_postroundinput uint32=1<<iota;ASF_noaicheat)
type StateController interface{Run(*Char,[]int32)bool}
type FixtureOp func()bool
func(f FixtureOp)Run(*Char,[]int32)bool{return f()}
type StateBlock struct {
 persistent,persistentIndex int32;ignorehitpause,ctrlsIgnorehitpause bool
 trigger BytecodeExp; elseBlock *StateBlock; ctrls []StateController
}
type InputReader struct{}
func(*InputReader)Reset(){}
func NewInputReader()*InputReader{return &InputReader{}}
func(*InputBuffer) StateCharge(CommandStepKey)int32{panic("charge outside of fixture")}
func(*Command)GreaterCheckFail(int,*InputBuffer)bool{panic("strict-step outside fixture")}
type PalFX struct{}
func newPalFX()*PalFX{return &PalFX{}}
type noop struct{}
func (noop)clear(int){}
func (noop)SetSize(int){}
func PointerSliceReset(x []int)[]int{return nil}
type System struct {
 randseed int32; bcStack Stack
 intro,winposetime,curRoundTime int32
 fightScreen struct{round struct{over_waittime int32}}
 matchStoryboards noop;charSoundChannels [2]noop;chars [2][]*Char
 projs,explods,chartexts [2][]int;explodDrawOrder []int
 allPalFX,bgPalFX *PalFX; globalReset int
}
func(s *System) resetGblEffect(){s.globalReset++}
var sys *System
type AnimFrame struct{Time int32}
type Animation struct {
 frames []AnimFrame; curelem,curelemtime,totaltime,curtime,loopstart,looptime,loopcount int32
 newframe,loopend bool
}
func(*Animation)UpdateSprite(){}
func Btoi(v bool)int32{if v{return 1};return 0}
var n int
func ok(name string,v bool){if !v {panic(name)};n++;fmt.Println("PASS",name)}
func makeCommand(name string,k CommandKey,slash bool)Command {
    return Command{name:name,steps:[]CommandStep{{keys:[]CommandStepKey{{key:k,slash:slash,dollar:slash}}}},
       maxtime:1,maxbuftime:1,completed:[]bool{false},stepTimers:[]int32{0},loopOrder:[]int{0}}
}
func sample(ib *InputBuffer, a,x bool) {
   ib.updateInputTime(false,false,false,false,false,false,a,false,false,x,false,false,false,false,false,false)
}
func cmdtick(c *Char,l *CommandList, a,x bool) {
    sample(l.Buffer,a,x)
    // Fixed CharList.commandUpdate evaluates inputWait after successful sample then resets or steps.
    if c.inputWait(){l.BufReset()}else{l.Step(false,false,false,false,0)}
}
func main() {
    sys=&System{curRoundTime:90}
    sys.fightScreen.round.over_waittime=5
    cl:=&CommandList{Buffer:NewInputBuffer(),Names:map[string]int{"edge":0,"hold":1},
          Commands:[][]Command{{makeCommand("edge",CK_a,false)},{makeCommand("hold",CK_x,true)}}}
    c:=&Char{keyctrl:[3]bool{true},cmd:[]*CommandList{cl},hitStateChangeIdx:-1}
    cmdtick(c,cl,true,true)
    ok("first real held level also carries the plain button edge",c.command(0,0)&&c.command(0,1))
    cmdtick(c,cl,true,true)
    ok("continuous /$ button refreshes, plain edge expires",!c.command(0,0)&&c.command(0,1)&&cl.Buffer.xb==2)
    cmdtick(c,cl,false,false)
    ok("release ends time-1 hold immediately",!c.command(0,0)&&!c.command(0,1)&&cl.Buffer.xb==-1)
    sys.intro=-5;sys.winposetime=0
    cmdtick(c,cl,true,true)
    ok("win pose time 0 gate resets already sampled age and CMD",!c.command(0,0)&&!c.command(0,1)&&cl.Buffer.xb==0)
    sys.winposetime=-1
    cmdtick(c,cl,true,true)
    ok("first eligible held sample after reset may construct edge as well as hold",c.command(0,0)&&c.command(0,1)&&cl.Buffer.ab==1)
    cmdtick(c,cl,true,true)
    ok("next held sample differs again",!c.command(0,0)&&c.command(0,1))
    sys.curRoundTime=0
    cmdtick(c,cl,false,true)
    ok("time over input gate persists after winposetime zero",!c.command(0,1))
    c.special=ASF_postroundinput
    cmdtick(c,cl,false,true)
    ok("postroundinput makes held command available even at timeout",c.command(0,1))
    c.keyctrl[0]=false
    ok("no keyctrl denies stored command",!c.command(0,1))

    rand:=BytecodeExp{OC_random}
    Srand(1)
    ok("successive Random opcodes each advance one shared stream, 0 then 131",rand.run(c)==0&&rand.run(c)==131&&sys.randseed==282475249)
    Srand(1)
    eager:=BytecodeExp{FIXTURE_TRUE,OC_random,OC_random,OC_ifelse}
    ok("eager IfElse selects first dose after consuming both operand streams",eager.run(c)==0&&sys.randseed==282475249)
    eager[0]=FIXTURE_FALSE
    Srand(1)
    ok("false eager IfElse selects second consumed value",eager.run(c)==131&&sys.randseed==282475249)
    lazy:=BytecodeExp{FIXTURE_TRUE,OC_jz8,4,OC_pop,OC_random,OC_jmp8,2,OC_pop,OC_random}
    Srand(1)
    ok("true Cond takes one draw and bypasses unchosen arm",lazy.run(c)==0&&sys.randseed==16807)
    lazy[0]=FIXTURE_FALSE
    Srand(1)
    ok("false Cond takes different arm but exactly one draw",lazy.run(c)==0&&sys.randseed==16807)
    Srand(1)
    ok("false and / true or do not advance Random RHS",
       BytecodeExp{FIXTURE_FALSE,OC_jz8,2,OC_pop,OC_random}.run(c)==0 &&
       BytecodeExp{FIXTURE_TRUE,OC_jnz8,2,OC_pop,OC_random}.run(c)==1 && sys.randseed==1)
    slot,draws:=0,0
    write:=FixtureOp(func()bool{slot=int(rand.run(c));draws++;return false})
    stop:=FixtureOp(func()bool{return slot==131})
    after:=FixtureOp(func()bool{rand.run(c);draws++;return false})
    Srand(16807)
    b:=&StateBlock{persistentIndex:-1,ctrls:[]StateController{write,stop,after}}
    ok("ordered variable write visible to state transition and terminal cuts later draw", b.Run(c,nil)&&slot==131&&draws==1&&sys.randseed==282475249)
    Srand(1);c.hitpaused=true;draws=0
    b=&StateBlock{persistentIndex:-1,trigger:rand,ctrls:[]StateController{after}}
    b.Run(c,nil)
    ok("blocked hitpause controller does not evaluate its RNG trigger",draws==0&&sys.randseed==1)
    Srand(16807);b.ignorehitpause=true;b.ctrlsIgnorehitpause=true;b.persistentIndex=0;b.persistent=math.MaxInt32
    pt:=[]int32{0}
    b.Run(c,pt)
    ok("ignorehitpause with true trigger allows one visit and persistent=0 sentinel locks future",draws==1&&pt[0]==math.MaxInt32&&sys.randseed==1622650073)
    b.Run(c,pt)
    ok("locked persistent controller does not consume another draw",draws==1&&sys.randseed==1622650073)

    one:=&Animation{frames:[]AnimFrame{{Time:1}},totaltime:1,looptime:1}
    one.Action()
    ok("single positive AIR hits loopend at first action without losing frame",one.loopend&&one.curelem==0&&one.curFrame().Time==1)
    for i:=0;i<60;i++{one.Action()}
    ok("single positive AIR default loop returns same pose but advances loop count",one.curelem==0&&one.loopcount==60&&one.AnimTime()==0)
    forever:=&Animation{frames:[]AnimFrame{{Time:-1}},totaltime:-1}
    for i:=0;i<61;i++{forever.Action()}
    ok("negative terminal AIR holds without finite loopend",forever.curelem==0&&forever.loopcount==0&&!forever.loopend&&forever.AnimTime()==62)
    finite:=&Animation{frames:[]AnimFrame{{Time:2},{Time:3}},totaltime:5,looptime:5}
    for i:=0;i<5;i++{finite.Action()}
    ok("native finite multi-frame AIR loops, not automatically custom hold-last",finite.loopend&&finite.curelem==0)
    h,p:=&Char{},&Char{preserve:true}
    sys.chars[0]=[]*Char{c,h,p}
    for i:=0;i<30;i++{one.Action()}
    ok("AIR expiry is not a helper cleanup event",!h.destroyed&&!p.destroyed)
    sys.clearPlayerAssets(0,false)
    ok("ordinary next-round cleanup removes default nonpreserve only",h.destroyed&&!p.destroyed)
    h=&Char{};sys.chars[0]=[]*Char{c,h,p}
    sys.resetMatchData(false)
    ok("native final-match ordinary cleanup also kills nonpreserve and keeps preserve exception",h.destroyed&&!p.destroyed&&sys.globalReset==1)
    sys.resetMatchData(true)
    ok("forced cleanup removes preserve too",p.destroyed&&sys.globalReset==2)
    fmt.Printf("%d/%d pinned Go referee/branch microcases; controlled host inputs, no full match or renderer\n",n,n)
}
'''


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("reference", type=Path)
    p.add_argument("--go", default="go")
    a = p.parse_args()
    with tempfile.TemporaryDirectory(prefix="newkof-winner-reference-") as temp:
        file=Path(temp)/"reference.go"
        file.write_text(program(a.reference),encoding="utf-8")
        subprocess.run([a.go,"run",str(file)],check=True)


if __name__=="__main__":
    main()
