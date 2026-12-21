"""Reproduce selected pinned source methods for an ordered root bank and owned Explod count.
No asset or source character is embedded. The adapter supplies test conditions
and root/player identities; this is not a whole native-engine match.
"""
import argparse
import hashlib
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

from reference_helper_clock import BLOBS

def assembled(src):
    sources={}
    for name in ("char","bytecode","system"):
        raw=(src/(name+".go")).read_bytes()
        if hashlib.sha1(b"blob "+str(len(raw)).encode()+b"\0"+raw).hexdigest()!=BLOBS[name]:
            raise ValueError("Not pinned upstream source: "+name)
        sources[name]=raw.decode().splitlines()
    gate=sources["char"][12442].strip()
    if gate!="if !c.pauseBool {" or "c.gi().states[-2]" not in sources["char"][12453]:
        raise ValueError("Upstream root -2 outer gate changed")
    def part(n,a,b):return '\n'.join(sources[n][a-1:b])+'\n'
    def fn(name):
     rows=sources['char'];i=next(i for i,x in enumerate(rows) if x.startswith('func '+name));j=next(j for j in range(i+1,len(rows)) if rows[j]=='}');return '\n'.join(rows[i:j+1])+'\n'
    source="""package main
    import ("fmt";"math";"sort")
    const MaxLoop=1000
    func Min(a,b int)int{if a<b{return a};return b}
    type BytecodeValue struct{x int32;bad bool}
    func BytecodeUndefined()BytecodeValue{return BytecodeValue{0,true}}
    func BytecodeInt(v int32)BytecodeValue{return BytecodeValue{v,false}}
    func(b BytecodeValue)IsUndefined()bool{return b.bad}
    func(b BytecodeValue)ToI()int32{return b.x}
    type Char struct{id int32;playerNo int;cnsvar map[int32]int32;ownStop,pauseBool bool;hitStateChangeIdx,currentSctrlIndex int}
    func(c *Char)warn()string{return "test"}
    func(c *Char)hitPause()bool{return c.ownStop}
    type Version struct{ikemenver [2]int}
    func(c *Char)stWgi()*Version{return &Version{}}
    type Explod struct{id,ownerId int32}
    type CGI struct{data struct{intpersistindex int32}}
    type System struct{explods [][]*Explod;cgi []CGI}
    func(s *System)appendToConsole(x string){panic(x)}
    var sys System
    type Block struct{ignorehitpause bool;persistentIndex int}
    """
    for n in ['(c *Char) varGet(', '(c *Char) varSet(', '(c *Char) varRangeSet(', 'varRangeSetSub[', '(c *Char) numExplod(', '(c *Char) getMultipleExplods(', '(e *Explod) matchId(']:source+=fn(n)
    source+='func retained(s *System,i int,p []*Char){\n'+part('system',2538,2538)+'}\n'
    source+='func eligible(b *Block,c *Char)bool {\n'+part('bytecode',5060,5074)+part('bytecode',5087,5087)+'return true\n}\n'
    source+=r"""
    func main(){
     n:=0;ok:=func(name string,good bool){if !good{panic(name)};fmt.Println("PASS",name);n++}
     root:=&Char{id:10,playerNo:0,cnsvar:map[int32]int32{7:1,21:1},hitStateChangeIdx:-1}
     sibling:=&Char{id:11,playerNo:0,cnsvar:map[int32]int32{21:8},hitStateChangeIdx:-1}
     enemy:=&Char{id:31,playerNo:1,cnsvar:map[int32]int32{21:9},hitStateChangeIdx:-1}
     sys.cgi=make([]CGI,2);sys.cgi[0].data.intpersistindex=8
     retained(&sys,0,[]*Char{root}); ok("fresh-round lower slot reset",root.varGet(7).ToI()==0)
     ok("fresh-round high native slot retained",root.varGet(21).ToI()==1)
     ok("root birth did not reset other owner",sibling.varGet(21).ToI()==8 && enemy.varGet(21).ToI()==9)
     cursor:=func(condition bool){
         if root.pauseBool{return}
         if eligible(&Block{false,3},root){root.varSet(21,0)}
         if eligible(&Block{true,4},root)&&condition{root.varSet(21,1)}
     }
     cursor(true);ok("eligible zero then one",root.varGet(21).ToI()==1)
     cursor(false);ok("eligible zero and false guard",root.varGet(21).ToI()==0)
     root.ownStop=true;cursor(true);ok("hitpause grants second row only",root.varGet(21).ToI()==1)
     cursor(false);ok("hitpause false retains old one",root.varGet(21).ToI()==1)
     root.varSet(21,0);root.hitStateChangeIdx=4;cursor(true);ok("same-controller changestate exception does not assert",root.varGet(21).ToI()==0)
     root.hitStateChangeIdx=-1;root.ownStop=false;root.pauseBool=true;cursor(true);ok("whole-root pause is not ignorehitpause",root.varGet(21).ToI()==0)
     sys.explods=[][]*Explod{{{87,10},{87,11},{91,10},{-1,10}},{{87,31}}}
     count:=func(c *Char,id int32)int32{return c.numExplod(BytecodeInt(id)).ToI()}
     ok("same-slot root only",count(root,87)==1)
     ok("same-player helper is a separate Explod owner",count(sibling,87)==1 && count(sibling,91)==0)
     ok("other player pool independent",count(enemy,87)==1 && count(enemy,91)==0)
     ok("negative wildcard excludes dead effect", count(root,-1)==2)
     sys.explods[0]=append(sys.explods[0],&Explod{87,10});ok("exactly one stops when second effect arrives",count(root,87)==2 && count(sibling,87)==1)
     ok("undefined source ID not zero",root.numExplod(BytecodeUndefined()).IsUndefined())
     fmt.Printf("%d/%d native slice checks, no real character run\n",n,n)
    }
    """
    return source

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("src",type=Path)
    parser.add_argument("--go",default="go")
    args=parser.parse_args()
    with TemporaryDirectory() as out:
        probe=Path(out)/"probe.go"
        probe.write_text(assembled(args.src))
        subprocess.run([args.go,"run",str(probe)],check=True)
