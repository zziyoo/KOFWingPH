"""Execute the pinned native integer pow routine with a minimal integer-only host."""
import hashlib, os, pathlib, subprocess, sys, tempfile
root=pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root/'tools/MugenImporter'))
from mugen_importer.action_bank import ENGINE_FILES,_literal_integer_power
engine=pathlib.Path(sys.argv[1])
path=engine/'src/bytecode.go'
data=path.read_bytes().replace(b'\r\n',b'\n')
assert hashlib.sha256(data).hexdigest()==ENGINE_FILES['src/bytecode.go']
source=data.decode()
start=source.index('func (BytecodeExp) pow(')
end=source.index('\nfunc (BytecodeExp) mul(',start)
native=source[start:end]
host='''package main
import ("fmt"; "math")
type ValueType int32
const (VT_Float ValueType=1; VT_Int ValueType=2)
type BytecodeExp struct{}
type BytecodeValue struct {vtype ValueType; i int32}
func (v BytecodeValue) ToI() int32 {return v.i}
func (v BytecodeValue) ToF() float32 {return float32(v.i)}
func (v *BytecodeValue) SetI(i int32) {v.i=i}
func (v *BytecodeValue) SetF(f float32) {panic("float path outside integer probe")}
func Min(a,b int32) int32 {if a<b{return a};return b}
func Pow(a,b float32) float32 {panic("float path outside integer probe")}
type CharacterInfo struct{ ikemenver,mugenver [2]uint16 }
type System struct{cgi []CharacterInfo}
func (s *System) printBytecodeError(str string) {panic(str)}
var sys=System{[]CharacterInfo{{[2]uint16{0,0},[2]uint16{0,5}},{[2]uint16{0,0},[2]uint16{1,0}}}}
'''
main='''func main(){
 for version:=0;version<2;version++{
  for _, operands:=range [][2]int32{{2,0},{2,9},{2,31},{3,16},{5,8},{7,18},{0,0}} {
   v:=BytecodeValue{VT_Int,operands[0]}; BytecodeExp{}.pow(&v,BytecodeValue{VT_Int,operands[1]},version)
   fmt.Printf("%d %d %d %d\\n",version,operands[0],operands[1],v.ToI())
  }
 }
}
'''
with tempfile.TemporaryDirectory() as work:
    file=pathlib.Path(work)/'probe.go';file.write_text(host+native+main)
    env={**os.environ,'GOCACHE':os.environ.get('GOCACHE','/tmp/q307-go-cache'),'GOTOOLCHAIN':'local'}
    proc=subprocess.run([os.environ.get('GO_EXE','go'),'run',str(file)],env=env,capture_output=True,text=True)
    if proc.returncode:raise RuntimeError(proc.stderr)
    result=proc.stdout
for row in result.splitlines():
    version,base,exponent,native=map(int,row.split())
    assert native==_literal_integer_power(base,exponent,version==0),(row,'mismatch')
    print(row)
print('Pinned integer power body: 14 exact observations PASS')
