"""Extract pinned native command parser/buffer, feed named facts to source helper.

A focused physical-input kernel only: no native actor, controller declaration
beyond this original command set, negative dispatch, AI cheat, hitpause, or match.
"""
import json,sys,subprocess,tempfile,os,zipfile,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/MugenImporter'),str(ROOT/'tools/Q94')]
from native_aabb import extract
from mugen_importer.opening_product import PINS,digest
from mugen_importer.opening_command import source_body,ai_helper_tick
archive,product,engine,go=map(Path,sys.argv[1:])
wire=product.read_bytes();d=json.loads(wire);pin=digest(wire)
assert hashlib.sha256(archive.read_bytes()).hexdigest()==d['archive']
with zipfile.ZipFile(archive) as z:
 defs=[n for n in z.namelist()if n.lower().endswith('.def')];assert len(defs)==1
 info=z.read(defs[0]).decode('latin1').lower()
 assert 'mugenversion = 1.0' in info and 'ikemenversion' not in info
for key,h in PINS.items():assert digest((engine/key).read_bytes())==h
source=(engine/'src/input.go').read_text()
assert digest((engine/'src/input.go').read_bytes())==d['inputNative']
assert dict(d['defaults'])=={'command.time':'15','command.buffer.time':'1'}
assert all(k==v for k,v in d['remap'])
common=(engine/'src/common.go').read_text()
def struct(name):
 i=source.index('type '+name+' struct {')
 return source[i:source.index('\n}',i)+2]
types='\n'.join(struct(n)for n in ('CommandStepKey','CommandKeyRemap','InputReader','InputBuffer','CommandStep','Command','CommandList'))
start=source.index('type CommandKey byte')
types+='\n'+source[start:source.index('func (ck CommandStepKey)',start)]
funcs='\n'.join(extract(common,n)for n in ('Min[','Max[','Abs[','(e Error) Error()'))
funcs+='\n'+'\n'.join(extract(source,n)for n in ('(ck CommandStepKey) IsDirectionPress()','(ck CommandStepKey) IsDirectionRelease()',
    '(ck CommandStepKey) IsButtonPress()','(ck CommandStepKey) IsButtonRelease()','NewCommandKeyRemap()',
    '(ib *InputBuffer) updateInputTime(','(__ *InputBuffer) State(','(ib *InputBuffer) StateCharge(',
    '(cs *CommandStep) IsSingleDirection()','(cs *CommandStep) IsDirToButton(','(cs CommandStep) EqualSteps(','newCommand()',
    '(c *Command) ReadCommandSymbols(','(c *Command) AutoGreaterExpand()','(c *Command) ApplyBackwardCompatibility(',
    '(c *Command) GreaterCheckFail(','(c *Command) Clear(','(c *Command) Step(','(cl *CommandList) Add(',
    '(cl *CommandList) At(','(cl *CommandList) Get(','(cl *CommandList) GetState(','(cl *CommandList) ClearName(','(cl *CommandList) Step('))
program='''package main
import("encoding/json";"os";"fmt";"math";"strings")
type Error string
type System struct{}
var sys System
// Original compatibility routine only logs its warnings; capture/render is
// irrelevant to the command state. No matching behavior is replaced.
func (*System) appendToConsole(s string){}
func LogMessage(s string){}
'''+types+'\n'+funcs+'''
type Def struct{Name,Cmd string;Time,Buf int32}
type Frame struct{U,D,L,R,B,F,A,Bt,C,X,Y,Z,S bool}
type Query struct{Defs []Def;Paths [][]Frame}
func main(){var q Query;if err:=json.NewDecoder(os.Stdin).Decode(&q);err!=nil{panic(err)}
out:=[][][]string{};for _,p:=range q.Paths{b:=&InputBuffer{};cl:=&CommandList{Buffer:b,Names:make(map[string]int)}
for _,d:=range q.Defs{cm:=newCommand();cm.name=d.Name;cm.maxtime=d.Time;cm.maxsteptime=d.Time;cm.maxbuftime=d.Buf;cm.autogreater=true;cm.buffer_hitpause=true;cm.buffer_pauseend=true;cm.buffer_shared=true
if err:=cm.ReadCommandSymbols(d.Cmd,NewCommandKeyRemap());err!=nil{panic(err)};cm.ApplyBackwardCompatibility("Terry Bogard");cl.Add(*cm)}
path:=[][]string{};for _,f:=range p{b.updateInputTime(f.U,f.D,f.L,f.R,f.B,f.F,f.A,f.Bt,f.C,f.X,f.Y,f.Z,f.S,false,false,false);cl.Step(false,true,false,false,0);names:=[]string{};done:=make(map[string]bool);for _,dd:=range q.Defs{if !done[dd.Name]&&cl.GetState(dd.Name){done[dd.Name]=true;names=append(names,dd.Name)}};path=append(path,names)};out=append(out,path)};json.NewEncoder(os.Stdout).Encode(out)}
'''
defs=[]
for x in d['definitions']:
 v=dict(x['entries'])
 assert set(v)<={'name','command','time','buffer.time'},v.keys()
 defs.append(dict(Name=x['name'],Cmd=v['command'],Time=int(v.get('time',15)),Buf=int(v.get('buffer.time',1))))
# Opposite absolute facing, same relative inputs. Outside the original game,
# caller supplies post-SOCD/facing booleans, not a keyboard/controller driver.
def path(side):
 frames=[]
 def put(n=1,direction='',buttons=''):
  for _ in range(n):
   b='B'in direction;f='F'in direction
   frames.append(dict(U='U'in direction,D='D'in direction,B=b,F=f,L=b if side==1 else f,R=f if side==1 else b,
          A='a'in buttons,Bt='b'in buttons,C='c'in buttons,X='x'in buttons,Y='y'in buttons,Z='z'in buttons,S='s'in buttons))
 put();put(buttons='a');put(buttons='a');put();put(buttons='xy');put()
 put(31,'B');put(6);put(30,'DB');put(5)
 put(4,'D');put(1,'DF');put(1,'F','x');put(1,'F','x');put(5)
 put(4,'D');put(1,'DF');put(1,'F','y');put(5);return frames
paths=[path(1),path(2)]
with tempfile.TemporaryDirectory() as td:
 p=Path(td)/'probe.go';p.write_text(program)
 r=subprocess.run([str(go.resolve()),'run',str(p)],input=json.dumps(dict(Defs=defs,Paths=paths)).encode(),capture_output=True,
                  env={**os.environ,'GO111MODULE':'off','GOTOOLCHAIN':'local'})
 if r.returncode:raise RuntimeError(r.stderr.decode())
 results=json.loads(r.stdout)
assert results[0]==results[1]
assert {'a','AI','/command'}<=set(results[0][1])
assert 'a'not in results[0][2] and '/command'in results[0][2]
assert 'a'not in results[0][3] and '/command'not in results[0][3]
assert 'holdback'in results[0][6]
# Feed native physical command-list outputs into source helper body for each seat.
count=0;wave=0;counter=0;charge=0
for side,pathrows in enumerate(results,1):
 v=[0]*60;fv=[0.]*40;ai=0
 for i,names in enumerate(pathrows):
  q=source_body(d,d['commandBody'],v,fv,names,-40 if side==1 else 40,50 if side==1 else -50,0,0)
  v=q['vars'];fv=q['fvars'];count+=len(q['visits'])
  ai=ai_helper_tick(wire,pin,names,0,ai,0)['var59']
  if v[10]>0 or v[11]>0:wave+=1
  if fv[3]==16 or fv[6]==16:charge+=1
  if v[0]or v[1]or v[2]:counter+=1
 assert ai==-1
assert wave>0 and counter>0 and charge>0
print(len(results)*len(results[0]),'native physical kernel frames;',count,'original helper visits;',wave,'wave timer frames;',charge,'charge frames;',counter,'normal button timer frames; no native actor')
