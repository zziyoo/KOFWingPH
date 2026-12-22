"""Probe pinned DEF-selected [Data] field-read expressions (pre-selected section, no authored files).
No game assets or source character execution. Empty and omitted fields are not synonyms.
"""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse,hashlib,subprocess

def probe(folder,go):
 def fixed(name,bid):
  d=(folder/name).read_bytes();assert hashlib.sha1(f'blob {len(d)}\0'.encode()+d).hexdigest()==bid
  return d.decode().splitlines()
 c=fixed('char.go','82c17cfd35a9a404979b97f0aa708b10a441e837')
 h=fixed('common.go','a741eab79603480e04b31b126971a21dcec71e7c')
 def span(f,a,b):return '\n'.join(f[a-1:b])+'\n'
 program='''package main
import("fmt";"math";"strings")
type IniSection map[string]string
type Data struct{intpersistindex,floatpersistindex int32};type CharInfo struct{data Data}
type System struct{};var sys System
func (System)appendToConsole(s string){};func LogMessage(s string,args ...any){}
const IErr=math.MinInt32;const IMax=math.MaxInt32
'''
 program+=span(h,191,225)+span(h,1102,1116)+'func parse(is IniSection) Data {gi:=CharInfo{};cd:=&gi.data\n'+span(c,345,346)+span(c,4412,4421)+'return gi.data}\n'
 program+='''func main(){type sample struct{present bool;value string;want int32}
 a:=[]sample{{false,"",math.MaxInt32},{true,"",0},{true," ",0},{true,",9",0},{true,"9,30",9},
 {true,"+09",9},{true,"9x",9},{true,"-1",-1},{true,"-0",0},{true,"-2147483648",math.MinInt32},
 {true,"2147483647",math.MaxInt32},{true,"2147483648",math.MaxInt32},{true,"-2147483649",math.MinInt32},{true,"invalid",0},{true,"30",30},{true,"37",37}}
 checks:=0;for _,i:=range a{for _,f:=range a{is:=IniSection{};if i.present{is["intpersistindex"]=i.value};if f.present{is["floatpersistindex"]=f.value};data:=parse(is)
 if data.intpersistindex!=i.want||data.floatpersistindex!=f.want{panic(fmt.Sprint(i,f,data))};checks++}}
 fmt.Printf("%d combinations / %d typed DEF-selected [Data] reads via pinned Atoi and ReadI32. Not an endorsement of permissive import.\\n",checks,2*checks)}'''
 with TemporaryDirectory() as tmp:
  f=Path(tmp)/'main.go';f.write_text(program);subprocess.run([go,'run',str(f)],check=True)
if __name__=='__main__':
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True);p.add_argument('--go',default='go');a=p.parse_args();probe(a.source,a.go)
