from pathlib import Path
import hashlib,subprocess,argparse
a=argparse.ArgumentParser(description="Pinned source VarRangeSet execution and typed actor side ages");a.add_argument("--source",required=True,type=Path);a.add_argument("--go",default="go");args=a.parse_args()
from tempfile import TemporaryDirectory
def blob(name,sha):
 b=(args.source/name).read_bytes()
 assert hashlib.sha1(b'blob '+str(len(b)).encode()+b'\0'+b).hexdigest()==sha
 return b.decode().splitlines()
c=blob('char.go','82c17cfd35a9a404979b97f0aa708b10a441e837');b=blob('bytecode.go','f8e6981c11a59f191220192473ba185c3e5bb9f1')
s="""package main
import ("fmt";"sort";"math";"reflect")
type StateControllerBase []struct{k byte; e BytecodeExp}
type BytecodeExp struct{k string; n float64}
type Char struct{cnsvar map[int32]int32; cnsfvar map[int32]float32; teamside,playerNo int}
type Sys struct{roundNo int32;roundsExisted [2]int32}
var sys Sys; var seq []string; const MaxLoop=PROVED_MAX_LOOP
func getRedirectedChar(c *Char,_ StateControllerBase,_ byte,_ string)*Char{return c}
func (v BytecodeExp) evalI(c *Char) int32 {seq=append(seq,v.k+"I");return int32(v.n)}
func (v BytecodeExp) evalF(c *Char) float32 {seq=append(seq,v.k+"F");return float32(v.n)}
func(s StateControllerBase) run(c *Char,f func(byte,[]BytecodeExp)bool){for _,r:= range s{if !f(r.k,[]BytecodeExp{r.e}){break}}}
func(c *Char)warn()string{return ""};func(Sys)appendToConsole(s string) {panic(s)}
func Min(a,b int)int{if a<b{return a};return b}
"""
assert b[14].strip()=='MaxLoop = 2500'
s=s.replace('PROVED_MAX_LOOP',b[14].split('=')[1].strip())
s+='\n'.join(b[11909:11945])+'\n'+'\n'.join(c[8443:8496])+'\n'+'\n'.join(c[6352:6358])+'\n'
s+="""
func ck(b bool){if !b{panic("check")}}
func main(){
 cases:=0;reads:=0;for _,fb:=range []bool{false,true}{for _,rg:=range [][2]int{{-99,-99},{-1,4},{5,4},{8,8},{59,60},{61,62},{0,59}}{for _,x:=range []float64{0,-9,3.75,16777217}{
  a:= &Char{cnsvar:map[int32]int32{},cnsfvar:map[int32]float32{}}
  for i:=int32(0);i<=63;i++ {a.cnsvar[i]=77;a.cnsfvar[i]=98}
  r:=varRangeSet{};exp:=[]string{};lo,hi:=rg[0],rg[1];if lo == -99{lo,hi=0,59}else{r=append(r,struct{k byte;e BytecodeExp}{varRangeSet_first,BytecodeExp{"first",float64(lo)}},struct{k byte;e BytecodeExp}{varRangeSet_last,BytecodeExp{"last",float64(hi)}});exp=append(exp,"firstI","lastI")}
  k:=byte(varRangeSet_value);tag:="valueI";if fb{k=varRangeSet_fvalue;tag="valueF"};r=append(r,struct{k byte;e BytecodeExp}{k,BytecodeExp{"value",x}})
  seq=nil;r.Run(a,nil);exp=append(exp,tag);ck(reflect.DeepEqual(seq,exp))
  for i:=0;i<=63;i++{w:=lo>=0 && lo<=i && i<=hi; iv:=int32(77);fv:=float32(98);if w&&fb{fv=float32(x)};if w&&!fb{iv=int32(x)};ck(a.cnsvar[int32(i)]==iv && a.cnsfvar[int32(i)]==fv);if x==0 && w{if fb{_,ok:=a.cnsfvar[int32(i)];ck(!ok)}else{_,ok:=a.cnsvar[int32(i)];ck(!ok)}};reads++};cases++
 }}}
 sys.roundNo=8;sys.roundsExisted=[2]int32{3,5};actors:=0
 for _,side:=range []int{-1,0,1}{for _,p:=range []int{0,1,2,3,4,5}{w:=sys.roundsExisted[p&1];if side==-1{w=7};a:=Char{teamside:side,playerNo:p};ck(a.roundsExisted()==w);actors++}}
 fmt.Printf("ok: %d range controller cases; %d typed both-bank observations; %d asymmetric actor contexts. value is evaluated once even on invalid interval.\\n",cases,reads,actors)
}
"""
with TemporaryDirectory() as tmp:
 out=Path(tmp)/'native-ranges.go';out.write_text(s);subprocess.run([args.go,'run',str(out)],check=True)
