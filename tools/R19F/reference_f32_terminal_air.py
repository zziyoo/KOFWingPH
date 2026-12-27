#!/usr/bin/env python3
"""Exercise pinned native terminal AIR, winner predicates and ordered effects; host schedule is authored."""
import argparse
import importlib.util
from pathlib import Path
import subprocess
import tempfile

HOST = r'''
const (FT_NotYet = iota; FT_KO; FT_TO; FT_DKO)
type FixtureState struct {time int32}
func BytecodeInt(v int32)BytecodeValue{return BytecodeValue(v)}
func BytecodeUndefined()BytecodeValue{return BytecodeValue(math.MinInt32)}

func nativeAir(durations ...int32) *Animation {
    a:=&Animation{}
    for _,d:=range durations {a.frames=append(a.frames,AnimFrame{Time:d})}
    finishAuthoredNativeAIR(a,0)
    a.Reset()
    return a
}

func f32() {
    start:=n
    sys=&System{curRoundTime:27,winTeam:0,finishType:FT_KO}
    sys.fightScreen.round.over_waittime=5
    a:=nativeAir(2,3,-1)
    c:=&Char{anim:a,playerNo:0,teamside:0,hitStateChangeIdx:-1}
    foe:=&Char{playerNo:1,teamside:1,hitStateChangeIdx:-1}
    ok("F32 actual AIR finalizer stores terminal -1; minimum GetLength counts one visible terminal frame",
       a.totaltime==-1&&a.GetLength()==6&&a.looptime==0)
    ok("F32 initial winner State Time and AIR clock start separately; AnimTime for terminal sequence starts at 1",
       c.ss.time==0&&a.curtime==0&&a.AnimTime()==1&&c.animElemTime(1)==0&&c.animElemTime(3)==-5)
    for i:=0;i<2;i++{a.Action()}
    ok("F32 positive prefix second element begins before terminal e3 is eligible",
       a.curelem==1&&a.AnimElemNo(0)==2&&c.animElemTime(2)==0&&c.animElemTime(3)==-3)
    for i:=0;i<3;i++{a.Action()}
    ok("F32 exact final -1 element begins at sum of positive prefix, at exactly eligible onset",
       a.curelem==2&&a.AnimElemNo(0)==3&&a.curtime==5&&a.curelemtime==0&&c.animElemTime(3)==0)
    a.Action()
    ok("F32 next tick repeats visual sprite but not the last-element-onset read",
       a.curelem==2&&a.AnimElemNo(0)==3&&a.curtime==6&&a.curelemtime==1&&c.animElemTime(3)==1&&a.AnimTime()==7)
    for i:=0;i<200;i++{a.Action()}
    ok("F32 terminal hold does not loop, finish or clamp its elapsed clocks on long hold",
       a.curelem==2&&a.curtime==206&&a.curelemtime==201&&c.animElemTime(3)==201&&a.AnimTime()==207&&!a.loopend&&a.loopcount==0)
    before:=a.curtime
    for i:=0;i<12;i++{if c.hitPause(){a.Action()}}
    ok("F32 skipping animation ticks changes neither logical AIR time nor final art",a.curtime==before&&a.AnimElemNo(0)==3)
    singleton:=nativeAir(-1);c.anim=singleton
    ok("F32 single terminal pose can itself have the only legal AnimElem=1 entrance at tick0",
       singleton.GetLength()==1&&singleton.totaltime==-1&&c.animElemTime(1)==0&&c.animElemTime(2)==BytecodeUndefined())
    singleton.Action()
    ok("F32 single terminal AIR never exposes the false AnimTime=0 completion cue",
       singleton.AnimTime()==2&&c.animElemTime(1)==1&&!singleton.loopend)
    finite:=nativeAir(2,3,1)
    for i:=0;i<6;i++{finite.Action()}
    ok("F32 finite control actually reaches AnimTime=0 and wraps cursor; not equivalent to replacing -1 with 1",
       finite.GetLength()==6&&finite.AnimTime()==0&&finite.loopend&&finite.curelem==0)

    a=nativeAir(2,3,-1);c.anim=a
    effects,exits,wrongAfter:=0,0,0
    visit:=FixtureOp(func()bool{
        if c.animElemTime(3)==0{effects++}
        return false
    })
    leave:=FixtureOp(func()bool{
        if c.ss.time==200{exits++;return true}
        return false
    })
    after:=FixtureOp(func()bool{if c.ss.time==200{wrongAfter++};return false})
    set:=&StateBlock{persistentIndex:-1,ctrls:[]StateController{visit,leave,after}}
    for c.ss.time=0;c.ss.time<=200;c.ss.time++ {
        if set.Run(c,nil){break}
        a.Action()
    }
    ok("F32 actual controller block order emits effect once at AIR onset, independently exits at authored Time200",
       effects==1&&exits==1&&wrongAfter==0&&c.ss.time==200&&c.animElemTime(3)==195&&!a.loopend)
    a=nativeAir(1,-1);c.anim=a
    a.Action()
    visited:=0
    once:=&StateBlock{persistentIndex:0,persistent:math.MaxInt32,ignorehitpause:true,ctrlsIgnorehitpause:true,
        trigger:BytecodeExp{FIXTURE_TRUE},ctrls:[]StateController{FixtureOp(func()bool{
           if c.animElemTime(2)==0{visited++}
           return false
        })}}
    count:=[]int32{0}
    for i:=0;i<5;i++{once.Run(c,count)} // host presents same eligible tick, animation step explicitly skipped
    ok("F32 native edge predicate remains observable when no AIR step occurs; persistent=0 prevents duplicate effect",
       c.animElemTime(2)==0&&visited==1&&count[0]==math.MaxInt32)
    a.Action()
    ok("F32 animation resume increments terminal clock once; no synthetic re-entry/final transition",
       c.animElemTime(2)==1&&a.curelem==1&&!a.loopend)
    a.Reset()
    ok("F32 only actual animation reset reestablishes onset clocks",
       a.curtime==0&&c.animElemTime(1)==0&&c.animElemTime(2)==-1)

    sys.intro=-5;sys.winposetime=1
    ok("F32 RoundState=3 at exact wait boundary is not source winner pose; native gate can already be closed",
       sys.roundState()==3&&c.inputWait()&&c.winKO()&&!c.winTime())
    sys.intro=-6;sys.winposetime=0
    ok("F32 actual KO predicate can be true before named input unlocks at winner intro",
       sys.roundState()==4&&c.winKO()&&!c.winTime()&&c.inputWait())
    sys.winposetime=-1
    ok("F32 opening KO command window is referee clock, not State Time or AIR terminal offset",
       !c.inputWait()&&c.winKO()&&c.ss.time==200)
    sys.finishType=FT_TO;sys.curRoundTime=0
    c.ss.time=0
    ok("F32 WinTime is winning by actual clock expiry and true at source Time=0 before named input",
       c.winTime()&&!c.winKO()&&!foe.winTime()&&c.inputWait())
    c.ss.time=200
    ok("F32 WinTime remains true after 200 source ticks; it is not the number 0 or 200",
       c.winTime()&&c.ss.time==200&&c.inputWait())
    c.special=ASF_postroundinput
    ok("F32 PostRoundInput can explicitly unblock actual timeout without changing its winner type",
       !c.inputWait()&&c.winTime()&&!c.winKO())
    sys.winTeam=-1;sys.finishType=FT_DKO
    ok("F32 actual double KO never activates WinTime or WinKO for either root",
       !c.win()&&!foe.win()&&!c.winTime()&&!c.winKO())
    fmt.Printf("%d/%d F32 terminal AIR/effect/exit/predicate microcases; host scheduling controlled\n",n-start,n-start)
}
'''

def main():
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
    replacements={
        "targets []int;preserve, destroyed bool":"targets []int;preserve, destroyed bool;anim *Animation;playerNo,teamside int;ss FixtureState",
        "intro,winposetime,curRoundTime int32":"intro,winposetime,curRoundTime int32; finishType,winTeam int;postMatchFlg bool",
        "fightScreen struct{round struct{over_waittime int32}}":"fightScreen struct{round struct{over_waittime,ctrl_time int32}}",
        "newframe,loopend bool":"newframe,loopend bool;prelooptime,drawidx int32;spr *int",
        '    fmt.Printf("%d/%d pinned Go referee/branch microcases':'    f32()\n    fmt.Printf("%d/%d pinned Go referee/branch microcases',
    }
    for old,new in replacements.items():
        if text.count(old)!=1:raise ValueError(f"pinned template marker moved: {old}")
        text=text.replace(old,new)
    text += HOST+take("anim",593,600)+take("anim",634,697)+take("char",5588,5593)+take("char",6612,6625)+take("system",1887,1902)
    text += "func finishAuthoredNativeAIR(a *Animation,ols int32){\n"+take("anim",438,463)+"}\n"
    with tempfile.TemporaryDirectory(prefix="newkof-f32-terminal-") as td:
        g=Path(td)/"probe.go"
        g.write_text(text,encoding="utf-8")
        subprocess.run([a.go,"run",str(g)],check=True)
if __name__=="__main__":
    main()
