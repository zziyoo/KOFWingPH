"""Pinned source order and isolated original RNG functions, not a native match."""
import json,sys,subprocess,tempfile,os
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/MugenImporter'),str(ROOT/'tools/Q94')]
from native_aabb import extract
from mugen_importer.opening_product import PINS,digest,rand
engine,go=map(Path,sys.argv[1:])
for key,h in PINS.items():assert digest((engine/key).read_bytes())==h
char=(engine/'src/char.go').read_text();bytecode=(engine/'src/bytecode.go').read_text()
init=extract(char,'(c *Char) init(')
new=extract(char,'(c *Char) newHelper()')
helper=extract(char,'(c *Char) helperInit(')
change=extract(char,'(c *Char) changeStateEx(')
prepare=extract(char,'(c *Char) actionPrepare()')
run=extract(char,'(c *Char) actionRun()')
add=extract(char,'(cl *CharList) add(')
action=extract(char,'(cl *CharList) action()')
count=extract(char,'(c *Char) numHelper(')
create=extract(bytecode,'(sc helper) Run(')
assert 'minus:       3' in init and 'c.initCnsVar()' in init and 'charList.add(h)' in new
assert 'c.cnsvar = make(map[int32]int32)' in extract(char,'(c *Char) initCnsVar()')
assert 'return BytecodeInt(0)' in extract(char,'(c *Char) varGet(')
assert '.sb.run(' not in extract(char,'(c *Char) prepareNextRound()')
assert new.index('h.helperId = 0')<new.index('c.children = append')<new.index('sys.charList.add(h)')
assert add.index('cl.runOrder = append')<add.index('cl.idMap[c.id] = c')
assert 'crun.newHelper()' in create and create.index('crun.newHelper()')<create.index('crun.helperInit(')
assert helper.index('h.changeStateEx(')<helper.index('h.actionPrepare()')
assert 'c.minus == 0' in change and change.index('c.minus == 0')<change.index('c.ss.sb.run(c)')
assert '.sb.run(' not in prepare and '.sb.run(' not in helper
assert action.index('cl.updateRunOrder()')<action.index('cl.commandUpdate()')<action.index('c.actionPrepare()')<action.index('c.actionRun()')
assert 'i < len(cl.runOrder)' in action
assert run.index('c.minus = -3')<run.index('c.minus = -2')<run.index('c.minus = -1')<run.index('c.ss.sb.run(c)')
assert 'h.csf(CSF_destroy)' in count and 'h.helperId == id' in count
assert 'case OC_random:\n\t\t\tsys.bcStack.PushI(Rand(0, 999))' in bytecode
common=(engine/'src/common.go').read_text();funcs='\n'.join(extract(common,n)for n in ('Btoi(','Random()','Rand(','RandI('))
program='''package main
import ("encoding/json";"os")
const IMax=int32(^uint32(0)>>1)
type System struct{randseed int32};var sys System
'''+funcs+'''
func main(){var seeds []int32;if err:=json.NewDecoder(os.Stdin).Decode(&seeds);err!=nil{panic(err)}
out:=[][4]int32{};for _,seed:=range seeds{sys.randseed=seed;a:=RandI(0,2);b:=Rand(0,999);c:=Rand(0,999);out=append(out,[4]int32{a,b,c,sys.randseed})};json.NewEncoder(os.Stdout).Encode(out)}
'''
seeds=[1,2,3,191702,2147483646]+[i*179 for i in range(1,1001)]
with tempfile.TemporaryDirectory() as td:
 p=Path(td)/'probe.go';p.write_text(program)
 r=subprocess.run([str(go.resolve()),'run',str(p)],input=json.dumps(seeds).encode(),capture_output=True,env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'})
 if r.returncode:raise RuntimeError(r.stderr.decode())
 out=json.loads(r.stdout)
for seed,x in zip(seeds,out):
 seed,a=rand(seed,0,2);seed,b=rand(seed,0,999);seed,c=rand(seed,0,999);assert x==[a,b,c,seed]
print(len(seeds),'native RNG triplets;',len(seeds)*3,'draws; static native constructor/list/actionRun ordering anchors verified')
