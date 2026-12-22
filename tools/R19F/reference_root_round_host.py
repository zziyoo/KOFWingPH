"""Fixed-source reset/dispatch slice. Original test banks, slots and state callbacks only.
Real host loops, typed clears, back-up/restore, owner dispatch, run ordering and -4..current
phase selection. Character presentation, source-state programs and controller internals are
instrumented endpoints, not a full native game or a character conversion.
"""
import argparse, hashlib, subprocess
from pathlib import Path
from tempfile import TemporaryDirectory

def fixed(path, sha):
    data=path.read_bytes()
    assert hashlib.sha1(f'blob {len(data)}\0'.encode()+data).hexdigest()==sha
    return data.decode().splitlines()

def lines(data, a, b):
    return '\n'.join(data[a-1:b])+'\n'

def run(folder,go):
    s=fixed(folder/'system.go','3d1adce48d8ad64babb590fe865af41966612029')
    c=fixed(folder/'char.go','82c17cfd35a9a404979b97f0aa708b10a441e837')
    stubs=STUBS.replace('/* valid-target-state-timing */', lines(c,6824,6826)).replace('/* state-selection */', lines(c,6925,6925))
    pieces=[stubs,lines(s,7002,7051),lines(c,8444,8496),lines(c,6958,6979),
            lines(c,6981,7010),lines(c,7076,7084),lines(c,13949,14027),
            'func(s *System)resetRootPortion(){\n',lines(s,2529,2575),'}\n',
            lines(c,12434,12470),'}\n',CHECKS]
    with TemporaryDirectory() as d:
        src=Path(d)/'main.go';src.write_text(''.join(pieces))
        subprocess.run([go,'run',str(src)],check=True)

STUBS=r'''package main
import("fmt";"math";"sort";"slices";"reflect")
const(MaxLoop=100000; SCF_ctrl=1; SCF_disabled=2; CSF_destroy=4; ASF_runfirst=8; ASF_runlast=16; ASF_nofacep2=32; ST_S=1;ST_C=2;MT_I=0;MT_A=1)
type TypedValue=int
type Data struct{intpersistindex,floatpersistindex int32}
type PalList struct{}
func(PalList)ResetRemap(){}
type Info struct{data Data; states map[int32]*State; animTable struct{anims map[int32]*int};palettedata struct{palList PalList};palno int32;sff struct{header struct{Version [1]int}};ikemenver [2]int}
type System struct{chars [][]*Char; cgi []Info; reloadPreserveVars []bool;charVarsBackup map[int]CharVarBackup;roundsExisted [2]int32; changeStateNest int;explods [][]*Explod}
type Explod struct{ownerId int32;removeonchangestate bool};func(*Explod)flagForRemoval(){}
type Sound struct{stopOnChangeState bool};func(*Sound)Reset(){}
var sys System
type State struct{playerNo int;no int32}
type SS struct{no,prevno,time int32;moveType,stateType int;sb *State}
type Cmd struct{};func(Cmd)BufReset(){}
type Char struct{cnsvar map[int32]int32;cnsfvar map[int32]float32;mapArray map[string]TypedValue;playerNo,minus,helperIndex int; id int32;keyctrl [3]bool; flags int; pauseBool,hit,stchtmp,ctrl bool;anim int32;ss SS;cmd []Cmd}
type CharList struct{runOrder []*Char}
var trace []string;var checks int
func ck(b bool,what string){checks++;if !b{panic(what)}}
func(c *Char) note(x string){trace=append(trace,fmt.Sprintf("%d:%s",c.playerNo,x))}
func mark(x string)int{for i,v:=range trace{if v==x{return i}};return -1}
func (s *System)clearPlayerAssets(i int,_ bool){s.chars[i][0].note("clear")}
func(c *Char)gi()*Info{return &sys.cgi[c.playerNo]};func(c *Char)stWgi()*Info{return &sys.cgi[c.ss.sb.playerNo]}
func(c *Char) setCtrl(b bool){c.ctrl=b};func(c *Char)posReset(){};func(c *Char)clearState(){c.ss.stateType=ST_S;c.ss.moveType=MT_I}
func(c *Char) prepareNextRound(){c.note("prepare-round")}
func(c *Char) getPalfx()int{return 0};func(c *Char)remapPal(int,[2]int32,[2]int32){}
func(c *Char) hitPause()bool{return c.hit};func(c *Char)getOwnChannels(int)[]*Sound{return nil}
func(c *Char)csf(k int)bool{return c.flags&k!=0};func(c *Char)scf(k int)bool{if k==SCF_ctrl{return c.ctrl};return c.flags&k!=0};func(c *Char)asf(k int)bool{return c.flags&k!=0};func(c *Char)unsetASF(k int){c.flags &^= k}
func(c *Char)isPlayerType()bool{return c.helperIndex==0}
func(c *Char)warn()string{return ""};func(*System) appendToConsole(x string){panic(x)}
func Min(a,b int)int{return min(a,b)};func Max(a,b int32)int32{return max(a,b)}
func(c *Char)autoTurn(){};func(*System)roundState()int{return 0}
func(c *Char)changeAnim(a int32,_ int,_ int,_ string){c.anim=a}
func(c *Char)stateChange1(no int32,pn int)bool{
    // Observe the valid-target branch only: source 6824..26, 6895, 6925..26.
    /* valid-target-state-timing */
    sb,ok:=sys.cgi[pn].states[c.ss.no];if !ok{panic("fixture has no source target")}
    c.ss.sb=sb;/* state-selection */ c.note(fmt.Sprintf("select(%d,%d)",pn,no));return true
}
func(s *State)init(c *Char){c.note(fmt.Sprintf("init(%d)",s.no))}
func(s *State)run(c *Char)bool{c.note(fmt.Sprintf("run(%d)",s.no));return false}
func(cl *CharList)commandUpdate(){trace=append(trace,"command")}
func(c *Char)actionPrepare(){c.note("prepare-tick")}
func(c *Char)actionFinish(){c.minus=3}
func makeRoot(p int,id int32)*Char{
    a:=&Char{playerNo:p,id:id,cnsvar:map[int32]int32{},cnsfvar:map[int32]float32{},mapArray:map[string]int{},minus:3,ctrl:true,keyctrl:[3]bool{true,true,true},cmd:[]Cmd{{}}}
    g:=&sys.cgi[p];g.states=map[int32]*State{};for _,n:=range []int32{-4,-3,-2,-1,5900}{g.states[n]=&State{p,n}};a.ss.sb=g.states[5900];a.ss.time=99;v:=1;g.animTable.anims=map[int32]*int{91:&v,55:&v};if p==0{g.animTable.anims[0]=&v};return a
}
'''
CHECKS=r'''
func main() {
 thresholds:=[]int32{math.MinInt32,-1,0,1,9,30,60,math.MaxInt32}
 keys:=[]int32{-1,0,1,8,9,29,30,37,58,59,60,71,math.MaxInt32-1,math.MaxInt32}
 count:=0
 for i,iv:=range thresholds{for j,fv:=range thresholds{
  sys=System{chars:make([][]*Char,3),cgi:make([]Info,3),reloadPreserveVars:make([]bool,3),charVarsBackup:map[int]CharVarBackup{},explods:make([][]*Explod,3)}
  a,b:=makeRoot(0,90),makeRoot(1,30);spare:=makeRoot(2,125);spare.helperIndex=1;sys.chars[0]=[]*Char{a,spare};sys.chars[1]=[]*Char{b};sys.roundsExisted=[2]int32{3,5}
  sys.cgi[0].data=Data{iv,fv};sys.cgi[1].data=Data{fv,iv}
  for seat,ch:=range []*Char{a,b}{
    ch.cnsvar[0]=int32(900+seat);ch.cnsvar[37]=int32(950+seat);ch.cnsfvar[1]=float32(900+seat)+0.25;ch.cnsfvar[37]=float32(950+seat)+0.25;ch.mapArray["saved"]=87
    if seat==0 && i%2==0{sys.saveCharVars(seat)}
    sys.reloadPreserveVars[seat]=seat==0 || j%2==0 // also flagged without snapshot
    for _,k:=range keys{ch.cnsvar[k]=int32(172+seat);ch.cnsfvar[k]=float32(209+seat)+0.25};ch.mapArray=map[string]int{"unsaved":12}
  }
  spare.cnsvar[0]=666;trace=nil;sys.resetRootPortion()
  ck(mark("0:prepare-round")<mark("1:prepare-round")&&mark("1:prepare-round")<mark("0:select(0,5900)")&&mark("0:select(0,5900)")<mark("1:select(1,5900)"),"separate native reset+entry passes")
  ck(!spare.stchtmp && spare.ss.time==99 && spare.cnsvar[0]==666,"helper was reset")
  for seat,ch:=range []*Char{a,b}{
    ck(!ch.ctrl && ch.ss.no==5900 && ch.ss.time==0 && ch.stchtmp && ch.ss.sb.playerNo==seat && mark(fmt.Sprintf("%d:run(5900)",seat))<0,"reset eagerly executed or selected wrong source")
    ck(ch.anim==[]int32{0,55}[seat],"wrong fallback animation")
    ck(!sys.reloadPreserveVars[seat] && len(sys.charVarsBackup)==0,"nonconsumed reload or backup")
    saved:=seat==0 && i%2==0
    ck((ch.mapArray["saved"]==87)==saved && (ch.mapArray["unsaved"]==12)!=saved,"map restore did not replace")
    for _,k:=range keys{for bank:=0;bank<2;bank++{
     th:=sys.cgi[seat].data.intpersistindex;if bank==1{th=sys.cgi[seat].data.floatpersistindex}
     // Mathematically independent predicate using an explicit int64 minimum rollover branch.
     cleared:=k>=0&&(th==math.MinInt32||int64(k)<int64(th));if th==math.MinInt32{cleared=true} // full-map fast path includes negative keys
     backed:=saved && (k==37||bank==0&&k==0||bank==1&&k==1)
     if bank==0{v,ok:=ch.cnsvar[k];ck(ok==(!cleared||backed),"int key membership");if backed{ck(v==int32(map[bool]int{true:900,false:950}[k==0]+seat),"wrong restored int")}else if ok{ck(v==int32(172+seat),"wrong surviving int")}}else{
      v,ok:=ch.cnsfvar[k];ck(ok==(!cleared||backed),"float key membership");if backed{ck(v==float32(map[bool]int{true:900,false:950}[k==1]+seat)+0.25,"wrong restored float")}else if ok{ck(v==float32(209+seat)+0.25,"wrong surviving float")}
     };count++
    }}
  }
  trace=nil;cl:=CharList{[]*Char{a,b}};cl.action()
  want:=[]string{"command","1:prepare-tick","0:prepare-tick","1:run(-4)","1:run(-3)","1:run(-2)","1:run(-1)","1:init(5900)","1:run(5900)","0:run(-4)","0:run(-3)","0:run(-2)","0:run(-1)","0:init(5900)","0:run(5900)"}
  ck(slices.Equal(trace,want),fmt.Sprint("first tick order ",trace))
  trace=nil;a.flags=ASF_runfirst;cl.action();ck(mark("0:run(5900)")<mark("1:run(5900)")&&mark("0:init(5900)")<0 && mark("1:init(5900)")<0,"next tick reinitialized or priority ignored")
 }}
 // Test the phase gate separate from ordinary reset (reset itself clears host pause).
 a:=sys.chars[0][0];a.pauseBool=true;a.selfState(5900,0,-1,0,"");trace=nil;a.actionRun()
 ck(reflect.DeepEqual(trace,[]string{"0:run(-4)"}) && a.stchtmp,"global pause erroneously flushed entry")
 a.pauseBool=false;a.minus=3;a.hit=true;trace=nil;a.actionRun();ck(mark("0:init(5900)")<0 && mark("0:run(5900)")>0&&a.stchtmp,"hitpause dispatch vs positive state init")
 a.hit=false;a.minus=3;trace=nil;a.actionRun();ck(mark("0:init(5900)")>0 && mark("0:run(5900)")>mark("0:init(5900)")&&!a.stchtmp,"pending entry not resolved")
 fmt.Printf("64 independently crossed threshold pairs; %d typed sparse-slot observations; %d assertions. Actual pinned host loops, backup consumption, owner selection and dispatch order; instrumentation is not gameplay.\n",count,checks)
}
'''
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True);p.add_argument('--go',default='go');a=p.parse_args();run(a.source,a.go)
