"""Pinned native SFF/AIR finalization and time source (no character data, no full engine).
Read the two pinned upstream source blobs locally; only stubs and test inputs are authored here.
"""
import argparse, subprocess
from pathlib import Path
from tempfile import TemporaryDirectory
from reference_root_round_host import fixed, lines

def run(folder,go):
 a=fixed(folder/'anim.go','5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6')
 s=fixed(folder/'system.go','3d1adce48d8ad64babb590fe865af41966612029')
 src=PRE+lines(a,350,368)+AFTER_BODY+lines(a,1378,1416)+lines(s,1871,1883)+'func(s *System)tick(){\n'+lines(s,3228,3228)+'}\nfunc(s *System)runMatchReset(){\n'+lines(s,4031,4031)+'}\n'+CHECKS
 with TemporaryDirectory() as d:
  p=Path(d)/'probe.go';p.write_text(src); subprocess.run([go,'run',str(p)],check=True)
PRE='''package main
import("fmt";"strings";"strconv")
type Animation struct{copyAction,tag int32}
type AnimationTable struct{anims map[int32]*Animation}
type AnimCompiler struct{i int;lines []string}
type Conn struct{preMatchTime int32}
type System struct{netConnection,replayFile *Conn; matchTime,preMatchTime int32}
var sys System
func body(ac *AnimCompiler)(*Animation,error){a:=&Animation{copyAction:-1};
'''
AFTER_BODY='''
if line=="fixture-sprite" {a.tag=82}
};return a,nil}
'''
CHECKS='''
func main(){
 checks:=0;ck:=func(b bool,m string){checks++;if !b{panic(m)}}
 for _,tc:=range []struct{line string;has bool;tag int32}{
  {"fixture-sprite",true,82},{"cOpy Action 9902 ;yes",true,13},{"Copy Action 47285",false,0},{"Copy Action 0",false,0}}{
   a,e:=body(&AnimCompiler{lines:[]string{tc.line,"fixture-sprite"}});ck(e==nil,"parse")
   tab:=AnimationTable{map[int32]*Animation{0:a,1810:{copyAction:-1,tag:8},9902:{copyAction:-1,tag:13}}};tab.resolveCopyAction()
   first:=int32(1810);if tab.anims[0]!=nil{first=0}
   ck((first==0)==tc.has,"zero membership"); if tc.has{ck(tab.anims[0].tag==tc.tag,"wrong source for elements")}
 }
 for _,x:=range []struct{screen int32;n,r *Conn;want int32}{
  {7,nil,nil,7},{7,nil,&Conn{13},13},{7,&Conn{17},&Conn{13},17}}{
   sys=System{matchTime:312,preMatchTime:x.screen,netConnection:x.n,replayFile:x.r};sys.runMatchReset();ck(sys.gameTime()==x.want,"new match offset")
   for range 60 {sys.tick()};ck(sys.gameTime()==60+x.want,"elapsed host clock");ck(sys.gameTime()>=5,"second ordinary round first eligible source tick")
   sys.runMatchReset();ck(sys.gameTime()==x.want,"new match explicitly resets elapsed")
 }
 fmt.Printf("Native AIR body copy + resolution and match clock: %d checks passed; first AIR 0/0/1810/1810. clocks 67/73/77 after 60 match ticks.\u005cn",checks)
}
'''
if __name__=='__main__':
 ap=argparse.ArgumentParser();ap.add_argument('reference',type=Path);ap.add_argument('go');args=ap.parse_args();run(args.reference,args.go)
