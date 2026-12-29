#!/usr/bin/env python3
"""Execute focused pinned Go source slices, not a full reference engine or renderer."""
import argparse
from pathlib import Path
import subprocess
import tempfile

from reference_helper_clock import PIN


def program(repo):
    def source(name, expected):
        key=f'{PIN}:src/{name}.go'
        def read(*args):
            return subprocess.check_output(['git','-C',str(repo),*args],text=True)
        if read('rev-parse',key).strip()!=expected:
            raise ValueError(f'wrong pinned source blob: {name}')
        lines=read('show',key).splitlines()
        return lambda a,b:'\n'.join(lines[a-1:b])+'\n'

    c=source('char','82c17cfd35a9a404979b97f0aa708b10a441e837')
    b=source('bytecode','f8e6981c11a59f191220192473ba185c3e5bb9f1')
    return (GO_TYPES + 'func palette(c,h *Char) {rp:=[2]int32{-1,0};\n'+c(7236,7248)+'}\n'
        +c(9718,9722)+'panic("explicit remap is outside the probe")}\n'
        +'func name(c *Char,op int) any {sys.bcStack.value=nil; switch op {\n'
        +b(3080,3081)+b(3726,3731)+b(4844,4845)+'};return sys.bcStack.value}\n'
        +c(13724,13737)+c(14003,14027)
        +'func run(c *Char,b *Block,ps []int32)bool{\n'+b(5199,5210)+'return false}\n'+GO_TESTS)


GO_TYPES = '''
package main
import "fmt"
const (OC_const_name=iota;OC_ex_helpername;OC_ex3_helpervar_ownpal)
type PalFX struct{remap []int;effect int}
func newPalFX()*PalFX{return &PalFX{}}
type PalList struct{}
func(PalList)GetPalMap()[]int{return []int{0,1,2}}
type Info struct{name string;palettedata struct{palList PalList}}
type Char struct{id,helperIndex,ignoreDarkenTime int;name string;ownpal bool;palfx *PalFX;data *Info;onRun func();paused bool}
func(c *Char)getPalfx()*PalFX{return c.palfx}
func(c *Char)gi()*Info{return c.data}
func(c *Char)hitPause()bool{return c.paused}
func(*Char)actionPrepare(){}
func(c *Char)actionRun(){if c.onRun!=nil{c.onRun()}}
func(*Char)actionFinish(){}
type CharList struct{idMap map[int]*Char;creationOrder,runOrder []*Char}
func(*CharList)updateRunOrder(){} // Roots already start in explicit fixture order.
func(*CharList)commandUpdate(){}
func Error(s string)string{return s}
type Stack struct{value any}
func(s *Stack)PushS(x string){s.value=x}
func(s *Stack)PushB(x bool){s.value=x}
func(s *Stack)Push(x any){s.value=x}
func BytecodeUndefined()any{return nil}
var sys struct{bcStack Stack}
type Controller interface{Run(*Char,[]int32)bool}
type StateBlock struct{}
func(*StateBlock)Run(*Char,[]int32)bool{return false}
type Block struct{ctrls []Controller;ctrlsIgnorehitpause bool}
type Fixture func()bool
func(f Fixture)Run(*Char,[]int32)bool{return f()}
'''

GO_TESTS = '''
var n int
func ok(label string,b bool){if !b{panic(label)};n++;fmt.Println("PASS",label)}
func main(){
 r:=&Char{id:1,name:"Def",data:&Info{name:"Def"},palfx:&PalFX{remap:[]int{2,0,1},effect:19},ignoreDarkenTime:8}
 h:=&Char{id:2,name:"Label",helperIndex:1,data:r.data,ownpal:true}
 ok("DEF name distinct from helper label",name(h,OC_const_name)=="Def" && name(h,OC_ex_helpername)=="Label")
 ok("HelperName undefined on roots",name(r,OC_ex_helpername)==nil)
 ok("ownpal independently observable",name(h,OC_ex3_helpervar_ownpal)==true)
 palette(r,h)
 ok("independent birth copies remap but not active effects",h.palfx!=r.palfx && h.palfx.remap[0]==2 && h.palfx.effect==0)
 r.palfx.remap[0]=1
 ok("later parent remap leaves independent object alone",h.palfx.remap[0]==2)
 shared:=&Char{id:3,helperIndex:2}
 palette(r,shared);r.palfx.effect=48
 ok("shared mode aliases palette and inherits darken time",shared.palfx==r.palfx && shared.palfx.effect==48 && shared.ignoreDarkenTime==8)
 r.palfx.remap=nil;palette(r,h);r.palfx.remap[2]=0
 ok("nil parent map is initialized and copied",h.palfx.remap[2]==2)
 list:=&CharList{idMap:make(map[int]*Char)}
 order:=""
 first:=Fixture(func()bool{order+="X";return false})
 spawn:=Fixture(func()bool{order+="S";list.add(h);return false})
 terminal:=Fixture(func()bool{order+="T";return true})
 unreachable:=Fixture(func()bool{order+="!";return false})
 h.onRun=func(){order+="H"}
 other:=&Char{id:4,onRun:func(){order+="2"}}
 r.onRun=func(){run(r,&Block{ctrls:[]Controller{first,spawn,terminal,unreachable}},nil)}
 list.add(r);list.add(other);list.action()
 ok("root controllers in order then newborn scheduled the same tick",order=="XST2H")
 order="";run(r,&Block{ctrls:[]Controller{terminal,spawn}},nil)
 ok("transition before creator prevents creation",order=="T")
 order="";r.paused=true
 run(r,&Block{ctrls:[]Controller{first}},nil)
 run(r,&Block{ctrls:[]Controller{terminal},ctrlsIgnorehitpause:true},nil)
 ok("hitpause suppresses ineligible controllers",order=="T")
 fmt.Printf("%d/10 reference expectations met\\n",n)
}
'''

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('repo',type=Path)
    parser.add_argument('--go',default='go')
    args=parser.parse_args()
    with tempfile.TemporaryDirectory() as temp:
        path=Path(temp)/'probe.go'
        path.write_text(program(args.repo),encoding='utf-8')
        subprocess.run([args.go,'run',str(path)],check=True)
