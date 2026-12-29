"""Pinned LifeSet/Alive/get-hit reset probe on authored roots, not a native match.

The actual lifeSet, LifeSet.Run, alive, get-hit reset, red-life switch, protection
method and KO predicate are executed. Root storage, controller operand delivery,
round ages and scheduling are an instrumented host. KO sound/state transfer,
damage, rendering and Turns/Tag lifecycle are not implemented by this fixture.
"""
import argparse
import json
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory
from reference_root_round_host import fixed,lines

BLOBS={'char.go':'82c17cfd35a9a404979b97f0aa708b10a441e837',
       'system.go':'3d1adce48d8ad64babb590fe865af41966612029',
       'bytecode.go':'f8e6981c11a59f191220192473ba185c3e5bb9f1',
       'common.go':'a741eab79603480e04b31b126971a21dcec71e7c',
       'fightscreen.go':'5e14907eecd104d2f4985967758b59977151647f'}

def method(rows,start):
    text='\n'.join(rows);at=text.index(start)
    end=re.search(r'^func ',text[at+len(start):],re.M)
    return text[at:at+len(start)+end.start()] if end else text[at:]

def run(folder,go,out):
    src={name:fixed(folder/name,sha) for name,sha in BLOBS.items()}
    c,s,b,co,fs=(src[k] for k in ('char.go','system.go','bytecode.go','common.go','fightscreen.go'))
    enum='\n'.join(fs);enum=enum[enum.index('type WinType int32'):enum.index('func (wt *WinType) SetPerfect')]
    controller='\n'.join(b);controller=controller[controller.index('type lifeSet StateControllerBase'):controller.index('type powerAdd StateControllerBase')]
    program=HOST+enum+controller+method(c,'func (c *Char) alive() bool')+method(c,'func (c *Char) isPlayerType() bool')
    program+=method(c,'func (ghv *GetHitVar) reset(c *Char)')+method(c,'func (c *Char) lifeSet(life int32)')
    program+=method(c,'func (c *Char) redLifeEnabled() bool')+method(s,'func (s *System) roundNoDamage() bool')
    program+=method(co,'func Clamp[')
    program+='func resetGlobals(){s:=&sys\n'+lines(s,2499,2502)+'}\n'
    program+='func initialLife(c *Char){p:=[]*Char{c}\n'+lines(s,4359,4366)+'}\n'
    program+='func nextRoundLife(c *Char){p:=[]*Char{c}\n'+lines(s,4412,4412)+lines(s,4416,4416)+'}\n'
    program+='func finishKoPredicate(c *Char){\n'+lines(c,12715,12716)+lines(c,12730,12731)+'}\n}\n}\n'
    program+=CHECKS
    with TemporaryDirectory() as tmp:
        path=Path(tmp)/'rootlife.go';path.write_text(program,encoding='utf-8')
        cp=subprocess.run([go,'run',str(path)],capture_output=True,text=True)
        if cp.returncode:raise RuntimeError(cp.stderr)
    result=json.loads(cp.stdout)
    assert result['normalWinType']==0 and result['suicideWinType']==6
    body={'referenceCommit':'5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0','referenceBlobs':BLOBS,
          'scope':'actual pinned methods/predicate; authored bank, schedule and operand host; no native character match',**result}
    out.parent.mkdir(parents=True,exist_ok=True);out.write_text(json.dumps(body,indent=2),encoding='utf-8')
    print(f'{len(body["cases"])} pinned LifeSet cases; {sum(len(c["observations"]) for c in body["cases"])} lifecycle observations; {len(body["koPredicateCases"])} KO gate observations')

HOST=r'''package main
import("math";"encoding/json";"fmt")
const(MaxSimul=4;SCF_ko=1;SCF_ctrl=2;GSF_globalnoko=4;ASF_noko=8;ASF_noguardko=16;MT_I=0;MT_H=2;AT_AH=4;AT_AS=8;AT_AT=16;RA_Unknown=0)
type TypedValue int32;func(t TypedValue)ToF()float32{return float32(t)}
type Info struct{constants map[string]TypedValue}
type Override struct{life int32}
type GetHitVar struct{
 hittime,hitid,playerid,projid,teamside,fall_animtype int32;playerno int
 attr int32;guardko,guarded,keepstate bool
 yaccel,xoff,yoff,zoff,fall_xvelocity,fall_yvelocity,fall_zvelocity,stand_friction,crouch_friction float32
}
type StateOwner struct{playerNo int};type StateState struct{moveType int;sb *StateOwner}
type Char struct{playerNo,teamside,helperIndex,helperType,flags int;life,lifeMax,redLife int32;localscl float32;ghv GetHitVar;ss StateState;immortal,pauseBool,hit bool;override Override}
type System struct{lastHitter [2]int;winType,winTrigger [2]WinType;effectiveLoss [2]bool;intro,gameWidth int32;gflags int;chars [][]*Char;cfg struct{Options struct{Team struct{LifeShare bool}}};fightScreen struct{redlifebar bool;round struct{over_hittime,over_waittime int32}}}
var sys System
func(c *Char)scf(k int)bool{return c.flags&k!=0};func(c *Char)setSCF(k int){c.flags|=k};func(c *Char)unsetSCF(k int){c.flags &^= k}
func(c *Char)asf(k int)bool{return c.flags&k!=0};func(c *Char)hitPause()bool{return c.hit};func(s *System)gsf(k int)bool{return s.gflags&k!=0}
func(c *Char)gi()*Info{return &Info{map[string]TypedValue{"legacy.fallyvelyaccel":1}}};func(c *Char)ocd()*Override{return &c.override}
type BytecodeExp int32;func(e BytecodeExp)evalI(c *Char)int32{return int32(e)}
type StateControllerBase []struct{id byte;exp []BytecodeExp}
func(sc StateControllerBase)run(c *Char,fn func(byte,[]BytecodeExp)bool){for _,p:=range sc{if !fn(p.id,p.exp){return}}}
func getRedirectedChar(c *Char,_ StateControllerBase,_ byte,_ string)*Char{return c}
func write(c *Char,value int32){lifeSet{{lifeSet_value,[]BytecodeExp{BytecodeExp(value)}}}.Run(c,nil)}
'''

CHECKS=r'''
type Root struct{Seat int `json:"seat"`;Life int32 `json:"life"`;LifeMax int32 `json:"lifeMax"`;RedLife int32 `json:"redLife"`;GetHitPlayerNo int `json:"getHitPlayerNo"`;Alive bool `json:"alive"`}
type Observation struct{Event string `json:"event"`;Actor int `json:"actor"`;Roots []Root `json:"roots"`;LastHitter [2]int `json:"lastHitter"`;WinType [2]WinType `json:"winType"`;LifeEqualsOne bool `json:"lifeEqualsOne"`;Alive bool `json:"alive"`}
type Case struct{MaxLife int32 `json:"maxLife"`;Partial bool `json:"partial"`;RedLifeEnabled bool `json:"redLifeEnabled"`;Protected bool `json:"protected"`;Reverse bool `json:"reverse"`;LifeShare bool `json:"lifeShare"`;SharedPeer bool `json:"sharedPeer"`;Age int `json:"age"`;Observations []Observation `json:"observations"`}
func observe(event string,actor int)Observation{o:=Observation{Event:event,Actor:actor,LastHitter:sys.lastHitter,WinType:sys.winType}
 for _,p:=range sys.chars{c:=p[0];o.Roots=append(o.Roots,Root{c.playerNo,c.life,c.lifeMax,c.redLife,c.ghv.playerno,c.alive()})}
 if actor>=0{c:=sys.chars[actor][0];o.LifeEqualsOne=c.life==1;o.Alive=c.alive()};return o}
func check(ok bool,why string){if !ok{panic(why)}}
func main(){var cases []Case
 for _,max:=range []int32{1,137,777,1337}{for mask:=0;mask<64;mask++{for age:=0;age<2;age++{
  tc:=Case{MaxLife:max,Partial:mask&1!=0,RedLifeEnabled:mask&2!=0,Protected:mask&4!=0,Reverse:mask&8!=0,LifeShare:mask&16!=0,SharedPeer:mask&32!=0,Age:age}
  if tc.SharedPeer&&!tc.LifeShare{continue}
  sys=System{gameWidth:320};sys.fightScreen.redlifebar=tc.RedLifeEnabled;sys.cfg.Options.Team.LifeShare=tc.LifeShare
  sys.fightScreen.round.over_hittime=5;sys.fightScreen.round.over_waittime=20;if tc.Protected{sys.intro=-10}
  resetGlobals()
  for seat:=0;seat<2;seat++{maximum:=max;if seat==1&&max>1{maximum+=86};initial:=int32(-1)
   if tc.Partial{initial=maximum/3;if initial==0{initial=1}}
   c:=&Char{playerNo:seat,teamside:seat,lifeMax:maximum,localscl:1,ss:StateState{MT_I,&StateOwner{seat}},override:Override{initial}}
   c.ghv.reset(c);initialLife(c);if age>0{nextRoundLife(c)};sys.chars=append(sys.chars,[]*Char{c})
  }
  if tc.SharedPeer{peer:=&Char{playerNo:2,teamside:0,lifeMax:max*2,localscl:1,ss:StateState{MT_I,&StateOwner{2}},override:Override{-1}};peer.ghv.reset(peer);initialLife(peer);sys.chars=append(sys.chars,[]*Char{peer})}
  tc.Observations=append(tc.Observations,observe("round-reset",-1))
  order:=[]int{0,1};if tc.Reverse{order=[]int{1,0}}
  for _,seat:=range order{c:=sys.chars[seat][0];tc.Observations=append(tc.Observations,observe("before-zero",seat))
   if age==0{write(c,0)};tc.Observations=append(tc.Observations,observe("between-writes",seat))
   check(c.alive(),"LifeSet changed Alive before KO phase")
   if age==0{write(c,c.lifeMax)};tc.Observations=append(tc.Observations,observe("after-max",seat))
  }
  for _,seat:=range order{finishKoPredicate(sys.chars[seat][0])};tc.Observations=append(tc.Observations,observe("after-ko-check",-1))
  if age==0&&!tc.Protected{check(sys.lastHitter==[2]int{-2,-1},"asymmetric initial gethit source lost");check(sys.winType==[2]WinType{WT_Suicide,WT_Suicide},"zero-life wintype side effect lost")}
  if age>0||tc.Protected{check(sys.lastHitter==[2]int{-1,-1},"guarded LifeSet wrote lastHitter");check(sys.winType==[2]WinType{WT_Normal,WT_Normal},"guarded LifeSet wrote wintype")}
  cases=append(cases,tc)
 }}}
 var koCases []map[string]interface{}
 for mask:=0;mask<64;mask++{sys=System{};resetGlobals();c:=&Char{life:9,lifeMax:9,redLife:9,localscl:1,flags:SCF_ctrl,ss:StateState{MT_I,&StateOwner{0}}};c.ghv.reset(c)
  c.hit=mask&1!=0;c.pauseBool=mask&2!=0;if mask&4!=0{sys.gflags|=GSF_globalnoko};if mask&8!=0{c.flags|=ASF_noko};if mask&16!=0{c.flags|=ASF_noguardko};c.ghv.guarded=mask&32!=0
  write(c,0);check(c.alive(),"premature KO inside LifeSet");finishKoPredicate(c)
  wantKo:=mask&15==0 && !(mask&16!=0&&mask&32!=0);check(c.scf(SCF_ko)==wantKo,"KO gate mismatch")
  koCases=append(koCases,map[string]interface{}{"hitPause":c.hit,"pause":c.pauseBool,"globalNoKo":mask&4!=0,"noKo":mask&8!=0,"noGuardKo":mask&16!=0,"guarded":c.ghv.guarded,"aliveAfter":c.alive(),"controlAfter":c.scf(SCF_ctrl),"lifeAfter":c.life})
 }
 encoded,e:=json.Marshal(map[string]interface{}{"normalWinType":WT_Normal,"suicideWinType":WT_Suicide,"cases":cases,"koPredicateCases":koCases});if e!=nil{panic(e)};fmt.Print(string(encoded))
}
'''

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True)
    p.add_argument('--go',default='go');p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();run(a.source,a.go,a.out)
