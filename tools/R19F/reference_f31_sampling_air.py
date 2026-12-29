#!/usr/bin/env python3
"""Execute pinned command parsing/update and positive AIR clocks over stubbed host I/O."""
import argparse
import importlib.util
from pathlib import Path
import subprocess
import tempfile

HOST = r'''
const (SCF_disabled = 1<<iota;SCF_ctrl)
const (FT_NotYet = iota;FT_KO;FT_TO;FT_DKO)
type CharList struct{}
type FixtureSS struct{no int32;sb struct{playerNo int}}
func(c *Char)scf(flag uint32)bool{return c.sysflags&flag!=0}
func(c *Char)autoTurn(){}
func(c *Char)updateFBFlip(){}
func(c *Char)animTime()int32{if c.anim!=nil{return c.anim.AnimTime()};return 0}
func(c *Char)gi() Info{return c.info}
func(v BytecodeValue)ToF() float32{return float32(v)}
func BytecodeInt(v int32)BytecodeValue{return BytecodeValue(v)}
func BytecodeUndefined()BytecodeValue{return BytecodeValue(math.MinInt32)}
func Error(s string)error{return fmt.Errorf("%s",s)}
func RandF32(float32,float32)float32{panic("not testing AI command generation")}
func(l *CommandList)InputUpdate(c *Char,controller int)bool{
    // Replace only OS/replay/network acquisition with controlled final button levels.
    // Native char InputUpdate likewise returns false for nil Buffer and true after updateInputTime.
    if l.Buffer==nil || !c.hasHardwareSample{return false}
    k:=c.keys
    c.readCount++
    l.Buffer.updateInputTime(false,false,false,false,false,false,k[1],k[3],false,k[0],k[2],false,false,false,false,false)
    return true
}
func makeNamedRoot(player int) *Char {
    l:=&CommandList{Buffer:NewInputBuffer(),Names:map[string]int{}}
    for _,name:=range []string{"x","a","y","b"} {
        for _, form:=range []struct{n,p string}{{"held-","/$"},{"edge-",""}} {
            c:=newCommand();c.name=form.n+name;c.maxtime=1;c.maxbuftime=1
            if err:=c.ReadCommandSymbols(form.p+name,NewCommandKeyRemap());err!=nil{panic(err)}
            l.Add(*c)
        }
    }
    return &Char{playerNo:player,teamside:player,controller:player,hasHardwareSample:true,
        keyctrl:[3]bool{true},cmd:[]*CommandList{l},hitStateChangeIdx:-1}
}

func f31() {
    start:=n
    sys=&System{curRoundTime:90,winTeam:0,finishType:FT_KO}
    sys.fightScreen.round.over_waittime=5
    r0,r1:=makeNamedRoot(0),makeNamedRoot(1)
    // Native root indexes its own CMD by player number; both entries point to its own local list here.
    r1.cmd=append(r1.cmd,r1.cmd[0])
    list:=&CharList{};sys.chars[0]=[]*Char{r0};sys.chars[1]=[]*Char{r1}
    names:=[]string{"x","a","y","b"}
    keys:=[]CommandKey{CK_x,CK_a,CK_y,CK_b}
    for i,name:=range names {
        c:=r0.cmd[0].Get("held-"+name)[0];k:=c.steps[0].keys[0]
        ok("F31 native parser /$"+name+" is held, independent button, time1+buffer1",
           k.key==keys[i]&&k.slash&&!k.dollar&&!k.star&&!k.tilde&&c.maxtime==1&&c.maxbuftime==1)
    }
    for index,name:=range names {
        r0.keys=[4]bool{}
        list.commandUpdate()
        r0.keys[index]=true
        list.commandUpdate()
        isolated:=true
        for other,otherName:=range names {
            isolated=isolated&&(r0.commandByName("held-"+otherName)==(other==index))
        }
        ok("F31 independently high "+name+" only resolves its actual held and fresh plain command",
           isolated&&r0.commandByName("edge-"+name)&&!r1.commandByName("held-"+name))
    }
    r0.keys=[4]bool{true,false,false,false};list.commandUpdate();list.commandUpdate()
    old:=r0.cmd[0].Buffer.xb;consumed:=r0.readCount
    r0.hasHardwareSample=false;r0.keys=[4]bool{}
    list.commandUpdate()
    ok("F31 no sample does not step age or decrement actually buffered named hold",
       r0.cmd[0].Buffer.xb==old&&r0.readCount==consumed&&r0.commandByName("held-x")&&!r0.commandByName("edge-x"))
    r0.hasHardwareSample=true;r0.sysflags=SCF_disabled
    list.commandUpdate()
    ok("F31 native disabled-root skip does not step remaining command value or input age",
       r0.cmd[0].Buffer.xb==old&&r0.readCount==consumed&&r0.commandByName("held-x"))
    r0.sysflags=0;list.commandUpdate()
    ok("F31 sampled-neutral advances signed release and drops one-tick command",
       r0.cmd[0].Buffer.xb==-1&&!r0.commandByName("held-x"))
    r0.keys[0]=true;list.commandUpdate()
    ok("F31 press after sampled-neutral causes a new genuine edge",
       r0.cmd[0].Buffer.xb==1&&r0.commandByName("held-x")&&r0.commandByName("edge-x"))
    sys.intro=-6;sys.winposetime=0;r0.hasHardwareSample=false;list.commandUpdate()
    ok("F31 gate reset is inside successful sample, skipped-sample leaves previous values untouched",
       sys.roundState()==4&&r0.inputWait()&&r0.commandByName("edge-x")&&r0.cmd[0].Buffer.xb==1)
    r0.hasHardwareSample=true;list.commandUpdate()
    ok("F31 successful physical hold during closed referee gate is reset rather than recorded as release",
       r0.cmd[0].Buffer.xb==0&& !r0.commandByName("held-x")&&!r0.commandByName("edge-x")&&r0.winKO()&&!r0.winTime())
    sys.winposetime=-1;list.commandUpdate()
    ok("F31 first open KO sample sees held key as fresh plain edge; genuinely separate from entry tick",
       r0.cmd[0].Buffer.xb==1&&r0.commandByName("held-x")&&r0.commandByName("edge-x")&&!r1.win())
    list.commandUpdate()
    ok("F31 next sample refreshes hold but not plain edge",
       r0.cmd[0].Buffer.xb==2&&r0.commandByName("held-x")&&!r0.commandByName("edge-x"))
    r0.special=ASF_noinput;list.commandUpdate()
    ok("F31 AssertSpecial NoInput clears actual key and command despite ordinary gate open",
       !r0.inputWait()&&r0.cmd[0].Buffer.xb==0&&!r0.commandByName("held-x"))
    r0.special=0;list.commandUpdate();sys.pausetime=2;r0.pauseMovetime=0
    consumed=r0.readCount;r0.keys=[4]bool{}
    list.commandUpdate()
    ok("F31 ordinary global pause can still sample neutral while char action is not eligible",
       r0.readCount==consumed+1&&r0.cmd[0].Buffer.xb==-1&&!r0.commandByName("held-x"))
    sys.pausetime=0;sys.finishType=FT_TO;sys.curRoundTime=0;r0.keys[0]=true
    list.commandUpdate()
    ok("F31 genuine timeout victory with RoundState 4 still defaults to command closure",
       r0.winTime()&&!r0.winKO()&&sys.roundState()==4&&r0.inputWait()&&r0.cmd[0].Buffer.xb==0&&!r0.commandByName("held-x"))
    r0.special=ASF_postroundinput;list.commandUpdate()
    ok("F31 native PostRoundInput opens actual TimeOver input but does not change winner predicates",
       r0.winTime()&&!r0.inputWait()&&r0.commandByName("held-x")&&!r1.winTime())
    r0.special=0;sys.curRoundTime=30;sys.intro=-5;sys.winTeam=-1;sys.finishType=FT_DKO;sys.winposetime=1
    ok("F31 exact RoundState threshold is strict and double KO has no named winner",
       sys.roundState()==3&&!r0.win()&&!r1.win()&&r0.inputWait())
    sys.intro=-6
    ok("F31 RoundState 4 may precede victory pose and remains gated",
       sys.roundState()==4&&r0.inputWait()&&!r0.winKO()&&!r0.winTime())

    air:=&Animation{frames:[]AnimFrame{{Time:2},{Time:3},{Time:1}},totaltime:6,looptime:6}
    air.Reset();r0.anim=air
    ok("F31 fresh positive AIR starts with one-based first element exactly zero and later elements negative",
       r0.animElemTime(1)==0&&r0.animElemTime(2)==-2&&r0.animElemTime(3)==-5&&r0.animElemTime(0)==BytecodeUndefined())
    air.Action()
    ok("F31 animation step after source controllers advances clock; not-yet-entered element stays negative",
       air.curelem==0&&r0.animElemTime(1)==1&&r0.animElemTime(2)==-1)
    air.Action()
    ok("F31 second positive element becomes eligible at exact pre-action source tick2",
       air.curelem==1&&r0.animElemTime(2)==0&&r0.animElemTime(3)==-3)
    // No animation step when the authored fixture clock is paused. This is not a claim that the engine never samples during pause.
    pauseCheck:=r0.animElemTime(2)
    ok("F31 unadvanced animation remains at its same eligible event rather than wall-clock advancing",
       r0.animElemTime(2)==pauseCheck&&air.curtime==2)
    for i:=0;i<3;i++{air.Action()}
    ok("F31 final positive element is readable at tick5 including a duration-one element",
       air.curelem==2&&r0.animElemTime(3)==0)
    air.Action()
    ok("F31 ordinary finite AIR reaches loop end and wraps its frame; does not imply source ChangeState",
       air.loopend&&air.curelem==0&&r0.animElemTime(3)==1)
    air.Action()
    ok("F31 native default repeat can subsequently reach a previous event; don't present generic native AIR as authored clamp",
       air.loopcount==1&&air.curtime==1)
    fmt.Printf("%d/%d F31 pinned parser/sampler/referee predicate/AIR microcases; host acquisition and schedule controlled\n",n-start,n-start)
}
'''

def main(additional_cases=None,*,state_owner_version=False):
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("public_probe",type=Path)
    p.add_argument("pinned_checkout",type=Path)
    p.add_argument("--go",required=True)
    a=p.parse_args()
    spec=importlib.util.spec_from_file_location("fixed_f29",a.public_probe)
    template=importlib.util.module_from_spec(spec)
    spec.loader.exec_module(template)
    text=template.program(a.pinned_checkout)
    def take(file,first,last):
        s=subprocess.check_output(["git","-C",str(a.pinned_checkout),"show",f"{template.PIN}:src/{file}.go"],text=True)
        return "\n".join(s.splitlines()[first-1:last])+"\n"
    injection = {
        'import("fmt";"math")':'import("fmt";"math";"strings")',
        'type Info struct {ikemenver [2]int}':'type Info struct {ikemenver,mugenver [2]int; constants map[string]BytecodeValue}',
        'special uint32; cmd []*CommandList; keyctrl [3]bool;controller,helperIndex,cpucmd int':
            'special,sysflags uint32; cmd []*CommandList; keyctrl [3]bool;controller,helperIndex,playerNo,teamside int; cpucmd,superMovetime,pauseMovetime int32; keys [4]bool; readCount int; hasHardwareSample bool;ss FixtureSS;anim *Animation;info Info',
        'const (ASF_postroundinput uint32=1<<iota;ASF_noaicheat)':'const (ASF_postroundinput uint32=1<<iota;ASF_noaicheat;ASF_noinput)',
        'intro,winposetime,curRoundTime int32':'intro,winposetime,curRoundTime,supertime,pausetime,superendcmdbuftime,pauseendcmdbuftime int32;finishType,winTeam int;postMatchFlg bool;aiLevel [2]float32',
        'fightScreen struct{round struct{over_waittime int32}}':'fightScreen struct{round struct{over_waittime,ctrl_time int32}}',
        'newframe,loopend bool':'newframe,loopend bool;drawidx int32;spr *int',
        '    fmt.Printf("%d/%d pinned Go referee/branch microcases':'    f31()\n    fmt.Printf("%d/%d pinned Go referee/branch microcases',
    }
    if state_owner_version:
        injection['func(c *Char) stWgi() Info{return Info{ikemenver:[2]int{1,0}}}']='func(c *Char) stWgi() Info{if c.info.constants!=nil{return c.info};return Info{ikemenver:[2]int{1,0}}}'
    for old,new in injection.items():
        if text.count(old)!=1:
            raise ValueError(f"pinned original host marker did not match: {old}")
        text=text.replace(old,new)
    text += HOST+take("input",55,69)+take("input",419,425)+take("input",2023,2085)+take("input",2104,2465)+take("input",3031,3048)
    text += take("char",5588,5593)+take("char",5721,5727)+take("char",6612,6625)+take("char",13861,13947)
    text += take("anim",593,600)+take("system",1887,1902)
    if additional_cases:
        name,body=additional_cases
        assert text.count('    f31()\n')==1
        text=text.replace('    f31()\n','    f31()\n    '+name+'()\n')+body
    with tempfile.TemporaryDirectory(prefix="newkof-f31-ref-") as td:
        g=Path(td)/"probe.go"
        g.write_text(text,encoding="utf-8")
        subprocess.run([a.go,"run",str(g)],check=True)
if __name__=="__main__":
    main()
