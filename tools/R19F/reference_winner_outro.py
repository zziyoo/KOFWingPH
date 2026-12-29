#!/usr/bin/env python3
"""Focused victory referee tests: exact pinned Go functions, controlled peripheral stubs."""
import argparse
from pathlib import Path
import re
import subprocess
import tempfile

PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
SOURCE = {
    "system.go": ("3d1adce48d8ad64babb590fe865af41966612029",
                  ("clearPlayerAssets", "stepRoundState", "roundEndDecision",
                   "roundEnded", "roundState", "outroState", "roundOver")),
    "char.go": ("82c17cfd35a9a404979b97f0aa708b10a441e837",
                ("alive", "activelyFighting", "win", "lose", "inputWait")),
    "fightscreen.go": ("5e14907eecd104d2f4985967758b59977151647f", ("act",)),
}


def program(repo):
    def git(*args):
        return subprocess.check_output(["git", "-C", str(repo), *args], text=True)
    output = [GO_FIXTURE]
    for name, (blob, methods) in SOURCE.items():
        key = f"{PIN}:src/{name}"
        if git("rev-parse", key).strip() != blob:
            raise ValueError(f"wrong pinned source blob: {name}")
        text = git("show", key)
        for method in methods:
            match = re.search(r"^func \([^)]+\) " + method + r"\([^\n]*\n", text, re.M)
            if not match:
                raise ValueError(f"{name}: missing {method}")
            end = text.find("\n}\n", match.end())
            if end < match.end():
                raise ValueError(f"{name}: malformed {method}")
            output.append(text[match.start():end+3])
    return "\n".join(output)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path, help="a Git checkout containing the pinned commit")
    parser.add_argument("--go", default="go", help="Go 1.19+ executable (tested at 1.24.4)")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="newkof-reference-winner-") as temp:
        go = Path(temp) / "winner.go"
        go.write_text(program(args.reference), encoding="utf-8")
        subprocess.run([args.go, "run", str(go)], check=True)


GO_FIXTURE = r'''
package main
import ("fmt"; "math")

const (GSF_intro = 1<<iota; GSF_timerfreeze; GSF_roundnotskip; GSF_roundnotover; GSF_roundfreeze)
const (SCF_over_alive uint32 = 1<<iota; SCF_over_ko; SCF_ctrl; SCF_ko; SCF_standby; SCF_disabled)
const (ASF_nointroreset uint32 = 1<<iota; ASF_postroundinput)
const (ST_S = 1; MT_I = 1; MaxSimul = 4; TM_Turns = 1; TM_Simul = 2; TM_Tag = 3; AT_AH = 1; AT_AS = 2)
const (FT_NotYet=iota; FT_KO; FT_DKO; FT_TO; FT_TODraw)
type WinType int
const (WT_Normal WinType=iota; WT_Special; WT_Hyper; WT_Time)
func (*WinType) SetPerfect() {}
func (*WinType) SetClutch() {}
type Flags struct { intro bool; special uint32 }
type Char struct { Flags; teamside, playerNo int; life,lifeMax int32; pause bool; states []int; preserve,destroyed bool; targets []int; ghv struct{attr int32}; ss struct{no,moveType,stateType int} }
func(c *Char) scf(s uint32)bool {return c.special&s != 0}
func(c *Char) asf(s uint32)bool {return c.special>>16&s != 0}
func(c *Char) setSCF(s uint32){c.special |= s}
func(c *Char) unsetSCF(s uint32){c.special &^= s}
func(c *Char) setCtrl(x bool){if x {c.setSCF(SCF_ctrl)} else {c.unsetSCF(SCF_ctrl)}}
func(c *Char) hitPause()bool {return c.pause}
func(c *Char) selfState(n,a,b,d int,e string){c.ss.no=n;c.states=append(c.states,n)}
func(c *Char) posReset(){}
func(c *Char) destroy(){c.destroyed=true}
type fade struct{active bool;timeRemaining int}
func(f fade) duration()int32{return 0}
func(f fade) isActive()bool{return f.active}
func(f *fade) reset(){f.active=false}
func(f *fade) step(){}
func(f *fade) init(_ fade, b bool){f.active=true}
type FightScreenRound struct {
 ctrl_time,over_hittime,over_waittime,over_wintime,clutch_threshold,shutterTimer,shutter_time int32
 fightDisplayPhase,roundDisplayPhase,fightDisplayTimer,roundDisplayTimer int
 fadeOut,fadeIn fade
 outroStarted bool
 outroFrameAcc float32
}
func(r FightScreenRound) overTime()int32{return 120}
func(r *FightScreenRound) handleRoundOutro(){}
func(r *FightScreenRound) handleRoundIntro(){}
type icon struct {wins int}
func(*icon) add(WinType){}
type remover struct {}
func(remover) clear(int){}
func(remover) SetSize(int){}
func PointerSliceReset(x []int)[]int{return nil}
type System struct {
 intro,winposetime,winwaittime int32
 fightScreen struct{round FightScreenRound; winIcons,winCounts [2]icon}
 motif struct{di struct{active,matchEndDone bool}}
 chars [MaxSimul*2][]*Char
 cfg struct{Options struct{Simul,Tag struct{LoseOnKO bool}}}
 flags int
 maxRoundTime,curRoundTime,curPlayTime,supertime,pausetime int32
 finishType,winTeam,draws int
 tmode,aiLevel,numSimul [MaxSimul*2]int
 matchWins,wins,consecutiveWins [2]int
 winType,winTrigger [2]WinType
 effectiveLoss [2]bool
 postMatchFlg,winskipped,button,endMatch,paused,frameStepFlag,introSkipCall,probeTick bool
 nextAddTime float32
 matchStoryboards remover
 charSoundChannels [MaxSimul*2]remover
 projs,explods,chartexts [MaxSimul*2][]int
 explodDrawOrder []int
 rollback struct{session *struct{config struct{StateLogsEnabled bool};log struct{logRoundSkipCheck func(int32,bool,bool,bool,bool)}}}
}
var sys *System
func(s *System) gsf(x int)bool{return s.flags&x!=0}
func(s *System) matchOver()bool{return false}
func(s *System) matchEndDialoguePending()bool{return false}
func(s *System) anyButton()bool{return s.button}
func(s *System) tickNextFrame()bool{return s.probeTick}
func(s *System) tickFrame()bool{return s.probeTick}
func(s *System) gameLogicSpeed()int{return 60}
func(s *System) gameRenderSpeed()int{return 60}
func(s *System) maxDrawsReached(int)bool{return false}
func(s *System) playerID(int)*Char{return nil}
func Btoi(v bool)int32{if v{return 1};return 0}
func Min(a,b int32)int32{if a<b{return a};return b}
var total int
func Test(n string, b bool){if !b {panic(n)};total++;fmt.Println("PASS",n)}
func setup() *System {
 s:=&System{curRoundTime:120,maxRoundTime:120,winposetime:2,winwaittime:6,winTeam:-1,probeTick:true}
 s.fightScreen.round=FightScreenRound{fightDisplayPhase:2,roundDisplayPhase:2,over_hittime:3,over_waittime:5,over_wintime:2}
 for i:=0;i<2;i++{c:=&Char{teamside:i,playerNo:i,life:1000,lifeMax:1000}; c.ss.stateType=ST_S;c.ss.moveType=MT_I;c.setCtrl(true); s.chars[i]=[]*Char{c}}
 sys=s
 return s
}
func end(s *System) { for i:=0;i<12;i++ {s.stepRoundState()} }
func main() {
 for winner:=0;winner<2;winner++ {
  s:=setup(); l:=s.chars[winner^1][0]; w:=s.chars[winner][0];l.life=0;l.setSCF(SCF_ko);l.setSCF(SCF_over_ko)
  end(s); Test(fmt.Sprintf("KO winner %d once, grounded KO loser never gets loss pose",winner),s.finishType==FT_KO && s.winTeam==winner && len(w.states)==1 && w.states[0]==180 && len(l.states)==0 && s.wins[winner]==1)
 }
 {
  s:=setup(); s.curRoundTime=1; w:=s.chars[0][0]; l:=s.chars[1][0];l.life=800; end(s)
  Test("unequal timeout chooses alive winner 180 and alive loser 170",s.finishType==FT_TO && s.winTeam==0 && len(w.states)==1 && w.states[0]==180 && len(l.states)==1 && l.states[0]==170)
 }
 {
  s:=setup();s.curRoundTime=1;end(s)
  Test("tied timeout chooses 175 on both alive roots and credits no win",s.finishType==FT_TODraw && s.winTeam==-1 && s.chars[0][0].ss.no==175 && s.chars[1][0].ss.no==175 && s.wins==[2]int{})
 }
 {
  s:=setup(); for i:=0;i<2;i++{c:=s.chars[i][0];c.life=0;c.setSCF(SCF_ko|SCF_over_ko)};end(s)
  Test("DoubleKO has no activated winner or life draw poses",s.finishType==FT_DKO && s.winTeam==-1 && len(s.chars[0][0].states)==0 && len(s.chars[1][0].states)==0)
 }
 {
  s:=setup(); l:=s.chars[1][0];l.life=0;l.setSCF(SCF_ko|SCF_over_ko);s.curRoundTime=1;s.stepRoundState()
  Test("native final clock tick still classifies an already committed KO as KO",s.curRoundTime==0 && s.finishType==FT_KO && s.winTeam==0)
 }
 {
  s:=setup();l:=s.chars[1][0];l.life=0;l.setSCF(SCF_ko|SCF_over_ko);s.stepRoundState();w:=s.chars[0][0];w.life=0;w.setSCF(SCF_ko|SCF_over_ko);s.stepRoundState()
  Test("native pending intro -1 accepts a late DoubleKO (not NewKOF parity)",s.finishType==FT_DKO && s.winTeam==-1)
 }
 {
  s:=setup();l:=s.chars[1][0];l.life=0;l.setSCF(SCF_ko|SCF_over_ko);w:=s.chars[0][0];w.pause=true;end(s)
  Test("winner eligibility waits for own hitpause even after winposetime",s.winposetime<0 && len(w.states)==0)
  w.pause=false;for i:=0;i<3;i++{s.stepRoundState()};Test("hitpause release enters winner once",len(w.states)==1 && w.states[0]==180)
 }
 {
  s:=setup();l:=s.chars[1][0];l.life=0;l.setSCF(SCF_ko|SCF_over_ko);w:=s.chars[0][0];w.setSCF(SCF_disabled);end(s)
  Test("non-active disabled root never enters winner pose",len(w.states)==0)
 }
 {
  s:=setup();l:=s.chars[1][0];l.life=0;l.setSCF(SCF_ko|SCF_over_ko);w:=s.chars[0][0];w.ss.stateType=2
  for i:=0;i<6;i++{s.stepRoundState()};Test("unready active root holds RS4 while force wait budget has just expired",s.intro==-5 && s.winposetime==2 && s.winwaittime==0 && w.scf(SCF_ctrl))
  s.stepRoundState();Test("force wait expiry permits RS4 and clears Ctrl once",s.roundState()==4 && s.winposetime==1 && !w.scf(SCF_ctrl))
  s.paused=true;s.stepRoundState();Test("paused without frame step holds victory clock and does not send poses",s.winposetime==1 && len(w.states)==0)
  s.paused=false;s.flags=GSF_roundfreeze;s.stepRoundState();Test("native roundfreeze holds victory clock",s.winposetime==1 && len(w.states)==0)
  s.flags=0;s.probeTick=false;s.stepRoundState();Test("native render-only step does not progress victory clock",s.winposetime==1 && len(w.states)==0)
  s.probeTick=true;s.supertime=8;s.stepRoundState();Test("native referee victory clock has no direct SuperPause gate",s.winposetime==0 && len(w.states)==1)
 }
 {
  s:=setup();c:=s.chars[0][0];Test("active round native inputs allowed",!c.inputWait());s.intro=-5;Test("native wait interval clears input",c.inputWait());s.winposetime=-1;Test("after pose entry native KO path does not universally suppress input",!c.inputWait());s.curRoundTime=0;Test("timeout native input wait remains during pose",c.inputWait());c.special|=ASF_postroundinput<<16;Test("authored postroundinput overrides native wait",!c.inputWait())
 }
 {
  s:=setup();normal,preserved:=&Char{},&Char{preserve:true};s.chars[0]=append(s.chars[0],normal,preserved);s.projs[0]=[]int{1};s.explods[0]=[]int{2}
  l:=s.chars[1][0];l.life=0;l.setSCF(SCF_ko|SCF_over_ko);end(s);Test("KO/outro referee does not bulk destroy helpers or projectiles",!normal.destroyed && !preserved.destroyed && len(s.projs[0])==1)
  s.clearPlayerAssets(0,false);Test("native round reset removes nonpreserve and active projectiles/explods",normal.destroyed && !preserved.destroyed && len(s.projs[0])==0 && len(s.explods[0])==0)
  s.clearPlayerAssets(0,true);Test("forced cleanup also removes preserved helper",preserved.destroyed)
 }
 fmt.Printf("%d/%d exact native source microcases with controlled stubs, not full engine or Vulkan\n",total,total)
}


'''

if __name__ == "__main__":
    main()
