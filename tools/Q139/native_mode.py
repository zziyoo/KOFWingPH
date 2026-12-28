"""Compile exact pinned isolated power, ID, count and slot-selection kernels."""
import os,sys,subprocess,tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/MugenImporter'),str(ROOT/'tools/Q94')]
from native_aabb import extract
from mugen_importer.opening_product import PINS,digest
engine,go=map(Path,sys.argv[1:])
for name,h in PINS.items():assert digest((engine/name).read_bytes())==h
char=(engine/'src/char.go').read_text()
compiler=(engine/'src/compiler.go').read_text()
bytecode=(engine/'src/bytecode.go').read_text()
# Actual negative CNS condition is essential: persistent=0 is ignored.
i=compiler.index('case "persistent":\n\t\t\t\t\tif c.stateNo >= 0')
j=compiler.index('case "ignorehitpause":',i)
persistent=compiler[i:j]
assert 'if c.stateNo >= 0' in persistent and 'math.MaxInt32' in persistent
assert 'persistent: 1, persistentIndex: -1' in bytecode
slot=extract(char,'(c *Char) newHelper()')
slot=slot[:slot.index('// Init default helper parameters')]+'return\n}'
assert 'helperIndex < 0' in slot and 'hidx) > sys.cfg.Config.HelperMax' in slot
assert 'c.helperIndex = -1' in extract(char,'(c *Char) destroy()')
assert 'c.setCSF(CSF_destroy)' in extract(char,'(c *Char) destroySelf(')
assert 'c.destroy()' in extract(char,'(cl *CharList) update()')
assert 'removeExplod(-1, -1)' in extract(char,'(c *Char) destroySelf(')
assert 'e.scale[0] = x' in extract(bytecode,'(sc modifyExplod) Run(')
assert 'removetime:        -2,' in char and 'scale:             [2]float32{1, 1},' in char
power='\n'.join(extract(char,n) for n in ('(c *Char) powerOwner()','(c *Char) getPower()'))
count=extract(char,'(c *Char) numHelper(')
match=extract(char,'(e *Explod) matchId(')
fx='\n'.join(extract(char,n) for n in ('(c *Char) getMultipleExplods(','(c *Char) numExplod(','(c *Char) removeExplod('))+'\n'+extract((engine/'src/system.go').read_text(),'(s *System) explodPrune(')
program='''package main
import ("fmt";"math";"strconv")
type StateBlock struct{persistent int}
type Compiler struct{stateNo int;block StateBlock}
func Atoi(s string) int {n,_:=strconv.Atoi(s);return n}
func persistent(stateNo int,data string) int {
 c:=Compiler{stateNo:stateNo,block:StateBlock{persistent:1}}
 switch "persistent" {'''+persistent+'''}; return c.block.persistent
}
type Char struct{teamside,playerNo,helperIndex int;power,helperId,id int32;destroyed bool}
const CSF_destroy=1
const IErr int32=-2147483648
func(c *Char) csf(_ int)bool{return c.destroyed}
func(c *Char) init(p,h int){*c=Char{playerNo:p,teamside:p,helperIndex:h}}
func(c *Char) warn()string{return ""}
func newChar(p,h int)*Char{c:=&Char{};c.init(p,h);return c}
type Explod struct {id,ownerId int32}
type BytecodeValue struct{v int32;undefined bool}
func(v BytecodeValue) IsUndefined()bool{return v.undefined}
func(v BytecodeValue) ToI()int32{return v.v}
func BytecodeUndefined()BytecodeValue{return BytecodeValue{undefined:true}}
func BytecodeInt(n int32)BytecodeValue{return BytecodeValue{v:n}}
type System struct{chars [][]*Char;explods [][]*Explod;cfg struct{Options struct{Team struct{PowerShare bool}};Config struct{HelperMax int32}}}
var sys System
func(s *System) appendToConsole(_ string){}
'''+power+'\n'+count+'\n'+match+'\n'+fx+'\n'+slot+'''
func check(ok bool){if !ok{panic("native isolated kernel mismatch")}}
func main(){
 check(persistent(-2,"0")==1);check(persistent(-1,"0")==1)
 check(persistent(7500,"0")==math.MaxInt32);check(persistent(7510,"129")==1)
 n:=0
 for _,limit:=range []int32{3,4,5,6}{
   for _,side:=range []int{0,1}{
     sys=System{};sys.cfg.Config.HelperMax=limit
     sys.chars=[][]*Char{{newChar(0,0)},{newChar(1,0)}}
     root:=sys.chars[side][0]; root.power=350+int32(side*1000)
     for i:=int32(1);i<=limit;i++{h:=root.newHelper();check(h!=nil&&int32(h.helperIndex)==i);h.helperId=100+i;check(h.getPower()==root.power)}
     check(root.newHelper()==nil)
     victim:=sys.chars[side][1];victim.destroyed=true
     check(root.numHelper(BytecodeInt(101)).ToI()==0)
     check(root.numHelper(BytecodeInt(0)).ToI()==limit-1)
     check(root.newHelper()==nil) // marked, not physically released
     victim.helperIndex=-1
     found:=root.newHelper();check(found==victim&&found.helperIndex==1&&!found.destroyed)
     found.helperId=7500
     check(root.numHelper(BytecodeInt(7500)).ToI()==1)
     check(sys.chars[1-side][0].numHelper(BytecodeInt(7500)).ToI()==0)
     check(root.numHelper(BytecodeUndefined()).IsUndefined())
     n++
   }
 }
 for _,p:=range []bool{false,true}{
  sys.cfg.Options.Team.PowerShare=p
  for i:=0;i<2;i++{root:=sys.chars[i][0];if len(sys.chars[i])<2{check(root.newHelper()!=nil)};h:=sys.chars[i][1];check(h.getPower()==root.getPower())}
 }
 e:=Explod{id:7512,ownerId:17}
 check(e.matchId(7512,17)&&e.matchId(-1,17)&&!e.matchId(-1,18)&&!e.matchId(7501,17))
 e.id=-1;check(!e.matchId(-1,17))
 // Distinct owners sharing one actual player Explod slice.
 a:=&Char{playerNo:0,id:17};b:=&Char{playerNo:0,id:18}
 sys.explods=[][]*Explod{{{id:7512,ownerId:17},{id:7500,ownerId:17},{id:7512,ownerId:18}},{{id:7512,ownerId:19}}}
 check(a.numExplod(BytecodeInt(7512)).ToI()==1&&b.numExplod(BytecodeInt(7512)).ToI()==1)
 check(len(a.getMultipleExplods(-1,-1,false))==2)
 a.removeExplod(-1,-1)
 check(a.numExplod(BytecodeInt(-1)).ToI()==0&&b.numExplod(BytecodeInt(7512)).ToI()==1&&len(sys.explods[1])==1)
 b.removeExplod(7500,-1);check(b.numExplod(BytecodeInt(7512)).ToI()==1)
 b.removeExplod(7512,-1);check(len(sys.explods[0])==0)
 fmt.Printf("%d dual-seat helper capacity/removal cases, exact negative CNS persistence, root-power and Explod owner-ID/count/prune kernels\\n",n)
}
'''
with tempfile.TemporaryDirectory() as td:
 p=Path(td)/'probe.go';p.write_text(program)
 r=subprocess.run([str(go.resolve()),'run',str(p)],capture_output=True,env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'})
 if r.returncode:raise RuntimeError(r.stderr.decode())
 print(r.stdout.decode().strip())
