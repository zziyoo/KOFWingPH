"""Pinned isolated LifeSet, first-round clocks, AIR and immediate state loop."""
import os,sys,subprocess,tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/MugenImporter'),str(ROOT/'tools/Q94')]
from native_aabb import extract
from mugen_importer.opening_product import PINS,digest
engine,go=map(Path,sys.argv[1:])
for name,h in PINS.items():assert digest((engine/name).read_bytes())==h
char=(engine/'src/char.go').read_text();system=(engine/'src/system.go').read_text();anim=(engine/'src/anim.go').read_text();bytecode=(engine/'src/bytecode.go').read_text();common=(engine/'src/common.go').read_text()
life=extract(char,'(c *Char) lifeSet(')
alive=extract(char,'(c *Char) alive()')
rnd=extract(system,'(s *System) roundNoDamage()')
assert 'crun.lifeSet(exp[0].evalI(c))' in extract(bytecode,'(sc lifeSet) Run(')
# Exact same-pass gate/loop, with unrelated state-entry behavior stubbed.
cs=extract(char,'(c *Char) changeStateEx(')
i=cs.index('if c.stateChange1(no, pn) && sys.changeStateNest == 0 && c.minus == 0')
loop=cs[i:]
assert 'c.ss.sb.run(c)' in loop
run=extract(char,'(c *Char) actionRun()')
assert run.index('c.minus = -3')<run.index('c.minus = -2')<run.index('c.minus = -1')<run.index('c.minus = 0')<run.index('c.ss.sb.run(c)')
assert 'if e.anim == nil' in extract(char,'(c *Char) commitExplod(')
assert 'a.spr = a.sff.GetSprite' in extract(anim,'(a *Animation) UpdateSprite()')
assert 'a.spr == nil' in extract(anim,'(a *Animation) UpdateSprite()')
assert 'e.anim == nil' in extract(char,'(e *Explod) update()')
assert 'e.removetime <= -2' in extract(char,'(e *Explod) update()')
# Missing sprite is not an invalid action; exact AnimationTable.get makes
# an action copy even if its sprite pointer is nil.
get=extract(anim,'(at AnimationTable) get(')
assert 'ret := &Animation{}' in get
program='''package main
import "fmt"
const (WT_Suicide=iota+1;WT_Teammate;WT_Cheese;WT_Hyper;WT_Special;WT_Throw;WT_Normal)
const (AT_AH=1;AT_AS=2;AT_AT=4;MT_H=1;SCF_ko=1;MaxSimul=4;MaxLoop=32)
type StateBlock struct{playerNo int;state int}
func(b *StateBlock)run(c *Char)bool{c.observed=append(c.observed,b.state);return false}
type Char struct{life,lifeMax,redLife int32;teamside,helperIndex,playerNo,minus int;immortal,ko,stchtmp bool;observed []int;ss struct{moveType int;sb *StateBlock};ghv struct{playerno int;guardko bool;attr int32}}
func(c *Char)scf(_ int)bool{return c.ko}
func(c *Char)isPlayerType()bool{return c.helperIndex==0}
func(c *Char)redLifeEnabled()bool{return false}
func(c *Char)stateChange1(no int32,pn int)bool{c.ss.sb=&StateBlock{playerNo:pn,state:int(no)};c.stchtmp=true;return true}
func(c *Char)stateChange2(){c.stchtmp=false}
type System struct{intro int32;changeStateNest int;winType,lastHitter [2]int;chars [][]*Char;cfg struct{Options struct{Team struct{LifeShare bool}}};fightScreen struct{round struct{over_hittime,over_waittime int32}}}
var sys System
type Animation struct{spr *int;frames []int}
type AnimationTable struct{anims map[int32]*Animation}
'''+extract(common,'Clamp[')+'\n'+life+'\n'+alive+'\n'+rnd+'\n'+get+'\n'+'''func(c *Char)positiveTransfer(no int32,pn int){'''+loop+'''
func check(b bool){if !b{panic("native isolated source mismatch")}}
func main(){
 for _,side:=range []int{0,1}{
  for _,intro:=range []int32{1,120}{
   sys=System{};sys.intro=intro;sys.fightScreen.round.over_hittime=5;sys.fightScreen.round.over_waittime=20
   c:=&Char{life:1000,lifeMax:1000,redLife:1000,teamside:side,helperIndex:0,playerNo:side};c.ss.sb=&StateBlock{playerNo:side};c.ghv.playerno=-1
   check(!sys.roundNoDamage()&&c.alive())
   c.lifeSet(0);check(c.life==0&&c.alive()&&c.redLife==0&&sys.winType[side^1]==WT_Suicide)
   c.lifeSet(1000);check(c.life==1000&&c.alive()&&sys.winType[side^1]==WT_Suicide)
   c.lifeSet(249);check(c.life==249)
   c.lifeSet(1000);sys.intro=-10;c.lifeSet(0);check(c.life==1000&&sys.roundNoDamage())
   c.minus=0;c.positiveTransfer(190,side);check(len(c.observed)==1&&c.observed[0]==190)
   c.minus=-2;c.positiveTransfer(191,side);check(len(c.observed)==1&&c.stchtmp)
  }
 }
 a:=&Animation{frames:[]int{1}}
 t:=AnimationTable{anims:map[int32]*Animation{9999:a}}
 r:=t.get(9999);check(r!=nil&&r!=a&&r.spr==nil&&len(r.frames)==1&&t.get(8888)==nil)
 fmt.Println("4 native isolated root LifeSet/winType and immediate-dispatch cases; missing-sprite AIR action remains nonnil")
}
'''
with tempfile.TemporaryDirectory() as td:
 p=Path(td)/'probe.go';p.write_text(program)
 r=subprocess.run([str(go.resolve()),'run',str(p)],capture_output=True,env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'})
 if r.returncode:raise RuntimeError(r.stderr.decode())
 print(r.stdout.decode().strip())
