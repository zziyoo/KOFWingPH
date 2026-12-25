"""Pinned native winner entry and grouped RNG checks, plus real CMD buffer outcome probes.
Inputs and state writes are modeled test fixtures. This never reads private fighters or claims a native match.
"""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse,subprocess
from reference_winner_integer_clocks import source
import reference_winner_branch_lifetime as history


def check(d,go,work):
    def take(name,sha):
        s=source(d/name,sha)
        return lambda a,b:'\n'.join(s[a-1:b])+'\n'
    src=take('system.go','3d1adce48d8ad64babb590fe865af41966612029')
    cm=take('common.go','a741eab79603480e04b31b126971a21dcec71e7c')
    bc=take('bytecode.go','f8e6981c11a59f191220192473ba185c3e5bb9f1')
    cc=take('compiler.go','d83faf938e32869c1da03ee37be7405e14140a58')
    ch=take('char.go','82c17cfd35a9a404979b97f0aa708b10a441e837')
    parts=['''package main
    import("fmt";"math")
    type Char struct{playerNo,teamside int;won,dead,fighting,stopped bool;states []int}
    type Sys struct{winTeam,winposetime int;chars [][]*Char;randseed int32;bcStack Stack}
    var sys Sys
    const SCF_over_alive=1
    func(c *Char)scf(int)bool{return c.won};func(c *Char)setSCF(int){c.won=true}
    func(c *Char)alive()bool{return !c.dead};func(c *Char)activelyFighting()bool{return c.fighting};func(c *Char)hitPause()bool{return c.stopped}
    func(c *Char)selfState(n,a,b,e int,lib string){if a!= -1||b!= -1||e!= -1||lib!=""{panic("foreign source")};c.states=append(c.states,n)}
    func Btoi(v bool)int32{if v{return 1};return 0}
    type OpCode byte
    const(OC_jz8 OpCode=iota+1;OC_jnz8;OC_jmp8;OC_pop;OC_random;OC_jz;fixHold;fixNoHold;fixResidue;fixConstant)
    type BytecodeExp []OpCode
    type V int32
    func(v V)ToB()bool{return v!=0};type Stack []V
    func(s *Stack)Top()*V{return &(*s)[len(*s)-1]};func(s *Stack)PushI(i int32){*s=append(*s,V(i))}
    func(s *Stack)Pop()V{v:=*s.Top();*s=(*s)[:len(*s)-1];return v}
    func(b *BytecodeExp)append(xs ...OpCode){*b=append(*b,xs...)}
    func(b *BytecodeExp)appendValue(v V){b.append(fixConstant,OpCode(v))}
    func(b *BytecodeExp)appendI32Op(op OpCode,x int32){panic("long-jump not in this fixture")}
    func BytecodeBool(v bool)V{return V(Btoi(v))}
    ''',ch(6612,6617),ch(5967,5972),cm(25,45),'func (s *Sys) poses(){\n',src(3497,3518),'}\n',
    '''func chain(trigger [][]BytecodeExp,triggerall []BytecodeExp)BytecodeExp{trexist:=make([]int,len(trigger));for i:=range trexist{trexist[i]=1}
    ''',cc(7405,7456),'return texp}\n',
    '''func run(be BytecodeExp,mask,row,n int)bool{sys.bcStack=Stack{};for i:=1;i<=len(be);i++{opc:=be[i-1];switch opc {
    case fixHold:sys.bcStack.PushI(Btoi(mask&(1<<row)!=0))
    case fixNoHold:sys.bcStack.PushI(Btoi(mask==0))
    case fixResidue:v:=sys.bcStack.Pop();sys.bcStack.PushI(Btoi(int(v)%n==row))
    case fixConstant:sys.bcStack.PushI(int32(be[i]));i++
    ''']
    parts+= [bc(2237,2248),bc(2484,2485),bc(2675,2676),'''
    default:panic(opc)}};return sys.bcStack.Pop().ToB()}
    func main(){
     counts:=0;for cause:=-1;cause<=1;cause++{for seat:=0;seat<2;seat++{for flags:=0;flags<16;flags++{for ticks:=-1;ticks<=1;ticks++{
     c:=&Char{playerNo:seat,teamside:seat,won:flags&1!=0,dead:flags&2!=0,fighting:flags&4==0,stopped:flags&8!=0}
     clone:=&Char{playerNo:seat,teamside:seat,fighting:true}
     sys.chars=[][]*Char{nil,{c,clone}};sys.winTeam=cause;sys.winposetime=ticks;sys.poses();sys.poses()
     if ticks<=0 && flags==0 {want:=170;if cause==seat{want=180}else if cause== -1{want=175};if len(c.states)!=1||c.states[0]!=want{panic("winner identity/once")}
     }else if len(c.states)!=0{panic("ineligible")};if len(clone.states)!=0{panic("helper capture")};counts++
     }}}}
     t:=chain([][]BytecodeExp{{{fixHold}},{{fixNoHold},{OC_random,fixResidue}}},nil)
     branches,unchanged,lastWrites:=0,0,0
     for n:=2;n<=4;n++{for mask:=0;mask<1<<n;mask++{for seed:=1;seed<90;seed++{for _,current:=range []int{-1,0,9}{
      var expect []int;Srand(int32(seed*331337));var matches int
      expectSlot:=current;for i:=0;i<n;i++{if mask&(1<<i)!=0 || mask==0 && int(Rand(0,999))%n==i{expect=append(expect,i);expectSlot=i}}
      next:=sys.randseed;Srand(int32(seed*331337));slot:=current;for i:=0;i<n;i++{if run(t,mask,i,n){matches++;slot=i}}
      if slot!=expectSlot||next!=sys.randseed||len(expect)!=matches{panic("wrong draws, prior value or last writer")};branches++;if matches==0{unchanged++};if matches>1{lastWrites++}
     }}}}
     if unchanged==0||lastWrites==0{panic("missing distinguishing cases")};fmt.Printf("%d pinned engine winner root dispatch cases; %d compiled trigger/VM cases including %d no-write and %d multi-write; host inputs are sampled predicate booleans, not an actual fighter run\\n",counts,branches,unchanged,lastWrites)
    }
    ''']
    p=work/'groups.go';p.write_text(''.join(parts));subprocess.run([go,'run',str(p)],check=True)
    texts={n:source(d/n,h) for n,h in history.BLOBS.items()}
    code=history.program_from_sources(texts).replace('func main() {','func oldBaseline() {')
    code+=r'''func main(){sys=&System{};sys.fightScreen.round.over_waittime=7
     phases:=[]struct{timer,pose,intro int32;post bool;open bool}{{240,-1,-8,false,true},{240,0,-8,false,false},{0,0,-8,false,false},{0,-1,-8,false,false},{0,-1,-8,true,true},{0,0,-8,true,true},{240,0,-8,true,true},{240,0,-2,false,true}}
     ns:=[]string{"lantern held","ocean held","orchid held","river held"}
     count:=0;for _,ph:=range phases{for before:=0;before<16;before++{for now:=0;now<16;now++{
      l:=&CommandList{Buffer:NewInputBuffer(),Names:map[string]int{}};for i,k:=range []CommandKey{CK_x,CK_a,CK_y,CK_b}{l.Names[ns[i]]=i;l.Commands=append(l.Commands,[]Command{makeCommand(ns[i],k,true)})}
      c:=&Char{keyctrl:[3]bool{true},cmd:[]*CommandList{l},hitStateChangeIdx:-1}
      sample4:=func(mask int){l.Buffer.updateInputTime(false,false,false,false,false,false,mask&2!=0,mask&8!=0,false,mask&1!=0,mask&4!=0,false,false,false,false,false)
     if c.inputWait(){l.BufReset()}else{l.Step(false,false,false,false,0)}}
     sys.curRoundTime,sys.winposetime,sys.intro=50,1,0
     sample4(before);sample4(before);sys.curRoundTime,sys.winposetime,sys.intro=ph.timer,ph.pose,ph.intro;if ph.post{c.special=ASF_postroundinput}
     sample4(now)
     for i:=0;i<4;i++{if c.command(0,i)!=(ph.open && now&(1<<i)!=0){panic("CMD reset or stale hold")}}
     count++
     }}};fmt.Printf("%d public four-hold CMD transition cases, real slash/dollar command objects/inputWait/BufReset/Step, with vs without postroundinput, no private character\n",count)}
    '''
    p=work/'commands.go';p.write_text(code);subprocess.run([go,'run',str(p)],check=True)

if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__);ap.add_argument('--source',type=Path,required=True);ap.add_argument('--go',default='go')
    args=ap.parse_args()
    with TemporaryDirectory() as td:check(args.source,args.go,Path(td))
