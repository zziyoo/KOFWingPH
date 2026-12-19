#!/usr/bin/env python3
"""Execute pinned public Ikemen Go source slices against synthetic values.
No native match, assets, network or installed game required. See the reference note.
Usage: python reference_object_space.py path/to/Ikemen-GO --go /path/to/go
"""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
BLOBS = {
    "char": "82c17cfd35a9a404979b97f0aa708b10a441e837",
    "bytecode": "f8e6981c11a59f191220192473ba185c3e5bb9f1",
    "compiler": "d83faf938e32869c1da03ee37be7405e14140a58",
}


def program(repo):
    def git(*args):
        return subprocess.check_output(["git", "-C", str(repo), *args]).decode()
    src = {}
    for name, blob in BLOBS.items():
        key = f"{PIN}:src/{name}.go"
        if git("rev-parse", key).strip() != blob:
            raise ValueError("Reference blob mismatch: " + name)
        src[name] = git("show", key).splitlines()
    def seg(name, first, last):
        return "\n".join(src[name][first-1:last]) + "\n"
    def c(a, z): return seg("char", a, z)
    def b(a, z): return seg("bytecode", a, z)
    def co(a, z): return seg("compiler", a, z)
    # Detached bodies invoke ordinary upstream code on small explicit adapters.
    # Whole methods retained whenever possible. All ranges tied to immutable blobs.
    return (STUBS + c(138,148) + b(18,29) + b(230,237) + c(3534,3537)
        + c(7266,7323) + c(7779,7828) + c(8506,8513)
        + "func birth(c,h *Char,pt PosType,pos [3]float32,facing int32){\n"
        + c(7230,7234) + "}\n"
        + b(16921,16930) + b(16932,16961)
        + "func header(c *CharCompiler,is IniSection,sbc *StateBytecode)error{\n"
        + co(6958,7021) + "return nil}\n"
        + c(7012,7014) + c(7076,7084)
        + "func(c *Char)stateChange1(no int32,pn int)bool{\n"
        + c(6824,6826) + "c.lastOwner=pn; c.ss.sb=lookup(pn,no);\n" + c(6925,6927)
        + c(6958,6980) + c(6981,7010) + c(6746,6760)
        + c(9220,9255) + c(9338,9364)
        + b(6330,6407) + b(10340,10360) + c(10269,10313)
        + "func pos(c,oc *Char,op int)float32{switch op{\n"
        + b(2655,2658) + "}; return sys.bcStack.value}\n"
        + TESTS)


STUBS = r'''package main
import ("fmt";"math";"errors";"strings")
type IniSection map[string]string
type CharCompiler struct{}
func (*CharCompiler)stateParam(is IniSection,k string,_ bool,f func(string)error)error{
 if v,ok:=is[k];ok{return f(v)};return nil}
var Error=errors.New
type stateDef struct{}
func(stateDef)Run(c *Char){}
type StateBlock struct{}
func newStateBlock()*StateBlock{return &StateBlock{}}
type StateBytecode struct{stateType,physics StateType; moveType MoveType;playerNo int;cb func(*Char)bool;stateDef stateDef;block StateBlock}
type StateState struct{prevStateType,stateType,physics StateType;prevMoveType,moveType MoveType;storeMoveType bool;no,prevno,time int32;sb *StateBytecode}
type Char struct{pos,oldPos,interPos,vel,bindPos,bindPosAdd [3]float32;facing,bindFacing,localscl,groundLevel,platformPosY float32;
 ss StateState;juggle,bindToId int32;playerNo,lastOwner,helperIndex,animNo,minus,hitstop,id int;stchtmp bool;ver versions;other *Char; pushed bool;ghv struct{xoff,yoff,zoff float32}}
type explod struct{ownerId int;removeonchangestate bool}
func (*explod)flagForRemoval(){}
type soundChannel struct{stopOnChangeState bool}
func (*soundChannel)Reset(){}
type versions struct{ikemenver,mugenver [2]int}
type BytecodeValue struct{f float32;valid bool}
func BytecodeUndefined()BytecodeValue{return BytecodeValue{}}
func BytecodeFloat(x float32)BytecodeValue{return BytecodeValue{x,true}}
const(SCF_ctrl=iota;ASF_nofacep2;ASF_noautoturn;MaxLoop=2500)
func(*Char)scf(f int)bool{return false}
func(*Char)asf(f int)bool{return false}
func(c *Char)stWgi()*versions{return &c.ver}
func(*World)roundState()int{return 2}
func(c *Char)hitPause()bool{return c.hitstop>0}
func(*Char)setCtrl(b bool){}
func(c *Char)changeAnim(n int32,p int,a int32,fx string){c.animNo=int(n)}
func(*Char)getOwnChannels(n int)[]*soundChannel{return nil}
func(c *Char)shouldFaceP2()bool{return c.other!=nil&&(c.other.pos[0]-c.pos[0])*c.facing<0}
var corpus=map[[2]int]*StateBytecode{}
func lookup(pn int,n int32)*StateBytecode{ k:=[2]int{pn,int(n)};s,ok:=corpus[k];if !ok{panic(fmt.Sprintf("unregistered synthetic fixture target %v",k))};return s }
func(s *StateBytecode)run(c *Char)bool{if s.cb!=nil{return s.cb(c)};return false}
type World struct{stage struct{autoturn bool};explods [16][]*explod;changeStateNest int;workingState *StateBytecode;charList struct{enemyNearChanged bool};cam struct{Pos [2]float32};bcStack Stack}
type Stack struct{value float32}
func(s *Stack)PushF(f float32){s.value=f}
const(OC_pos_x=iota;OC_pos_y)
var sys World
func (*World)playerID(id int32)*Char{return nil}
func (*Char)isPlayerType()bool{return false}
func (*Char)enemyNearP2Clear(){}
func(c *Char)p2()*Char{return c.other}
func(*Char)leftEdge()float32{return -150}
func(*Char)rightEdge()float32{return 150}
func(c *Char)addZ(z float32){c.setPosZ(c.pos[2]+z,false)}
func Abs(x float32)float32{return float32(math.Abs(float64(x)))}
func Max(x,y int32)int32{if x>y{return x};return y}
type BytecodeExp float32
func(v BytecodeExp)evalF(c *Char)float32{return float32(v)}
type arg struct{k byte;v BytecodeExp}
type StateControllerBase []arg
func(w StateControllerBase)run(c *Char,f func(byte,[]BytecodeExp)bool){for _,p:=range w{if !f(p.k,[]BytecodeExp{p.v}){break}}}
func getRedirectedChar(c *Char,_ StateControllerBase,_ byte,_ string)*Char{return c}
type turn StateControllerBase
'''
TESTS = r'''
var checks int
func ok(label string,b bool){if !b{panic(label)};checks++;fmt.Println("PASS",label)}
func eq(c *Char,x,y,f float32)bool{return c.pos[0]==x&&c.pos[1]==y&&c.facing==f}
func actor(x,y,f,s float32)*Char{return &Char{pos:[3]float32{x,y,0},facing:f,localscl:s,bindToId:-1}}
func newH(s float32)*Char{return actor(0,0,1,s)}
func main(){
 for _,k:=range [][2]int{{5,41},{1,0},{7,41},{5,24},{1,24}}{corpus[k]=newStateBytecode(k[0])}
 p:=actor(30,-4,1,1);h:=newH(1)
 birth(p,h,PT_P1,[3]float32{7,9999,0},1);ok("creator-relative offscreen Y",eq(h,37,9995,1))
 p.pos[0]=99;p.pos[1]=-80;ok("unbound birth does not follow creator",eq(h,37,9995,1))
 p=actor(-30,-4,-1,1);h=newH(1);birth(p,h,PT_P1,[3]float32{7,9999,0},1);ok("mirror",eq(h,-37,9995,-1))
 p=actor(30,-4,1,1);h=newH(1);birth(p,h,PT_P1,[3]float32{7,2,0},-1);ok("opposite facing does not reverse offset",eq(h,37,-2,-1))
 g:=newH(1);birth(h,g,PT_P1,[3]float32{8,5,0},1);ok("nested uses immediate creator position and facing",eq(g,29,3,-1))
 p=actor(22,-10,-1,2);h=newH(1);h.vel=[3]float32{1,2,3};birth(p,h,PT_P1,[3]float32{4,6,7},0)
 ok("local scale conversion",eq(h,40,-14,-1)&&h.pos[2]==7);ok("birth resets velocity",h.vel==[3]float32{})
 p.other=actor(-4,-7,-1,2);h=newH(1);birth(p,h,PT_P2,[3]float32{5,6,0},-1);ok("P2 uses counterpart local scale and facing",eq(h,-13,-8,1))
 h=newH(1);birth(p,h,PT_None,[3]float32{-10000,9999,0},-1);ok("unbound none has independent absolute source coordinates",eq(h,-10000,9999,-1))
 for _,item:=range []struct{name string;m IniSection;t StateType;mv MoveType;ph StateType}{
  {"all omitted",IniSection{},ST_S,MT_I,ST_N},{"all explicit U",IniSection{"type":"U","movetype":"U","physics":"U"},ST_A,MT_A,ST_A},
  {"only physics inherited",IniSection{"type":"C","movetype":"H","physics":"U"},ST_C,MT_H,ST_A},
  {"omission beside inheritance",IniSection{"type":"U","physics":"S"},ST_A,MT_I,ST_S},
 }{
  s:=newStateBytecode(3); err:=header(&CharCompiler{},item.m,s);h.ss.stateType=ST_A;h.ss.moveType=MT_A;h.ss.physics=ST_A;s.init(h)
  ok(item.name,err==nil&&h.ss.stateType==item.t&&h.ss.moveType==item.mv&&h.ss.physics==item.ph)
 }
 for _,fld:=range []string{"type","movetype","physics"}{ok("present blank "+fld,header(&CharCompiler{},IniSection{fld:""},newStateBytecode(0))!=nil)}
 h.playerNo=1;h.ss.sb=newStateBytecode(5);h.ss.no=32;h.ss.time=7
 h.changeState(41,-1,-1,"");ok("ChangeState selects executing program corpus and resets time",h.lastOwner==5&&h.ss.prevno==32&&h.ss.no==41&&h.ss.time==0)
 h.selfState(0,-1,-1,-1,"");ok("SelfState selects own corpus and keeps target zero",h.lastOwner==1&&h.ss.no==0&&h.ss.prevno==41)
 h.selfState(41,-1,7,-1,"");ok("explicit SelfState owner selection",h.lastOwner==7&&h.ss.no==41)
 h=actor(0,0,1,1);h.playerNo=1;h.ss.sb=newStateBytecode(5);h.ss.no=32;h.ss.time=7;h.ss.moveType=MT_A
 var seen []int32
 foreign:=lookup(5,24);foreign.stateType=ST_A;foreign.cb=func(ch *Char)bool{
  if ch.ss.stateType!=ST_A || ch.ss.time!=0 || ch.ss.prevno!=32 {panic("entry phase")}
  seen=append(seen,ch.ss.no);ch.selfState(0,-1,-1,-1,"");return true
 }
 own:=lookup(1,0);own.stateType=ST_U;own.cb=func(ch *Char)bool{
  if ch.ss.stateType!=ST_A || ch.ss.time!=0 || ch.ss.prevno!=24 {panic("nested entry phase")};seen=append(seen,ch.ss.no);return false
 }
 h.changeState(24,-1,-1,"");ok("same positive-phase cascades target time-zero callbacks, including authored 0",len(seen)==2&&seen[0]==24&&seen[1]==0&&h.lastOwner==1&&!h.stchtmp&&sys.changeStateNest==0)
 h.minus=-2;h.changeState(24,-1,-1,"");ok("negative-phase queues target without immediate entry callback",h.stchtmp&&len(seen)==2&&h.ss.time==0)
 h.hitstop=1;ok("own hitstop defers header initialization",!h.stateChange2()&&h.stchtmp)
 h.hitstop=0;ok("ordinary entry initializes once",h.stateChange2()&&!h.stateChange2()&&!h.stchtmp)
 h=actor(10,-6,-1,2);sys.cam.Pos[0]=80;h.groundLevel=3;h.platformPosY=-1
 posSet{{posSet_x,9},{posSet_y,-5}}.Run(h,nil)
 ok("PosSet uses camera center and ground/platform",eq(h,49,-3,-1))
 ok("same-tick position readback",pos(h,h,OC_pos_x)==9&&pos(h,h,OC_pos_y)==-5)
 root:=actor(43,0,1,4);other:=actor(2,0,-1,2)
 for _,cx:=range []float32{-53,0,111}{sys.cam.Pos[0]=cx;v:=pos(root,other,OC_pos_x)
  posSet{{posSet_x,BytecodeExp(v)}}.Run(other,nil); ok(fmt.Sprintf("root position get/set camera cancels at %v",cx),other.pos[0]*other.localscl==root.pos[0]*root.localscl)}
 sys.cam.Pos[0]=80
 posAdd{{posSet_x,2},{posSet_y,3}}.Run(h,nil)
 ok("PosAdd facing-relative X and source-positive Y",eq(h,47,0,-1)&&pos(h,h,OC_pos_x)==7&&pos(h,h,OC_pos_y)==-2)
 h.vel[0]=6;worldVelocity:=h.facing*h.vel[0]; turn{{turn_,0}}.Run(h,nil)
 ok("Turn changes facing and preserves world velocity",h.facing==1&&h.vel[0]==-6&&h.facing*h.vel[0]==worldVelocity)
 posAdd{{posSet_x,2}}.Run(h,nil);ok("next same-tick PosAdd observes new facing",h.pos[0]==49)
 h.other=actor(h.pos[0]-4,0,1,1);h.helperIndex=1;sys.stage.autoturn=true;h.autoTurn()
 ok("ordinary autoTurn excludes helper even when target behind",h.facing==1)
 h.helperIndex=0;h.autoTurn();ok("same circumstances allow root to turn",h.facing== -1)
 d:=actor(0,0,1,1);enemy:=actor(0,0,1,1);d.ver.mugenver[0]=1
 for _,q:=range []int{-7,-6,6,7}{enemy.pos[0]=float32(q)/65536; want:=enemy.pos[0];if q==6||q==-6{want=0}
  ok(fmt.Sprintf("modern horizontal distance raw %+d/65536",q),d.rdDistX(enemy,d)==BytecodeFloat(want))}
 enemy.pos[0]=0.875;enemy.pos[1]=-0.75;d.facing=-1;ok("modern facing-adjusted fractional X",d.rdDistX(enemy,d)==BytecodeFloat(-0.875))
 enemy.pos[1]=float32(6)/65536;ok("modern vertical fractional distance has no horizontal deadband",d.rdDistY(enemy,d)==BytecodeFloat(enemy.pos[1]))
 d.ver.mugenver[0]=0;enemy.pos[1]=-0.75;ok("legacy redirected distances truncate toward zero",d.rdDistX(enemy,d)==BytecodeFloat(0)&&d.rdDistY(enemy,d)==BytecodeFloat(0))
 enemy.pos[0]=1.25;enemy.pos[1]=-1.75;ok("legacy negative truncation is not floor",d.rdDistX(enemy,d)==BytecodeFloat(-1)&&d.rdDistY(enemy,d)==BytecodeFloat(-1))
 ok("missing distance is undefined",!d.rdDistX(nil,d).valid&&!d.rdDistY(nil,d).valid)
 enemy.pos[1]=-0.75;ok("plain legacy Pos Y does not truncate",pos(enemy,d,OC_pos_y)== -0.75)
 bt:=actor(12,-10,-1,2);h=newH(1);h.bindPos=[3]float32{3,4,0};h.bindFacing=1;h.bindToPlayer(bt)
 ok("bind applies scaled binder plus its facing-relative X",eq(h,21,-16,-1))
 h.bindPosAdd[0]=1;bt.pos[0]=20;bt.facing=1;h.bindFacing=-1;h.bindToPlayer(bt)
 ok("bind follows moved binder and opposite facing",eq(h,44,-16,-1))
 fmt.Printf("%d/%d pinned public-source spatial/state subprogram probes passed\n",checks,checks)
}
'''


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("repo", type=Path)
    ap.add_argument("--go", default="go")
    args = ap.parse_args()
    with tempfile.TemporaryDirectory() as tmp:
        path = Path(tmp) / "main.go"
        path.write_text(program(args.repo), encoding="utf-8")
        subprocess.run([args.go, "run", str(path)], check=True,
                       env={**os.environ, "GO111MODULE":"off", "GOTOOLCHAIN":"local",
                            "GOPROXY":"off", "CGO_ENABLED":"0"})


if __name__ == "__main__":
    main()
