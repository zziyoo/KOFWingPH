"""Execute fixed public Turn, rdDistX and ctrl functions, without private data or a complete engine.

The compiler/dispatch anchors are checked but not executed. The -2/state-0
frame loop, comparison/group trigger, timing and spatial selector are NOT
measured here. P2 lookup, stage flags, AIR load, state entry and controller arguments are fixtures.
"""
import argparse, hashlib, json, subprocess, tempfile
from pathlib import Path
from reference_root_round_host import lines

CHAR='82c17cfd35a9a404979b97f0aa708b10a441e837'
BYTECODE='f8e6981c11a59f191220192473ba185c3e5bb9f1'
COMPILER='59d2e42218b59e916875348ceba8140f5f42ae17'

EXPECTED={'ctrl flag combinations':16,'turn does not terminate':6,'world velocity invariant':6,'two turns restore':6,
          'unbound relative X':8,'missing target is undefined':8,'bound offset':1,'bound owner facing':1,
          'bound owner absent':1,'explicit target only':1,'missing controller target':1,
          'auto pose and animation':6,'auto eligibility':6,'live versus saved P2':3,
          'near-zero and no-z equal X':2,'change-state control order':6,
          'explicit turn without effective ctrl':4,'raw ctrl before state transition':3,
          'unprojected actor X across epsilon':8,'legacy unprojected actor X across integer':8}

def verify(rows):
    if not isinstance(rows,dict) or any(type(count) is not int for count in rows.values()) or rows!=EXPECTED:
        raise ValueError('Incomplete or changed native Turn evidence')
    return rows

def fixed(path,expected):
    data=path.read_bytes()
    if hashlib.sha1(f'blob {len(data)}\0'.encode()+data).hexdigest()!=expected:
        raise ValueError('Unrecognized pinned public source: '+path.name)
    return data.decode().splitlines()

def run(folder, go='go'):
    c=fixed(folder/'char.go',CHAR); b=fixed(folder/'bytecode.go',BYTECODE)
    compiler=fixed(folder/'compiler_functions.go',COMPILER)
    for anchor,source in [('sc.add(turn_, nil)',lines(compiler,2944,2954)),
                         ('c.rdDistX(c.p2(), oc)',lines(b,3349,3351)),
                         ('sys.bcStack.PushB(c.ctrl())',lines(b,2551,2552))]:
        if anchor not in source:raise ValueError('Missing upstream dispatch: '+anchor)
    used=[lines(c,5128,5134),lines(c,5765,5768),lines(c,6746,6760),lines(c,6790,6815),lines(c,6981,7010),lines(c,8506,8513),lines(c,9220,9241),lines(c,9338,9350),lines(b,10339,10360)]
    with tempfile.TemporaryDirectory() as d:
        path=Path(d)/'standing.go'; path.write_text(PRE+'\n'.join(used)+CASES)
        result=subprocess.run([go,'run',str(path)],text=True,capture_output=True,timeout=75)
        if result.returncode:raise RuntimeError(result.stderr.strip() or 'native Turn probe failed')
    return verify(json.loads(result.stdout))

PRE=r'''package main
import("math";"encoding/json";"os")
type Version struct{ikemenver,mugenver [2]int32}
type Char struct{facing,localscl,bindFacing float32; vel,pos,bindPos,bindPosAdd [3]float32; bindToId int32; flags uint32; version Version
  helperIndex,playerNo,minus int; extra uint32; p2EnemyBackup,animNo int32; opponent *Char
  ss struct{stateType int;sb StateBlock};stchtmp,ctrlAtEntry bool;entered int32; airCalls []int32
}
const(ASF_noautoturn uint32=1<<iota;ASF_noturntarget;ASF_nofacep2)
const(ST_S=iota;ST_C;ST_A;MaxLoop=2500)
type StateBlock struct{}
func(StateBlock)run(*Char)bool{panic("isolated state entry must not run a fabricated program")}
func(c *Char)stateChange2(){panic("unmodelled authored program")}
func(c *Char)stateChange1(n int32,p int)bool{c.ctrlAtEntry=c.ctrl();c.entered=n;return false}
func(c *Char)p2()*Char{return c.opponent}
func(c *Char)asf(f uint32)bool{return c.extra&f!=0}
func(c *Char)setSCF(f uint32){c.flags|=f}
func(c *Char)unsetSCF(f uint32){c.flags&^=f}
func(c *Char)rdDistZ(e,oc *Char)BytecodeValue{panic("3D is outside the measured domain")}
func(c *Char)changeAnim(n int32,p int,a int32,f string){c.animNo=n;c.airCalls=append(c.airCalls,n)}
func(v BytecodeValue)ToF()float32{if !v.Defined{panic("unexpected undefined in tested 2D auto-turn")};return v.Value}

const(SCF_ctrl uint32=1<<iota; SCF_standby;SCF_dizzy;SCF_guardbreak)
func(c *Char)scf(f uint32)bool{return c.flags&f!=0}
func(c *Char)stWgi()*Version{return &c.version}
type System struct{players map[int32]*Char;stage struct{autoturn bool};changeStateNest int}
var sys=System{players:map[int32]*Char{}}
func(s *System)zEnabled()bool{return false}
func(s *System)roundState()int{return 2}
func(s *System)playerID(n int32)*Char{return s.players[n]}
func Abs(x float32)float32{if x<0{return -x};return x}
type BytecodeValue struct{Defined bool;Value float32}
func BytecodeUndefined()BytecodeValue{return BytecodeValue{}}
func BytecodeFloat(f float32)BytecodeValue{return BytecodeValue{true,f}}
type BytecodeExp struct{}
type StateControllerBase struct{target *Char;redirect bool}
func(sc StateControllerBase)run(c *Char,f func(byte,[]BytecodeExp)bool){f(turn_,nil)}
func getRedirectedChar(c *Char,sc StateControllerBase,_ byte,_ string)*Char{if sc.redirect{return sc.target};return c}
'''

CASES=r'''
func main(){
  checks:=map[string]int{}
  ck:=func(k string,ok bool){if !ok{panic(k)};checks[k]++}
  for i:=uint32(0);i<16;i++{c:=Char{flags:i};ck("ctrl flag combinations",c.ctrl()==(i==SCF_ctrl))}
  for _,f:=range []float32{-1,1}{for _,v:=range []float32{-3,0,4}{
    c:=Char{facing:f,vel:[3]float32{v,4,9}}; world:=c.facing*c.vel[0]
    run:=turn{};ck("turn does not terminate",!run.Run(&c,nil))
    ck("world velocity invariant",c.facing == -f && c.vel[0] == -v && world==c.facing*c.vel[0] && c.vel[1]==4 && c.vel[2]==9)
    ck("two turns restore",!run.Run(&c,nil)&&c.facing==f&&c.vel[0]==v)
  }}
  for _,x:=range []struct{self,peer,scale,pscale,ocscale,f,expect float32;legacy bool}{
    {20,10,1,1,1,1,-10,false},{20,10,1,1,1,-1,10,false},
    {10,10,1,1,1,1,0,false},{1,1.00005,1,1,1,-1,0,false},
    {4,5,2,3,2,1,3.5,false},{4,5,2,3,2,-1,-3.5,false},
    {5,4.25,1,1,1,1,-.75,false},{5,4.25,1,1,1,1,0,true}}{
    c:=Char{facing:x.f,localscl:x.scale};if !x.legacy{c.version.mugenver[0]=1};c.pos[0]=x.self
    peer:=Char{localscl:x.pscale};peer.pos[0]=x.peer;origin:=Char{localscl:x.ocscale}
    rd:=c.rdDistX(&peer,&origin);ck("unbound relative X",rd.Defined&&Abs(rd.Value-x.expect)<.00001)
    ck("missing target is undefined",!c.rdDistX(nil,&origin).Defined)
  }
  c:=Char{facing:1,localscl:1,bindToId:8,bindFacing:-2};c.version.mugenver[0]=1;c.pos[0]=50;c.bindPos[0]=3
  owner:=Char{facing:1,localscl:2};owner.pos[0]=10;sys.players[8]=&owner
  peer:=Char{localscl:1};peer.pos[0]=16;ck("bound offset",c.rdDistX(&peer,&c).Value == -1)
  c.bindFacing=0;ck("bound owner facing",c.rdDistX(&peer,&c).Value == -7)
  delete(sys.players,8);ck("bound owner absent",c.rdDistX(&peer,&c).Value == -34)
  a:=Char{facing:1};b:=Char{facing:-1};redirect:=turn{target:&b,redirect:true}
  ck("explicit target only",!redirect.Run(&a,nil)&&a.facing==1&&b.facing==1)
  miss:=turn{redirect:true};ck("missing controller target",!miss.Run(&a,nil)&&a.facing==1)
  sys.stage.autoturn=true
  front:=Char{facing:-1,localscl:1};front.pos[0]=10
  back:=Char{facing:-1,localscl:1};back.pos[0]=-10
  fresh:=func()*Char{q:=&Char{facing:1,localscl:1,opponent:&back};q.version.mugenver[0]=1;q.vel[0]=2;return q}
  for _,z:=range []struct{pose int;initial,want int32;calls int}{
    {ST_S,0,5,1},{ST_S,5,5,0},{ST_C,0,6,1},{ST_C,6,6,0},{ST_A,0,0,0},{ST_A,13,13,0}}{
    q:=fresh();q.ss.stateType=z.pose;q.animNo=z.initial;q.autoTurn()
    ck("auto pose and animation",q.facing == -1 && q.vel[0]==-2 && q.animNo==z.want && len(q.airCalls)==z.calls)
  }
  for i:=0;i<6;i++{
    q:=fresh();sys.stage.autoturn=true;back.extra=0
    switch i{case 0:q.helperIndex=1;case 1:q.extra=ASF_noautoturn;case 2:sys.stage.autoturn=false
      case 3:back.extra=ASF_noturntarget;case 4:q.opponent=&front;case 5:q.opponent=nil}
    q.autoTurn();ck("auto eligibility",q.facing==1 && q.vel[0]==2 && len(q.airCalls)==0)
  }
  sys.stage.autoturn=true;back.extra=0;sys.players[9]=&back
  q:=fresh();q.p2EnemyBackup=9;q.opponent=&front
  ck("live versus saved P2",!q.shouldFaceP2()&&q.rdDistX(q.p2(),q).Value==10)
  q.opponent=nil;ck("live versus saved P2",q.shouldFaceP2()&&!q.rdDistX(q.p2(),q).Defined)
  delete(sys.players,9);ck("live versus saved P2",!q.shouldFaceP2()&&!q.rdDistX(q.p2(),q).Defined)
  for _,pos:=range []float32{0,-0.00001}{v:=Char{localscl:1};v.pos[0]=pos;q.opponent=&v
    ck("near-zero and no-z equal X",q.rdDistX(q.p2(),q).Value==0&&!q.shouldFaceP2())}
  for _,z:=range []struct{pre uint32;requested int32;minus int;extra uint32;ikemen int32;flip,granted bool}{
    {0,1,0,0,0,false,true},{SCF_ctrl,0,0,0,0,true,false},{SCF_ctrl,-1,0,0,0,true,true},
    {SCF_ctrl,0,1,0,0,false,false},{SCF_ctrl,0,0,ASF_nofacep2,0,false,false},{SCF_ctrl,0,0,0,1,false,false}}{
    q:=fresh();q.flags=z.pre;q.minus=z.minus;q.extra=z.extra;q.version.ikemenver[0]=z.ikemen
    q.changeStateEx(23,0,12,z.requested,"")
    seq:=len(q.airCalls)==1 && q.airCalls[0]==12
    if z.flip{seq=len(q.airCalls)==2 && q.airCalls[0]==5 && q.airCalls[1]==12}
    ck("change-state control order",seq && (q.facing<0)==z.flip && q.ctrlAtEntry==z.granted && q.entered==23 && q.ctrl()==z.granted)
  }
  // Explicit Turn execution is not itself the source trigger. A suppressed
  // ctrl predicate does not prevent an independently admitted controller.
  for _,flags:=range []uint32{0,SCF_ctrl|SCF_standby,SCF_ctrl|SCF_dizzy,SCF_ctrl|SCF_guardbreak}{
    q:=fresh();q.flags=flags
    ck("explicit turn without effective ctrl",!q.ctrl() && !(turn{}).Run(q,nil) && q.facing == -1 && q.vel[0] == -2)
  }
  // changeStateEx uses the raw flag for legacy automatic facing, whereas the
  // source ctrl() predicate remains false for these same active suppressors.
  for _,flags:=range []uint32{SCF_standby,SCF_dizzy,SCF_guardbreak}{
    q:=fresh();q.flags=SCF_ctrl|flags
    q.changeStateEx(23,0,12,-1,"")
    ck("raw ctrl before state transition",!q.ctrl() && !q.ctrlAtEntry && q.facing == -1 && q.flags==SCF_ctrl|flags && len(q.airCalls)==2 && q.airCalls[0]==5 && q.airCalls[1]==12)
  }
  for _,face:=range []float32{-1,1}{
    for _,z:=range []struct{distance float32;behind bool}{{.0000995,false},{.0001005,true},{.999999,true},{1.000001,true}}{
      self:=Char{facing:face,localscl:1};self.version.mugenver[0]=1;self.pos[0]=z.distance*face
      peer:=Char{localscl:1};actual:=self.rdDistX(&peer,&self)
      ck("unprojected actor X across epsilon",actual.Defined&&(actual.Value<0)==z.behind)
      self.version.mugenver[0]=0;legacy:=self.rdDistX(&peer,&self)
      ck("legacy unprojected actor X across integer",legacy.Defined&&(legacy.Value<0)==(z.distance>=1))
    }
  }
  if err:=json.NewEncoder(os.Stdout).Encode(checks);err!=nil{panic(err)}
}
'''
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--source',type=Path,required=True);p.add_argument('--go',default='go')
    a=p.parse_args(); print(json.dumps(run(a.source,a.go),sort_keys=True))
