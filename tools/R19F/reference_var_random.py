"""Execute pinned VarRandom.Run/RandI with literal operands in an authored host.

The host supplies parameter storage and an integer bank, not a native match.
Both source blobs are checked before extracting the actual implementation.
"""
import argparse
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
from reference_winner_integer_clocks import source


def run(src,go,out):
    common=source(src/'common.go','a741eab79603480e04b31b126971a21dcec71e7c')
    bytecode=source(src/'bytecode.go','f8e6981c11a59f191220192473ba185c3e5bb9f1')
    text='\n'.join(bytecode)
    controller=text[text.index('type varRandom StateControllerBase'):text.index('type gravity StateControllerBase')]
    program='''package main
import("encoding/json";"fmt")
type System struct{randseed int32};var sys System
func Btoi(b bool)int32{if b{return 1};return 0}
'''+ '\n'.join(common[24:63])+'''
type BytecodeExp struct{value int32;name string}
type Char struct{bank [60]int32;trace []string}
func(e BytecodeExp)evalI(c *Char)int32{c.trace=append(c.trace,e.name);return e.value}
func(c *Char)varSet(v,n int32){c.bank[v]=n}
type Param struct{id byte;exp []BytecodeExp}
type StateControllerBase []Param
func(sc StateControllerBase)run(c *Char,f func(byte,[]BytecodeExp)bool){for _,p:=range sc{if !f(p.id,p.exp){return}}}
func getRedirectedChar(c *Char,_ StateControllerBase,_ byte,_ string)*Char{return c}
'''+controller+'''
type Draw struct{Seed,Value int32}
type Case struct{Initial int32;Range []int32;Trace []string;Draws []Draw}
func main(){var cases []Case
ranges:=[][]int32{nil,{37},{-19},{0},{-13,19},{19,-13},{7,7},{-2147483648,2147483647},
 {2147483647,-2147483648},{-2147483648,0},{0,-2147483648},{0,2147483647},{2147483647,0},
 {-2147483648,-1},{-1,-2147483648},{-2147483648,-2147483648},{2147483647,2147483647}}
for _,seed:=range []int32{1,0,-1,-2147483648,2147483647,997}{for _,r:=range ranges{
 Srand(seed);c:=Char{};sc:=varRandom{{varRandom_v,[]BytecodeExp{{value:27,name:"v"}}}}
 if r!=nil{p:=Param{id:varRandom_range};for i,n:=range r{p.exp=append(p.exp,BytecodeExp{n,fmt.Sprint("range",i)})};sc=append(sc,p)}
 tc:=Case{Initial:seed,Range:r};for i:=0;i<256;i++{c.trace=nil;if sc.Run(&c,nil){panic("unexpected stop")}
   if i==0{tc.Trace=append(tc.Trace,c.trace...)};tc.Draws=append(tc.Draws,Draw{sys.randseed,c.bank[27]})}
 cases=append(cases,tc)}}
b,e:=json.Marshal(cases);if e!=nil{panic(e)};fmt.Print(string(b))}
'''
    with TemporaryDirectory() as tmp:
        path=Path(tmp)/'varrandom.go';path.write_text(program,encoding='utf-8')
        result=subprocess.run([go,'run',str(path)],capture_output=True,text=True)
        if result.returncode:raise RuntimeError(result.stderr)
    cases=json.loads(result.stdout)
    for c in cases:
        assert c['Trace']==['v',*('range'+str(i) for i in range(len(c['Range'] or [])))]
    out.parent.mkdir(parents=True,exist_ok=True)
    out.write_text(json.dumps({'commonBlob':'a741eab79603480e04b31b126971a21dcec71e7c',
        'controllerBlob':'f8e6981c11a59f191220192473ba185c3e5bb9f1','cases':cases}),encoding='utf-8')
    print(f'{len(cases)} literal VarRandom parameter cases, {sum(len(c["Draws"]) for c in cases)} pinned draws')


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True)
    p.add_argument('--go',default='go');p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();run(a.source,a.go,a.out)
