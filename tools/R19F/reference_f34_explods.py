"""Execute fixed public Explod ownership, immediate deletion and pause code with owned host stubs."""
import argparse
from pathlib import Path
import subprocess
import tempfile

PIN='5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
BLOB='82c17cfd35a9a404979b97f0aa708b10a441e837'
HOST=r'''package main
import "fmt"
const IErr int32 = -2147483648
type Char struct {id int32; playerNo int; acttmp int}
type Animation struct{loopend bool}
type Explod struct {id,ownerId,supermovetime,pausemovetime,time,bindtime,removetime int32; ignorehitpause bool;anim *Animation}
type System struct {explods [2][]*Explod;supertime,pausetime int32;players map[int32]*Char}
var sys=&System{players:map[int32]*Char{}}
func(s *System)playerID(id int32)*Char{return s.players[id]}
func(e *Explod)parent()*Char{return sys.playerID(e.ownerId)}
func(s *System)explodPrune(seat int){out:=[]*Explod{};for _,e:=range s.explods[seat]{if e.id!=IErr{out=append(out,e)}};s.explods[seat]=out}
var count int
func check(ok bool){if !ok{panic(fmt.Sprintf("native Explod case %d",count+1))};count++}
func main(){
 a:=&Char{id:1};b:=&Char{id:2};sys.players[1]=a;sys.players[2]=b
 x:=&Explod{id:7,ownerId:1,ignorehitpause:true};y:=&Explod{id:7,ownerId:2,ignorehitpause:true}
 sys.explods[0]=[]*Explod{x,y}
 check(x.matchId(7,1)&&!x.matchId(7,2)&&x.matchId(-1,1)&&!x.matchId(8,1))
 a.removeExplod(7,-1);check(len(sys.explods[0])==1&&sys.explods[0][0]==y&&!x.matchId(7,1))
 delete(sys.players,2);check(y.matchId(7,2)&&!y.pauseStatus())
 sys.supertime=1;y.supermovetime=2;y.time=1;check(!y.pauseStatus());y.time=2;check(y.pauseStatus())
 y.supermovetime=-1;check(!y.pauseStatus());y.supermovetime=-3;check(y.pauseStatus())
 sys.supertime=0;sys.pausetime=1;y.pausemovetime=1;y.time=0;check(!y.pauseStatus());y.time=1;check(y.pauseStatus())
 sys.pausetime=0;sys.players[2]=b;b.acttmp=-1;y.ignorehitpause=false;check(y.pauseStatus())
 y.ignorehitpause=true;check(!y.pauseStatus());y.ignorehitpause=false;delete(sys.players,2);check(!y.pauseStatus())
 b.removeExplod(-1,-1);check(len(sys.explods[0])==0)
 e:=&Explod{id:8,ownerId:1,removetime:1,bindtime:2,anim:&Animation{}}
 nativeExpiry(e);check(e.matchId(8,1));nativeTimers(e);check(e.time==1&&e.bindtime==1)
 nativeExpiry(e);check(!e.matchId(8,1)&&e.anim==nil)
 e=&Explod{id:9,ownerId:1,removetime:-2,anim:&Animation{loopend:true}};nativeExpiry(e);check(e.anim==nil)
 fmt.Printf("%d/%d exact pinned Explod microcases (controlled host, no game rendering)\n",count,count)
}
'''

def program(repo):
    data=subprocess.check_output(['git','-C',str(repo),'show',f'{PIN}:src/char.go'])
    actual=subprocess.check_output(['git','hash-object','--stdin'],input=data).decode().strip()
    if actual!=BLOB:raise ValueError('wrong public Explod source blob')
    source=data.decode()
    def function(signature):
        start=source.index(signature)
        end=source.find('\nfunc ',start+1)
        # A function can be followed by comments before the next function.
        body=source[start:end if end>=0 else None]
        return body[:body.rfind('\n}')+2]+'\n'
    def block(start):
        opening=source.index('{',start);depth=1;end=opening+1
        while depth:
            if source[end]=='{':depth+=1
            elif source[end]=='}':depth-=1
            end+=1
        return source[start:end]
    expiry=block(source.index('if e.removetime >= 0 && e.time >= e.removetime'))
    timer=source.index('e.time++',source.index('func (e *Explod) update()'))
    bind=block(source.index('if e.bindtime > 0',timer))
    return (HOST+function('func (e *Explod) matchId(')+function('func (e *Explod) pauseStatus(')+function('func (c *Char) removeExplod(')
            +function('func (e *Explod) flagForRemoval(')+'func nativeExpiry(e *Explod){'+expiry+'}\n'
            +'func nativeTimers(e *Explod){'+source[timer:timer+len('e.time++')]+';'+bind+'}\n')

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('reference',type=Path);p.add_argument('--go',default='go')
    a=p.parse_args()
    with tempfile.TemporaryDirectory(prefix='newkof-f34-ref-') as directory:
        target=Path(directory)/'ref.go';target.write_text(program(a.reference),encoding='utf-8')
        subprocess.run([a.go,'run',str(target)],check=True)
