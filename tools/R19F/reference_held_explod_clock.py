"""Run timing excerpts from two pinned public Ikemen GO files with an original host, not character assets."""
import argparse,hashlib,subprocess,tempfile
from pathlib import Path
PIN='5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
BLOBS={'char':'82c17cfd35a9a404979b97f0aa708b10a441e837','anim':'5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6'}
PREFIX=r'''package main
import "fmt"
const IErr int32=-2147483648
type AnimFrame struct{Time int32}
type Animation struct{frames []AnimFrame;loopstart,totaltime,looptime,prelooptime,curtime,curelem,curelemtime,loopcount int32;loopend,newframe bool}
type Explod struct{id,time,removetime int32;anim *Animation;pauseBool bool}
type System struct{eligible bool}
func (s *System)tickFrame()bool{return s.eligible}
var sys System
func makeAnim(d []int32)*Animation{a:=&Animation{};for _,t:=range d {a.frames=append(a.frames,AnimFrame{t})};'''
MIDDLE=r'''return a
}
'''
WRAP=r'''func newEffect(id int32,a *Animation)*Explod{return &Explod{id:id,anim:a,'''
POST=r'''if !e.pauseBool{e.time++;e.anim.Action()}
}
func main(){
 n:=0; check:=func(name string,ok bool){if !ok{panic(name)};fmt.Println("PASS",name);n++}
 // Original timing fixtures unrelated to the privately owned AIR.
 finite:=newEffect(55,makeAnim([]int32{2,3,1})); f:=finite.anim
 check("source default is -2",finite.removetime==-2)
 check("finite action has actual duration six",f.totaltime==6)
 for i:=0;i<5;i++{sys.eligible=i>0;finite.sample()}
 check("finite alive fully before last tick",!f.loopend && finite.id==55 && finite.time==5)
 sys.eligible=true;finite.sample();check("end becomes true before removal",f.loopend && finite.id==55)
 finite.sample();check("source removes active id on next effect update",finite.id==IErr && finite.anim==nil)
 held:=newEffect(71,makeAnim([]int32{3,2,-1})); h:=held.anim
 check("unbounded is native -1",h.totaltime==-1)
 for i:=0;i<7;i++{sys.eligible=i>0;held.sample()}
 check("infinite tail sits at final source element",h.curelem==2 && !h.loopend && held.id==71)
 for i:=0;i<407;i++{held.sample()}
 check("no synthetic loop or time-based expiration",h.curelem==2 && !h.loopend && held.id==71 && held.time==414)
 held.pauseBool=true;held.sample();check("held effect clock stays put",held.time==414 && h.curtime==414)
 held.flagForRemoval();check("explicit removal still wins",held.id==IErr && held.anim==nil)
 single:=newEffect(13,makeAnim([]int32{-1}));single.pauseBool=true
 for i:=0;i<60;i++{single.sample()};check("one-element terminal can be inactive without timing out",single.id==13 && single.time==0)
 single.pauseBool=false;single.sample();check("resuming does not advance missed ticks",single.id==13 && single.time==1 && single.anim.curelem==0)
 exp:=newEffect(28,makeAnim([]int32{1,-1}));exp.removetime=4
 for i:=0;i<4;i++{sys.eligible=i>0;exp.sample()};check("explicit finite lifetime overrides held anim",exp.id==28 && exp.time==4)
 sys.eligible=true;exp.sample();check("finite lifetime removed after its controller visibility",exp.id==IErr)
 fmt.Printf("%d/%d pinned native clock checks; not a private-source replay\n",n,n)
}
'''
def run(src,go):
    files={}
    for name,expected in BLOBS.items():
        raw=(src/(name+'.go')).read_bytes()
        if hashlib.sha1(b'blob '+str(len(raw)).encode()+b'\0'+raw).hexdigest()!=expected:
            raise ValueError('Not the pinned public source: '+name)
        files[name]=raw.decode().splitlines()
    def part(n,a,b):return '\n'.join(files[n][a-1:b])+'\n'
    def fn(n,name):
        rows=files[n];i=next(i for i,x in enumerate(rows) if x.startswith('func '+name))
        return part(n,i+1,next(j+1 for j in range(i+1,len(rows)) if rows[j]=='}'))
    code=PREFIX+'\n'+part('anim',441,463)+MIDDLE
    code+=''.join(fn('anim','(a *Animation) '+name+'(') for name in ['animSeek','curFrame','Action'])
    code+=part('anim',780,803)+'a.newframe=false\n}\n'
    code+=fn('char','(e *Explod) flagForRemoval(')+WRAP+'\n'+part('char',1888,1888)+'}}\n'
    code+='func(e *Explod) sample(){\n'+part('char',2140,2146)+POST
    with tempfile.TemporaryDirectory() as out:
        path=Path(out)/'main.go';path.write_text(code)
        subprocess.run([str(go),'run',str(path)],check=True)
if __name__=='__main__':
    a=argparse.ArgumentParser(description=__doc__);a.add_argument('--source',type=Path,required=True);a.add_argument('--go',type=Path,required=True)
    args=a.parse_args();run(args.source,args.go)
