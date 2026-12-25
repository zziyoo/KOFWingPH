"""Exercise public pinned VarRangeSet compiler, Run and integer/float storage functions on literal operands.
No character resources or game installation involved, and this is not a source character match.
"""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse, subprocess
from reference_winner_integer_clocks import source

def check(folder,go):
    compiler=source(folder/'compiler_functions.go','59d2e42218b59e916875348ceba8140f5f42ae17')
    byte=source(folder/'bytecode.go','f8e6981c11a59f191220192473ba185c3e5bb9f1')
    char=source(folder/'char.go','82c17cfd35a9a404979b97f0aa708b10a441e837')
    # Minimal literal AST storage, controller loop and supplied actor map; implementation slices are unmodified.
    parts=['''package main
import("fmt";"math";"sort";"strconv";"errors")
type IniSection map[string]string
type StateController interface{}
type CharCompiler struct{}
type Entry struct{k byte;v int32};type StateControllerBase []Entry;type BytecodeExp int32
const(VT_Int=0;VT_Float=1;MaxLoop=100000)
func Error(x string)error{return errors.New(x)}
func (c *CharCompiler) stateSec(s IniSection,f func()error)error{return f()}
func (c *CharCompiler) stateParam(s IniSection,k string,req bool,f func(string) error)error{if v,ok:=s[k];ok{return f(v)};if req{return errors.New(k)};return nil}
func (c *CharCompiler) paramValue(s IniSection,sc *StateControllerBase,k string,op byte,t,n int,req bool)error{return c.stateParam(s,k,req,func(v string)error{return c.scAdd(sc,op,v,t,1)})}
func(c *CharCompiler)scAdd(sc *StateControllerBase,op byte,v string,t,n int)error{a,e:=strconv.Atoi(v);if e!=nil{return e};*sc=append(*sc,Entry{op,int32(a)});return nil}
type Char struct{cnsvar map[int32]int32;cnsfvar map[int32]float32};type Sys struct{};var sys Sys;var other *Char
func getRedirectedChar(c *Char,s StateControllerBase,key byte,_ string)*Char{for _,e:=range s{if e.k==key{return other}};return c}
func(s StateControllerBase)run(c *Char,f func(byte,[]BytecodeExp)bool){for _,e:=range s{if !f(e.k,[]BytecodeExp{BytecodeExp(e.v)}){break}}}
func(v BytecodeExp)evalI(c *Char)int32{return int32(v)};func(v BytecodeExp)evalF(c *Char)float32{return float32(v)}
func Min(a,b int)int{if a<b{return a};return b};func(s Sys)appendToConsole(v string){panic(v)};func(c *Char)warn()string{return ""}
''','\n'.join(compiler[4091:4127]),'\n','\n'.join(byte[11909:11945]),'\n','\n'.join(char[8443:8496]),'''
func main(){
 var comp CharCompiler;tests:=0
 for _,which:=range []string{"value","fvalue"}{for _,redirect:=range []bool{false,true}{for _,span:=range [][2]int{{-11,-11},{0,0},{1,4},{5,8},{59,59},{60,61},{9,7},{-1,1}}{
  actor:=&Char{map[int32]int32{},map[int32]float32{}};other=&Char{map[int32]int32{},map[int32]float32{}}
  for i:=int32(0);i<62;i++{actor.cnsvar[i]=3;actor.cnsfvar[i]=4;other.cnsvar[i]=3;other.cnsfvar[i]=4}
  sec:=IniSection{which:"0"};a,b:=span[0],span[1];if a==-11{a,b=0,59}else{sec["first"]=strconv.Itoa(a);sec["last"]=strconv.Itoa(b)}
  if redirect{sec["redirectid"]="1"};var raw StateControllerBase;v,err:=comp.varRangeSet(sec,&raw);if err!=nil{panic(err)}
  v.(varRangeSet).Run(actor,nil)
  for id,ch:=range []*Char{actor,other}{for i:=0;i<62;i++{affected:=(id==1)==redirect && a>=0&&a<=i&&i<=b
   ei,ef:=int32(3),float32(4);if affected&&which=="value"{ei=0};if affected&&which=="fvalue"{ef=0}
   if ch.cnsvar[int32(i)]!=ei || ch.cnsfvar[int32(i)]!=ef{panic("typed range clobber")};tests++
  }}
 }}}
 fmt.Printf("%d complete dual-bank/actor observations (32 compiled range programs)\\n",tests)
}
''']
    with TemporaryDirectory() as d:
        out=Path(d)/'native.go';out.write_text(''.join(parts));subprocess.run([go,'run',str(out)],check=True)
if __name__=='__main__':
    ap=argparse.ArgumentParser();ap.add_argument('--source',required=True,type=Path);ap.add_argument('--go',default='go');args=ap.parse_args();check(args.source,args.go)
