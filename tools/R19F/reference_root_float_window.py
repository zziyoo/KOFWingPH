"""Original sparse actor probes for the declared persistent root fvar window. Not the full engine."""
import argparse,hashlib,subprocess
from pathlib import Path
from tempfile import TemporaryDirectory
def fixed(f,h):
 b=f.read_bytes();assert hashlib.sha1(b'blob '+str(len(b)).encode()+b'\0'+b).hexdigest()==h;return b.decode().splitlines()
def cut(f,a,b):return '\n'.join(f[a-1:b])+'\n'
def go(folder,g):
 c=fixed(folder/'char.go','82c17cfd35a9a404979b97f0aa708b10a441e837');s=fixed(folder/'system.go','3d1adce48d8ad64babb590fe865af41966612029')
 b=fixed(folder/'bytecode.go','f8e6981c11a59f191220192473ba185c3e5bb9f1')
 assert b[11926].strip().startswith('last := int32(59)'); assert b[14].strip()=='MaxLoop = 2500'
 source=PRE+cut(c,8246,8251)+cut(c,8253,8279)+cut(c,8347,8365)+cut(c,8401,8413)+cut(c,8444,8496)
 source+='func(s *System)resetRoots(){for i,p:=range s.chars{\n'+cut(s,2538,2539)+'}}\n'+CHECK
 with TemporaryDirectory() as tmp:
  p=Path(tmp)/'main.go';p.write_text(source);subprocess.run([g,'run',str(p)],check=True)
PRE='''package main
import("fmt";"math";"sort")
type BytecodeValue struct{tag int;bits uint32}
func BytecodeFloat(x float32)BytecodeValue{return BytecodeValue{1,math.Float32bits(x)}}
func BytecodeInt(x int32)BytecodeValue{return BytecodeValue{0,uint32(x)}}
func BytecodeUndefined()BytecodeValue{return BytecodeValue{tag:-1}}
type Char struct{cnsvar,cnssysvar map[int32]int32;cnsfvar,cnssysfvar map[int32]float32}
type Data struct{intpersistindex,floatpersistindex int32};type Info struct{data Data}
type System struct{chars [][]*Char;cgi []Info;warnings int}
func(s *System)appendToConsole(string){s.warnings++};func(*Char)warn()string{return ""}
var sys System;const MaxLoop=2500
func Min(a,b int)int{return min(a,b)}
'''
CHECK='''
func main(){checks:=0;ck:=func(b bool){checks++;if !b{panic(fmt.Sprint("check ",checks))}}
 keys:=[]int32{0,29,30,38,39,40,41,58,59,60,61,777};thresholds:=[]int32{0,1,30,39,40,41,59,60,61,math.MaxInt32}
 for _,ft:= range thresholds{for _,it:=range []int32{9,40,60,math.MaxInt32}{
  a,b,h:=&Char{},&Char{},&Char{};for _,c:=range []*Char{a,b,h}{c.initCnsVar()};sys=System{chars:[][]*Char{{a,h},{b}},cgi:[]Info{{Data{it,ft}},{Data{ft,it}}}}
  for i,c:=range []*Char{a,b,h}{for _,k:=range keys{
   ck(c.fvarGet(k)==BytecodeFloat(0));ck(c.varGet(k)==BytecodeInt(0));ck(len(c.cnsfvar)==len(c.cnsvar))
   c.fvarSet(k,float32(50+i)+0.5);c.varSet(k,int32(100+i))
  }}
  sys.resetRoots()
  for i,c:=range []*Char{a,b,h}{for _,k:=range keys{
   ef,ei:=ft,it;if i==1{ef,ei=it,ft};wf,wi:=i==2||k>=ef,i==2||k>=ei;_,hasF:=c.cnsfvar[k];_,hasI:=c.cnsvar[k]
   ck(hasF==wf);ck(hasI==wi);f:=float32(0);if wf{f=float32(50+i)+0.5};n:=int32(0);if wi{n=int32(100+i)};ck(c.fvarGet(k)==BytecodeFloat(f));ck(c.varGet(k)==BytecodeInt(n))
  }}
 }}
 c:=&Char{};c.initCnsVar();ck(c.fvarGet(-1).tag==-1&&c.fvarSet(-1,1).tag==-1&&c.fvarAdd(-1,1).tag==-1);ck(sys.warnings==3)
 c.fvarSet(59,math.Float32frombits(0x80000000));ck(c.fvarGet(59).bits==0x80000000);ck(len(c.cnsfvar)==1);c.fvarRangeSet(0,59,0);ck(len(c.cnsfvar)==0 && c.fvarGet(59).bits==0)
 c.fvarSet(59,16777216);ck(c.fvarAdd(59,1)==BytecodeFloat(16777216));ck(c.fvarSet(60,0.25)==BytecodeFloat(0.25));ck(c.fvarSet(777,-0.5)==BytecodeFloat(-0.5));c.fvarRangeSet(0,59,6);ck(c.fvarGet(60)==BytecodeFloat(0.25)&&c.fvarGet(777)==BytecodeFloat(-0.5));ck(len(c.cnsfvar)==62)
 fmt.Printf("passed %d checks at 40 asymmetric two-seat root resets and 1 unaffected direct helper; sparse exact binary32, signed zero, negative, 39/40/59/60/61/777 and inclusive range boundaries.\\n",checks)
}
'''
if __name__=='__main__':
 a=argparse.ArgumentParser();a.add_argument('src',type=Path);a.add_argument('go');x=a.parse_args();go(x.src,x.go)
