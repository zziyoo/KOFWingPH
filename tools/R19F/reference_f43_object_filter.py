"""Pinned Ikemen GO source methods, authored controller operands and frame schedule (not a full game)."""
import argparse,re,subprocess,tempfile
from pathlib import Path
from reference_winner_branch_lifetime import PIN,BLOBS

def build(repo):
    def source(name):
        ptr=f'{PIN}:src/{name}'
        run=lambda *a:subprocess.check_output(['git','-C',str(repo),*a],text=True).strip()
        assert run('rev-parse',ptr)==BLOBS[name]
        return run('show',ptr)
    co,bc,ch,cm=map(source,['compiler.go','bytecode.go','char.go','common.go'])
    def block(src,anchor,end):
        i=src.index(anchor);j=src.index(end,i)+len(end)
        return src[i:j]+'\n'
    result='''package main
import("fmt";"strings")
type Char struct{hitby [8]HitBy}
type BytecodeExp int32
func(e BytecodeExp)evalI(c *Char)int32{return int32(e)}
func(e BytecodeExp)evalB(c *Char)bool{return e!=0}
type entry struct{key byte;args []BytecodeExp}
type StateControllerBase []entry
func(s StateControllerBase)run(c *Char,fn func(byte,[]BytecodeExp)bool){for _,e:=range s{fn(e.key,e.args)}}
func evalAttr(e []BytecodeExp,_ *Char,_ bool)int32{return int32(e[0])}
func Max(a,b int32)int32{if a>b{return a};return b}
func Error(s string)error{return fmt.Errorf("%s",s)}
'''
    for src,anchor,end in [(bc,'type StateType int32','\n)'),(bc,'type AttackType int32','\n)'),
        (cm,'func SplitAndTrim(','\n}'),(co,'func attrMask(','\n}'),(ch,'type HitBy struct {','\n}'),
        (ch,'func (hb *HitBy) clear()','\n}'),(bc,'type hitBy StateControllerBase','\n)'),
        (bc,'func (sc hitBy) runSub(','\n}'),(ch,'func (c *Char) checkHitBySlot(','\n}'),
        (ch,'func (c *Char) checkHitByAllSlots(','\n}')]:result+=block(src,anchor,end)
    a=ch.index('// HitBy timers');end=ch.index('// HitOverride timers',a)
    timer=ch[ch.index('for i := range c.hitby {',a):end]
    assert 'if !c.hitPause() {' in ch[a-800:a]
    result+='func(c *Char)debit(){\n'+timer+'}\n'
    return result+r'''
func mask(s string,hd bool)int32{v,err:=attrMask(s,hd,true,nil);if err!=nil {panic(err)};return v}
func main(){
 n:=0
 for _,post:=range []string{"S","C","A","SC","SA","CA","SCA"}{
  for _,classes:=range []string{"",",NA",",SA",",HA",",NA,SA",",SA,HA"}{
   for _,live:=range []string{"S","C","A"}{for _,atk:=range []string{"NA","SA","HA"}{
    for duration:=1;duration<=4;duration++{
     c:=&Char{};hd:=mask("A,"+atk,true);actual:=mask(live,true);filter:=mask(post+classes,false);local:=-1
     for tick:=0;tick<12;tick++{
      if tick!=2 && tick!=3 && tick!=8{
       c.debit();local++
       if local==1{
        fields:=hitBy{{hitBy_slot,[]BytecodeExp{0}},{hitBy_attr,[]BytecodeExp{BytecodeExp(filter)}}}
        if duration!=1{fields=append(fields,entry{hitBy_time,[]BytecodeExp{BytecodeExp(duration)}})}
        fields.runSub(c,c,true)
       }
      }
      want:=!(local>=1 && local<1+duration && (strings.Contains(post,live)||strings.Contains(classes,atk)))
      got:=c.checkHitByAllSlots(0,123,hd,actual,-1,-1)
      if got!=want{panic(fmt.Sprintf("post=%s%v actual=%s %s t=%d",post,classes,live,atk,local))};n++
     }
    }
   }}
  }
 }
 fmt.Printf("%d/%d pinned F43 slot/attribute/local-clock observations\n",n,n)
}'''

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('reference',type=Path);p.add_argument('--go',default='go');a=p.parse_args()
    with tempfile.TemporaryDirectory() as t:
        f=Path(t)/'probe.go';f.write_text(build(a.reference))
        subprocess.run([a.go,'run',str(f)],check=True)
