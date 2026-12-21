"""Run pinned upstream Go slices for per-tick global NoBarDisplay.

The adapter supplies source-authored trigger outcomes, not source-engine data
or a renderer. Source files are read from a user-supplied public src directory.
There is no network or dependency other than the Go standard library.
"""
import argparse
import hashlib
from pathlib import Path
import subprocess
import tempfile

from reference_helper_clock import BLOBS, PIN

FILES = {key: BLOBS[key] for key in ("char","system","bytecode")}
FILES.update(fightscreen="5e14907eecd104d2f4985967758b59977151647f",
             compiler_functions="59d2e42218b59e916875348ceba8140f5f42ae17")


def assembled(src):
    files = {}
    for name, expected in FILES.items():
        raw = (src/(name+".go")).read_bytes()
        identity=hashlib.sha1(b"blob "+str(len(raw)).encode()+b"\0"+raw).hexdigest()
        if identity!=expected:
            raise ValueError("Not pinned upstream source: "+name)
        files[name]=raw.decode().splitlines()
    def lines(name,start,end):
        return "\n".join(files[name][start-1:end])+"\n"
    if [line.strip() for line in lines("compiler_functions",168,169).splitlines()] != ['case "nobardisplay":',
            "sc.add(assertSpecial_flag_g, sc.i64ToExp(int64(GSF_nobardisplay)))"]:
        raise ValueError("NoBarDisplay compiler binding moved")
    # Rendering classification only; do not estimate GPU/Windows results here.
    if lines("fightscreen",5741,5741).strip()!="if !sys.gsf(GSF_nobardisplay) && fs.bars {" or lines("fightscreen",5919,5919)!="\t\t}\n":
        raise ValueError("Unexpected global HUD branch")
    protected=lines("fightscreen",5742,5918)
    outside=lines("fightscreen",5920,5944)
    for token in ("lifeBars","powerBars","guardBars","stunBars","faces","names","time.draw","winIcons","scores","winCounts"):
        if token not in protected or token in outside: raise ValueError("Unexpected bar predicate scope: "+token)
    for token in ("combos","actions","modes","round.draw"):
        if token in protected or token not in outside: raise ValueError("Unexpected independent HUD scope: "+token)
    c=lambda start,end:lines("char",start,end)
    b=lambda start,end:lines("bytecode",start,end)
    s=lambda start,end:lines("system",start,end)
    return (HOST+c(47,136)+c(5184,5194)+b(5545,5599)+s(2010,2020)+s(7182,7184)+
        "func tick(s *System){\n"+s(2892,2902)+"}\n"+
        "func prepare(c *Char){\n"+c(12220,12229)+"}\n"+
        "func eligible(b *Block,c *Char)bool{\n"+b(5069,5074)+b(5087,5087)+"return true}\n"+
        FIXTURE)


HOST = """
package main
import "fmt"
type Char struct {
    assertFlag AssertSpecialFlag; cmd *int; pauseBool,ownStop bool
    superMovetime,pauseMovetime int; seat int; local int
}
type Version struct {ikemenver [2]int}
func (*Char)stWgi()*Version{return &Version{}}
func(c *Char)hitPause()bool{return c.ownStop}
type Block struct{ignorehitpause bool}
type Screen struct{bars,on bool}
func(s Screen)visible()bool{return s.on}
type TickList struct{act func()}
func(s TickList)action(){if s.act!=nil{s.act()}}
type System struct{specialFlag GlobalSpecialFlag;supertime,pausetime int;fightScreen Screen;charList TickList}
var sys System
type BytecodeExp int64
func(x BytecodeExp)evalB(*Char)bool{return x!=0}
func(x BytecodeExp)evalI64(*Char)int64{return int64(x)}
type Param struct{id byte; v BytecodeExp}
type StateControllerBase []Param
func(s StateControllerBase)run(c *Char,f func(byte,[]BytecodeExp)bool){for _,p:=range s{if !f(p.id,[]BytecodeExp{p.v}){return}}}
func getRedirectedChar(c *Char,_ StateControllerBase,_ byte,_ string)*Char{return c}
"""

FIXTURE = """
func main(){
    // Each actor's authored condition is evaluated here; it is not the
    // upstream interpreter for Root/Var or an assertion about private data.
    var root [2]int
    one:=1
    a:=&Char{cmd:&one,seat:0}; b:=&Char{cmd:&one,seat:1}; n:=0
    ok:=func(label string, v bool){if !v{panic(label)};n++;fmt.Println("PASS",label)}
    row:=assertSpecial{{assertSpecial_flag_g,BytecodeExp(GSF_nobardisplay)}}
    activate:=func(c *Char,ihp bool){prepare(c);if !c.pauseBool && eligible(&Block{ihp},c) && root[c.seat]==1{row.Run(c,nil)}}
    active:=func()bool{return sys.gsf(GSF_nobardisplay)}
    sys.fightScreen=Screen{true,true}
    frame:=func(f func()){sys.charList.act=f;tick(&sys)}
    frame(func(){a.local=1;activate(a,true)})
    ok("own local value cannot substitute for the originating root fixture condition",!active())
    root[1]=1
    frame(func(){activate(a,true)})
    ok("other seat cannot satisfy this helper",!active())
    frame(func(){activate(a,true);activate(b,true);activate(a,true)})
    ok("later nonfiring row does not undo other seat's firing",active() && sys.shouldHideWithBars() && !a.asf(ASF_invisible) && !b.asf(ASF_invisible))
    frame(nil);ok("next ordinary tick drops an unasserted global bit",!active() && !sys.shouldHideWithBars())
    root[0]=1
    frame(func(){activate(a,true);root[0]=0})
    ok("post-row root change does not erase this tick's committed global effect",active())
    sys.pausetime=3;sys.setGSF(GSF_timerfreeze);root[0]=1
    frame(func(){activate(a,true)})
    ok("ordinary pause zero budget: expired HUD assertion despite ignorehitpause; timerfreeze independently retained",!active()&&sys.gsf(GSF_timerfreeze))
    a.pauseMovetime=1;frame(func(){activate(a,true)})
    ok("ordinary pause eligible object reasserts",active())
    sys.supertime=2;frame(func(){activate(a,true)})
    ok("superpause zero budget wins over positive ordinary budget; bit resets",!active())
    a.superMovetime=1;frame(func(){activate(a,true)})
    ok("eligible superpause helper can reassert",active())
    sys.supertime=0;sys.pausetime=0;a.ownStop=true
    frame(func(){activate(a,false)})
    ok("own hitpause suppresses ordinary controller",!active())
    frame(func(){activate(a,true)})
    ok("own hitpause executes ignorehitpause controller when eligible",active())
    frame(func(){activate(a,true);activate(b,true)});ok("two producers are one global OR bit",active())
    frame(nil);sys.fightScreen.bars=false;ok("independent player-side bar toggle retained",!active() && sys.shouldHideWithBars())
    sys.fightScreen.bars=true;sys.fightScreen.on=false;ok("independent visibility retained",sys.shouldHideWithBars())
    fmt.Printf("%d/%d pinned-clock probe checks; no full game or graphical test\\n",n,n)
}
"""

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("src",type=Path)
    parser.add_argument("--go",default="go")
    args=parser.parse_args()
    with tempfile.TemporaryDirectory() as temp:
        program=Path(temp)/"assertion.go"
        program.write_text(assembled(args.src))
        subprocess.run([args.go,"run",str(program)],check=True)
