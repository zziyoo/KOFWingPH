#!/usr/bin/env python3
"""Run pinned native referee, helper liveness and ordering against controlled root and effect hosts."""
import argparse
import importlib.util
from pathlib import Path
import subprocess
import tempfile

HOST=r'''
type BytecodeValue int32
func(x BytecodeValue)IsUndefined()bool{return x==math.MinInt32}
func(x BytecodeValue)ToI()int32{return int32(x)}
func BytecodeInt(x int32)BytecodeValue{return BytecodeValue(x)}
func BytecodeUndefined()BytecodeValue{return BytecodeValue(math.MinInt32)}
const (CSF_destroy uint32=1<<iota;ASF_nodestroyself;ASF_runfirst;ASF_runlast)
const MT_A=2
type HitVars struct{attr int32}
func(*HitVars)dropPlayerId(int32){}
func(s *System) appendToConsole(string){}
func LogMessage(...any){}
func(c *Char)warn()string{return c.name}
func(c *Char)exitTarget(){}
func(c *Char)gethitBindClear(){c.bindToId=0}
func(c *Char)isPlayerType()bool{return c.helperIndex==0}
func(c *Char)canOwnProjectiles()bool{return false}
func(c *Char)numProj()int32{return 0}
func(c *Char)csf(flag uint32)bool{return c.csflags&flag!=0}
func(c *Char)setCSF(flag uint32){c.csflags|=flag;if flag==CSF_destroy{c.destroyed=true}}
func(c *Char)unsetASF(s uint32){c.special &^= s<<16}
func(c *Char)removeExplod(_, _ int32){c.effectRemovals++}
func(c *Char)removeText(_, _ int32){c.textRemovals++}
func(c *Char)update(){}
func(c *Char)track(){}
func(c *Char)actionPrepare(){}
func(c *Char)actionFinish(){}
func(c *Char)actionRun(){if !c.csf(CSF_destroy)&&c.onRun!=nil{c.onRun()}}
type CharList struct{creationOrder,runOrder []*Char;idMap map[int32]*Char;enemyNearChanged bool}
func(cl *CharList)commandUpdate(){}
func SliceDelete[T any](items []T, i int)[]T{return append(items[:i],items[i+1:]...)}

func assignRoots(s *System) {
 s.charList.idMap=map[int32]*Char{}
 for seat:=0;seat<2;seat++ {
    r:=s.chars[seat][0];r.id=int32(seat+1);r.name=fmt.Sprintf("root-%d",seat)
    s.charList.idMap[r.id]=r
    s.charList.creationOrder=append(s.charList.creationOrder,r)
    s.charList.runOrder=append(s.charList.runOrder,r)
 }
}
func helper(s *System,parent *Char, id, source int32)*Char {
 x:=&Char{id:id,playerNo:parent.playerNo,teamside:parent.teamside,name:fmt.Sprintf("helper-%d",id),
    helperId:source,parentId:parent.id,helperIndex:len(s.chars[parent.playerNo]),life:1000,lifeMax:1000}
 x.ss.moveType=MT_I;x.ss.stateType=ST_S
 parent.children=append(parent.children,id)
 s.chars[x.playerNo]=append(s.chars[x.playerNo],x)
 s.charList.idMap[id]=x
 s.charList.creationOrder=append(s.charList.creationOrder,x)
 s.charList.runOrder=append(s.charList.runOrder,x)
 return x
}
func knock(s *System,winner int) {
 foe:=s.chars[winner^1][0]
 foe.life=0;foe.setSCF(SCF_ko|SCF_over_ko)
}

func f33() {
 before:=total
 for win:=0;win<2;win++ {
   s:=setup();assignRoots(s)
   w,l:=s.chars[win][0],s.chars[win^1][0]
   h:=helper(s,w,10,801);lh:=helper(s,l,11,801)
   knock(s,win);s.stepRoundState()
   Test(fmt.Sprintf("F33 seat%d actual KO roots adjudicated despite both live helper objects",win),
     s.finishType==FT_KO&&s.winTeam==win&&s.roundState()==3&&h.winKO()&&!lh.winKO())
   s.matchWins=[2]int{2,2};firstWin,pose:=-1,-1
   for t:=1;t<=12;t++ {
      s.stepRoundState()
      if s.wins[win]==1&&firstWin<0{firstWin=t}
      if w.ss.no==180&&pose<0{pose=t}
   }
   Test(fmt.Sprintf("F33 seat%d original helper is still first/same instance across referee state 3,4 and root180",win),
     firstWin>=0&&firstWin<pose&&w.ss.no==180&&s.roundState()==4&&s.playerID(h.id)==h&&
     w.numHelper(801)==1&&l.numHelper(801)==1&&lh.parentExist()&&!s.matchOver())
   s.clearPlayerAssets(win,false)
   Test(fmt.Sprintf("F33 seat%d next-round ordinary clear removes winning nonpreserve helper, not the other seat yet",win),
     w.numHelper(801)==0&&s.playerID(h.id)==nil&&s.playerID(lh.id)==lh)
 }
 {
   s:=setup();assignRoots(s);r:=s.chars[0][0];other:=s.chars[1][0]
   a:=helper(s,r,10,77);b:=helper(s,a,11,77);z:=helper(s,other,12,77)
   Test("F33 NumHelper counts duplicate source IDs including nested children, stays seat local",
        r.numHelper(77)==2&&a.numHelper(77)==2&&other.numHelper(77)==1&&s.playerID(z.id)==z)
   Test("F33 nonpositive NumHelper selectors mean any, absent positive means zero, undefined stays undefined",
        r.numHelper(0)==2&&r.numHelper(-1)==2&&r.numHelper(991)==0&&r.numHelper(BytecodeUndefined()).IsUndefined())
   a.setSCF(SCF_disabled)
   Test("F33 disabled helper remains counted by NumHelper but native playerID hides it",r.numHelper(77)==2&&s.playerID(a.id)==nil)
   a.unsetSCF(SCF_disabled)
   Test("F33 root cannot self-destroy and effect removal is not executed for rejected request",
        !r.destroySelf(false,true,true)&&r.effectRemovals==0&&r.textRemovals==0)
   Test("F33 marked ordinary helper disappears from NumHelper immediately, without removing optional effects",
        a.destroySelf(false,false,false)&&r.numHelper(77)==1&&s.playerID(a.id)==nil&&a.effectRemovals==0&&a.textRemovals==0)
   Test("F33 marked parent still exists in raw parent mapping until prune; child itself survives",b.parentExist()&&b.parent(false)==a&&!b.csf(CSF_destroy))
   s.charList.update()
   Test("F33 native prune detaches surviving child instead of recursively terminating it",
        !b.parentExist()&&b.parentId==-1&&b.root(false)==r&&!b.csf(CSF_destroy)&&r.numHelper(77)==1)
 }
 {
   s:=setup();assignRoots(s);r:=s.chars[0][0];h:=helper(s,r,10,88);child:=helper(s,h,11,88)
   Test("F33 explicit recursive DestroySelf marks both helpers and calls both requested removal paths per helper",
        h.destroySelf(true,true,true)&&r.numHelper(88)==0&&child.csf(CSF_destroy)&&h.effectRemovals==1&&h.textRemovals==1&&child.effectRemovals==1&&child.textRemovals==1)
   s.charList.update();Test("F33 recursive mark is fully cleaned by later prune",!child.parentExist()&&s.playerID(h.id)==nil&&s.playerID(child.id)==nil)
 }
 {
   s:=setup();assignRoots(s);r:=s.chars[0][0];h:=helper(s,r,10,88);child:=helper(s,h,11,88)
   child.special|=ASF_nodestroyself<<16
   Test("F33 NoDestroySelf blocks explicit child cascade applied through ordinary recursive call",
        h.destroySelf(true,true,false)&&!child.csf(CSF_destroy)&&child.effectRemovals==0&&h.effectRemovals==1&&h.textRemovals==0&&r.numHelper(88)==1)
 }
 for _, runFirst:=range []bool{false,true}{
    s:=setup();assignRoots(s);r:=s.chars[0][0];h:=helper(s,r,10,99);h.csf(CSF_destroy)
    seen:=[]int32{};r.onRun=func(){seen=append(seen,r.numHelper(99).ToI())}
    h.onRun=func(){if h.winKO(){h.destroySelf(false,false,false)}}
    knock(s,0);s.stepRoundState()
    if runFirst{h.special|=ASF_runfirst<<16}
    s.charList.action();s.charList.update();s.charList.action()
    if runFirst{
      Test("F33 native runfirst helper disappears before same-step root read; ordering is not universal",len(seen)==2&&seen[0]==0&&seen[1]==0)
    }else{
      Test("F33 native idle root reads prior helper count, later idle helper marks then next root read sees zero",len(seen)==2&&seen[0]==1&&seen[1]==0)
    }
 }
 {
   s:=setup();assignRoots(s);r:=s.chars[0][0];h:=helper(s,r,10,120);s.matchWins=[2]int{2,2};s.wins[0]=1
   Test("F33 first victory not final with target two, zero-to-win training never counts empty wins",!s.matchOver()&&!((&System{}).matchOver()))
   knock(s,0)
   firstOver,firstPose:=-1,-1
   for t:=0;t<12;t++{
      s.stepRoundState()
      if s.matchOver()&&firstOver<0{
         firstOver=t
         Test("F33 native MatchOver turns true at scored hit-time boundary before 180, not last AIR or cleanup",
              s.intro==-3&&r.ss.no!=180&&s.wins[0]==2&&s.playerID(h.id)==h)
      }
      if r.ss.no==180&&firstPose<0{firstPose=t}
   }
   Test("F33 final-match predicate remains true during winner pose and does not remove surviving helper",
        firstOver>=0&&firstPose>firstOver&&s.matchOver()&&r.numHelper(120)==1)
   s.button=true;s.flags=GSF_roundnotskip;s.stepRoundState()
   Test("F33 round-not-skip independent of MatchOver and leaves victory helper live",!s.winskipped&&s.matchOver()&&r.numHelper(120)==1)
 }
 {
    s:=setup();assignRoots(s);r:=s.chars[0][0];h:=helper(s,r,10,120);s.matchWins=[2]int{1,1}
    s.curRoundTime=1;s.chars[1][0].life=700;end(s)
    Test("F33 TimeOver can make MatchOver true but not WinKO for either root or helper",
        s.matchOver()&&s.finishType==FT_TO&&!r.winKO()&&!h.winKO()&&h.winTime()&&r.numHelper(120)==1)
 }
 fmt.Printf("%d/%d added F33 native helper/referee/order cases; helper state programs and effects are controlled hosts\n",total-before,total-before)
}
'''

def main():
 p=argparse.ArgumentParser(description=__doc__)
 p.add_argument("public_probe",type=Path);p.add_argument("reference",type=Path);p.add_argument("--go",required=True)
 a=p.parse_args();spec=importlib.util.spec_from_file_location("fixed_f26",a.public_probe)
 t=importlib.util.module_from_spec(spec);spec.loader.exec_module(t)
 text=t.program(a.reference)
 def cut(file,lo,hi):
    s=subprocess.check_output(["git","-C",str(a.reference),"show",f"{t.PIN}:src/{file}.go"],text=True)
    return "\n".join(s.splitlines()[lo-1:hi])+"\n"
 edits={
  'import ("fmt"; "math")':'import ("fmt"; "math"; "sort")',
  'preserve,destroyed bool; targets []int; ghv struct{attr int32};':'preserve,destroyed bool; targets,children []int32; ghv HitVars; id,parentId,helperId,bindToId int32; helperIndex,receivedDmg,receivedHits,effectRemovals,textRemovals int; name string; csflags uint32;onRun func();',
  'func(c *Char) destroy(){c.destroyed=true}':'',
  'func(s *System) playerID(int)*Char{return nil}':'',
  'func(s *System) matchOver()bool{return false}':'',
  ' intro,winposetime,winwaittime int32':' intro,winposetime,winwaittime int32; charList CharList; ignoreMostErrors bool',
  'normal,preserved:=&Char{},&Char{preserve:true}':'normal,preserved:=&Char{helperIndex:1},&Char{preserve:true,helperIndex:2}',
  ' fmt.Printf("%d/%d exact native source microcases':' f33()\n fmt.Printf("%d/%d exact native source microcases',
 }
 for old,new in edits.items():
    if text.count(old)!=1:raise ValueError("base fixture source changed: "+old)
    text=text.replace(old,new)
 text+=HOST+cut("char",5196,5233)+cut("char",6177,6192)+cut("char",6619,6625)+cut("char",7086,7168)
 text+=cut("char",13739,13768)+cut("char",13949,14027)+cut("char",14036,14056)
 text+=cut("system",1694,1698)+cut("system",1711,1729)
 with tempfile.TemporaryDirectory(prefix="newkof-f33-native-")as td:
    f=Path(td)/"ref.go";f.write_text(text,encoding="utf-8")
    subprocess.run([a.go,"run",str(f)],check=True)
if __name__=="__main__":
 main()
