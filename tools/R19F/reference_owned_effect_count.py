"""Compile pinned public count/owner/removal functions against original actors. No game assets."""
import argparse
import hashlib
import subprocess
import tempfile
from pathlib import Path
from reference_held_explod_clock import PIN
BLOBS={'char':'82c17cfd35a9a404979b97f0aa708b10a441e837','system':'3d1adce48d8ad64babb590fe865af41966612029','bytecode':'f8e6981c11a59f191220192473ba185c3e5bb9f1'}
PREFIX=r'''package main
import "fmt"
type Char struct{id int32;playerNo int}
type Explod struct{id,ownerId int32}
type System struct{explods [2][]*Explod}
var sys System
const IErr int32= -2147483648
type BytecodeValue struct{n int32;defined bool}
func(v BytecodeValue) IsUndefined()bool{return !v.defined}
func(v BytecodeValue)ToI()int32{return v.n}
func BytecodeUndefined()BytecodeValue{return BytecodeValue{}}
func BytecodeInt(n int32)BytecodeValue{return BytecodeValue{n,true}}
func (s *System)appendToConsole(msg string){panic(msg)}
func (c *Char)warn()string{return "unexpected: "}
'''
ORIGINAL=r'''func main(){n:=0;yes:=func(label string,b bool){if !b{panic(label)};n++;fmt.Println(label)};a:=Char{id:97,playerNo:0};b:=Char{id:119,playerNo:1};h:=Char{id:148,playerNo:0};h2:=Char{id:149,playerNo:0}
 spawn:=func(o Char,k int32)*Explod{e:=&Explod{id:k,ownerId:o.id};sys.explods[o.playerNo]=append(sys.explods[o.playerNo],e);return e};ct:=func(o Char,k int32)int32{return o.numExplod(BytecodeInt(k)).n}
 yes("missing is zero when actual owner is known",ct(a,19)==0);yes("invalid argument retains undefined",a.numExplod(BytecodeUndefined()).IsUndefined())
 e0:=spawn(a,19);yes("one counts exactly one",ct(a,19)==1);spawn(h,19);spawn(b,19);yes("other team and helper do not affect root",ct(a,19)==1);yes("helper has its own count",ct(h,19)==1);yes("same seat second instance no alias",ct(h2,19)==0)
 e1:=spawn(a,19);yes("same id second instance increments count",ct(a,19)==2);spawn(a,41);yes("wildcard counts three active root effects independently",ct(a,-1)==3);ys:=a.getMultipleExplods(19,-1,false);yes("iteration remains insertion order",len(ys)==2&&ys[0]==e0&&ys[1]==e1)
 h.removeExplod(-1,-1);yes("helper wildcard does not touch root or rival",ct(h,-1)==0&&ct(a,19)==2&&ct(b,19)==1)
 a.removeExplod(19,0);yes("same phase indexed removal reduces exact count",ct(a,19)==1&&a.getMultipleExplods(19,0,false)[0]==e1)
 spawn(h,19);a.removeExplod(19,-1);yes("remove all own id keeps own other id and helper",ct(a,19)==0&&ct(a,41)==1&&ct(h,19)==1)
 e2:=spawn(a,19);e2.id=IErr;yes("invalid effect excluded before storage prune",ct(a,19)==0);a.removeExplod(-1,-1);yes("own all-ID cleanup isolated",ct(a,-1)==0&&ct(h,-1)==1&&ct(b,-1)==1)
 fmt.Printf("%d/%d native own-effect count and removal checks; generated host, not a full match\n",n,n)}
'''
def run(src,go):
    print('pinned public reference '+PIN,flush=True)
    files={}
    for mod,expected in BLOBS.items():
        raw=(src/(mod+'.go')).read_bytes()
        if hashlib.sha1(b'blob '+str(len(raw)).encode()+b'\0'+raw).hexdigest()!=expected:
            raise ValueError('Wrong public reference blob: '+mod)
        files[mod]=raw.decode().splitlines()
    native='\n'.join(files['bytecode'])
    if 'case OC_numexplod:\n\t\t\t*sys.bcStack.Top() = c.numExplod(*sys.bcStack.Top())' not in native:
        raise ValueError('Missing actual trigger dispatch')
    s='\n'.join(files['system'])
    if not s.index('s.charList.action()') < s.index('s.explodUpdate()'):raise ValueError('Unexpected native action/update order')
    code=PREFIX
    for mod,name in [('char','(e *Explod) matchId('),('char','(c *Char) getMultipleExplods('),('char','(c *Char) numExplod('),('char','(c *Char) removeExplod('),('system','(s *System) explodPrune(')]:
        lines=files[mod];i=next(i for i,l in enumerate(lines) if l.startswith('func '+name))
        j=next(j for j in range(i+1,len(lines)) if lines[j]=='}');code+='\n'.join(lines[i:j+1])+'\n'
    with tempfile.TemporaryDirectory() as out:
        path=Path(out)/'main.go';path.write_text(code+ORIGINAL);subprocess.run([str(go),'run',str(path)],check=True)
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True);p.add_argument('--go',type=Path,required=True)
    a=p.parse_args();run(a.source,a.go)
