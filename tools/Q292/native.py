"""Independently execute the pinned original engine's CMD parser and clock.

Only platform-independent original input methods are extracted; the game,
audio, rendering and character controllers do not run in this probe.
"""
from pathlib import Path
from argparse import ArgumentParser
from hashlib import sha256
import json,random,subprocess,os
ROOT=Path(__file__).resolve().parents[2]
PIN='8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'

def build(engine,out):
    raw=(engine/'src/input.go').read_bytes().replace(b'\r\n',b'\n')
    if sha256(raw).hexdigest()!=PIN:raise ValueError('wrong native input source')
    text=raw.decode()
    def block(a,b):
        if text.count(a)!=1 or text.count(b)!=1:raise ValueError('native extraction boundary changed')
        return text[text.index(a):text.index(b)]
    pieces=[
        block('type CommandStepKey struct {','type ShortcutScript struct {'),
        block('type CommandKeyRemap struct {','type InputReader struct {'),
        block('type InputBuffer struct {','type AiInput struct {'),
        block('type CommandStep struct {','// Compiles a command string and adds it to this CommandList'),
        block('// Reset command when another command with the same name is completed','// Copy command lists from other players')]
    src=out/'native.go'
    src.write_text('''package main
import ("fmt";"math";"strings";"os";"encoding/json";"bufio";"crypto/sha256";"strconv")
func Min(v ...int32) int32 { a:=v[0];for _,x:=range v[1:] {if x<a {a=x}};return a }
func Max(v ...int32) int32 { a:=v[0];for _,x:=range v[1:] {if x>a {a=x}};return a }
func Abs(v int32) int32 {if v<0{return -v};return v}
func Error(s string) error {return fmt.Errorf("%s",s)}
type InputReader struct{}
func NewInputReader()*InputReader{return &InputReader{}}
func (i *InputReader) Reset(){}
type logger struct{}
func (l logger) appendToConsole(s string){}
var sys logger
func LogMessage(s string){}
'''+ '\n'.join(pieces)+HARNESS)
    exe=out/'native-cmd'
    subprocess.run(['go','build','-o',str(exe),str(src)],check=True)
    return exe

HARNESS=r'''
type Spec struct {Name,Raw string;Time,StepTime,RawBuffer int32;AutoGreater,Hitpause,PauseEnd,Shared bool;Steps []Step;Order []int}
type Key struct {Key string;Held,Release,Lenient bool;Charge int32}
type Step struct {Keys []Key;Greater bool}
type Bank struct {Commands []Spec;Remap map[string]string}
var names=[]string{"U","D","B","F","L","R","UB","UF","DB","DF","UL","UR","DL","DR","N","a","b","c","x","y","z","s","d","w","m"}
func value(n string)CommandKey{for i,k:=range names{if n==k{return CommandKey(i)}};panic(n)}
func ints(a []int32)string {v:=make([]string,len(a));for i,n:=range a{v[i]=strconv.FormatInt(int64(n),10)};return strings.Join(v,",")}
func main(){
 raw,e:=os.ReadFile(os.Args[1]);if e!=nil{panic(e)};var bank Bank;if e=json.Unmarshal(raw,&bank);e!=nil{panic(e)}
 rem:=NewCommandKeyRemap();for k,v:=range bank.Remap{n:=value(v);switch k{case "a":rem.a=n;case "b":rem.b=n;case "c":rem.c=n;case "x":rem.x=n;case "y":rem.y=n;case "z":rem.z=n;case "s":rem.s=n;case "d":rem.d=n;case "w":rem.w=n;case "m":rem.m=n;default:panic(k)}}
 cl:=NewCommandList(NewInputBuffer());indices:=make([][2]int,0,len(bank.Commands));seen:=map[string]int{}
 for _,row:=range bank.Commands{
   c:=newCommand();c.name=row.Name;c.maxtime=row.Time;c.maxsteptime=row.StepTime;c.maxbuftime=row.RawBuffer;c.autogreater=row.AutoGreater;c.buffer_hitpause=row.Hitpause;c.buffer_pauseend=row.PauseEnd;c.buffer_shared=row.Shared
   if err:=c.ReadCommandSymbols(row.Raw,rem);err!=nil{panic(err)}
   c.ApplyBackwardCompatibility("proof")
   // Independent parser shape comparison, including expanded double tap and compatibility.
   if len(c.steps)!=len(row.Steps)||fmt.Sprint(c.loopOrder)!=fmt.Sprint(row.Order){panic("parser ordering mismatch "+row.Name)}
   for i,s:=range c.steps{
     q:=row.Steps[i];if s.greater!=q.Greater||s.orLogic||len(s.keys)!=len(q.Keys){panic("step mismatch "+row.Name)}
     for j,k:=range s.keys{v:=q.Keys[j];if names[k.key]!=v.Key||k.slash!=v.Held||k.tilde!=v.Release||k.dollar!=v.Lenient||k.chargetime!=v.Charge{panic("key mismatch "+row.Name)}}
   }
   cl.Add(*c);indices=append(indices,[2]int{cl.Names[row.Name],seen[row.Name]});seen[row.Name]++
 }
 tape,e:=os.Open(os.Args[2]);if e!=nil{panic(e)};defer tape.Close();scanner:=bufio.NewScanner(tape);out:=bufio.NewWriter(os.Stdout);defer out.Flush();positive:=map[int]bool{}
 for scanner.Scan(){line:=scanner.Text();if line=="reset"{cl.BufReset();fmt.Fprintln(out,"reset");continue}
   var keys,face,hit,pause,extra int32
   if n,err:=fmt.Sscanf(line,"%d %d %d %d %d",&keys,&face,&hit,&pause,&extra);err!=nil||n!=5{panic(line)}
   h:=func(n uint)bool{return keys&(1<<n)!=0}
   U,D,L,R:=h(0),h(1),h(2),h(3);B,F:=L,R;if face<0{B,F=R,L}
   ib:=cl.Buffer;ib.updateInputTime(U,D,L,R,B,F,h(4),h(5),h(6),h(7),h(8),h(9),h(10),h(11),h(12),h(13))
   cl.Step(false,false,hit!=0,pause!=0,extra)
   var s strings.Builder
   s.WriteString(ints([]int32{ib.Ub,ib.Db,ib.Bb,ib.Fb,ib.Lb,ib.Rb,ib.Nb,ib.ab,ib.bb,ib.cb,ib.xb,ib.yb,ib.zb,ib.sb,ib.db,ib.wb,ib.mb}));s.WriteByte('\n')
   for j,p:=range indices{
      c:=&cl.Commands[p[0]][p[1]];var mask uint64
      for n,v:=range c.completed{if v{mask|=1<<n}}
      fmt.Fprintf(&s,"%d/%d/%d/%s\n",c.curtime,c.curbuftime,mask,ints(c.stepTimers))
      if c.curbuftime>0{positive[j]=true}
   }
   fmt.Fprintf(out,"%s %x\n",line,sha256.Sum256([]byte(s.String())))
 }
 if e:=scanner.Err();e!=nil{panic(e)}
 fmt.Fprintf(out,"total %d",len(positive));for j:=range indices{if positive[j]{fmt.Fprintf(out," %d",j)}};fmt.Fprintln(out)
}
'''

KEYS={k:1<<i for i,k in enumerate('UDLRabcxyzsdwm')}
def tape(bank):
    rng=random.Random(292);total=0;seq=[]
    def reset():seq.append('reset')
    def emit(keys,face,frames=1,hit=0,pause=0,extra=0):
        nonlocal total
        seq.extend(f'{keys} {face} {hit} {pause} {extra}' for _ in range(frames));total+=frames
    def bits(keys,face):
        names=set()
        for k in keys:
            for c in k:
                if c=='B':c='L' if face==1 else 'R'
                if c=='F':c='R' if face==1 else 'L'
                if c!='N':names.add(c)
        return sum(KEYS[x] for x in names)
    for face in (1,-1):
        for row in bank['commands']:
            if row['time']==0 or not row['steps']:continue
            reset();emit(0,face,2);held=0
            for step in row['steps']:
                keys=step['keys'];pressed=[k for k in keys if not k['release']];released=[k for k in keys if k['release']]
                release=bits([k['key'] for k in released],face);target=bits([k['key'] for k in pressed],face)
                if released:
                    if held&release!=release or max(k['charge'] for k in released)>1:
                        held=release;emit(held,face,max(1,max(k['charge'] for k in released)))
                    held&=~release
                direction=target&15
                if not direction:target|=held&15
                # Fresh button edges may need a release between successive steps.
                fresh=bits([k['key'] for k in pressed if not k['held']],face)
                if fresh&held:emit(held&~fresh,face)
                held=target&~release
                emit(held,face,max(1,max([k['charge'] for k in pressed if k['held']]+[1])))
            emit(0,face,max(3,row['buffer']+1))
        reset()
        for i in range(1400):
            n=rng.choice([0,1,2,4,8,5,6,9,10,16,32,64,128,256,512,1024,16|128,2|16,2|128,4|32,8|128])
            f=face if (i//97)%2==0 else -face
            hp=int(rng.randrange(13)==0);pause=int(rng.randrange(17)==0)
            emit(n,f,rng.randrange(1,4),hp,pause,rng.randrange(0,4) if hp or pause else 0)
    return '\n'.join(seq)+'\n',total

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for k in ('engine','banks','out'):p.add_argument('--'+k,required=True,type=Path)
    a=p.parse_args()
    if a.out.exists() or a.out.resolve().is_relative_to(ROOT):p.error('fresh private evidence required')
    a.out.mkdir();exe=build(a.engine,a.out)
    for bank in sorted(a.banks.glob('*.json')):
        data=json.loads(bank.read_bytes());raw,n=tape(data);path=a.out/(bank.name+'.tape');path.write_text(raw)
        with (a.out/(bank.name+'.trace')).open('xb') as o:
            subprocess.run([str(exe),str(bank),str(path)],stdout=o,check=True)
        print(bank.name,n,flush=True)
