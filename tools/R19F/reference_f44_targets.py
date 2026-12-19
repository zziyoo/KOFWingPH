#!/usr/bin/env python3
"""Execute pinned target methods/phase fragments with authored host stubs.

This is a native source microprobe, NOT an Ikemen match, common-state recovery
simulation, or NewKOF acceptance test. Source files are read locally and checked
against the established Git blob IDs before extracting executable fragments.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile

PIN = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
BLOBS = {'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
         'bytecode.go': 'f8e6981c11a59f191220192473ba185c3e5bb9f1',
         'system.go': '3d1adce48d8ad64babb590fe865af41966612029'}


def build(reference):
    sources = {}
    for name, expected in BLOBS.items():
        raw = (reference / name).read_bytes()
        actual = hashlib.sha1(b'blob ' + str(len(raw)).encode() + b'\0' + raw).hexdigest()
        if actual != expected:
            raise ValueError(f'Wrong pinned Git blob: {name}: {actual}')
        sources[name] = raw.decode('utf-8')
    ch, bc, system = (sources[k] for k in ('char.go', 'bytecode.go', 'system.go'))

    def method(anchor):
        start = ch.index(anchor)
        return ch[start:ch.index('\n}', start)+2] + '\n'

    methods = ''.join(method(anchor) for anchor in [
        'func (ghv GetHitVar) getJuggle(', 'func (ghv *GetHitVar) dropPlayerId(',
        'func (ghv *GetHitVar) addId(', 'func (c *Char) addTarget(',
        'func (c *Char) hasTarget(', 'func (c *Char) gethitBindClear(',
        'func (c *Char) dropTargets(', 'func (c *Char) removeTarget(',
        'func (c *Char) exitTarget(', 'func (c *Char) targetTrigger(',
        'func (c *Char) clearMoveHit('])
    start = ch.index('\tif getter.hoverIdx < 0 {\n\t\t// HitOnce drops')
    acquire = ch[start:ch.index('\n\t// If not setting GetHitVars', start)]
    start = ch.index('\tif c.ss.moveType != MT_H || c.ss.no == 5150 {')
    release = ch[start:ch.index('\n\t\tc.platformPosY', start)]
    start = ch.index('\tif c.csf(CSF_gethit) && !c.hoverKeepState && !c.ghv.keepstate {')
    enter = ch[start:ch.index('\n\t// Change to HitOverride state', start)]
    start = ch.index('\t\t\tif !c.stchtmp && c.helperIndex == 0 && c.ss.moveType != MT_H {')
    ko = ch[start:ch.index('\n\t\t\t}', start)+5]
    start = ch.index('\t\t\tif c.ghv.hitshaketime <= 0 && c.ghv.hittime >= 0 {')
    timer = ch[start:ch.index('\n\t\t\t}', start)+5]
    start = ch.index('func (c *Char) destroy() {')
    destroy = ch[start:ch.index('\n\t// Remove ID from parent', start)] + '\n}\n'

    # Verify the source schedule, without pretending the host executes a match.
    action = system[system.index('func (s *System) action()'):]
    assert action.index('s.charList.action()') < action.index('s.charUpdate()') < action.index('s.globalCollision()') < action.index('s.globalTick()')
    assert 'crun.clearMoveHit()' in bc[bc.index('func (sc moveHitReset) Run('):bc.index('type hitAdd StateControllerBase')]
    return HOST + methods + destroy + '\nfunc acquire(c,getter *Char,hd HitDef,isProjectile bool){\n' + acquire + '\n}\n' + \
        '\nfunc updateRelease(c *Char){\n' + release + '\n}\n' + \
        '\nfunc enterGetHit(c *Char){\n' + enter + '\n}\n' + \
        '\nfunc forceKOState(c *Char){\n' + ko + '\n}\n' + \
        '\nfunc recoveryTimerFragment(c *Char){\n' + timer + '\n}\n' + MAIN


HOST = r'''package main
import("fmt";"encoding/json";"os")
const(MT_I int32=iota;MT_A;MT_H)
const(ST_S int32=1;ST_C int32=2;ST_A int32=4;ST_L int32=8;HT_Trip int32=3)
const(CSF_gethit=1;ASF_noko=2;ASF_noguardko=3;GSF_globalnoko=4)
type GetHitVar struct{targetedBy [][2]int32;hitid,_type,damage,hitshaketime,hittime int32;keepstate,p2getp1state,guarded,forcestand,forcecrouch,fallflag bool;playerno int;yvel float32}
type StateState struct{moveType,stateType,no,prevno,time int32;storeMoveType bool}
func(s *StateState)changeMoveType(t int32){s.moveType=t}
func(s *StateState)changeStateType(t int32){s.stateType=t}
type HitDef struct{reversal_attr,hitonce int32}
type Info struct{data struct{airjuggle int32}}
type Char struct{id int32;helperIndex int;inheritJuggle,juggle int32;targets []int32;ghv GetHitVar;ss StateState;hitdef HitDef;stchtmp bool;hittmp int;hoverIdx int;hoverKeepState bool;gethit bool;hitPauseTime int;playerNo int;pos [3]float32;life int32;downHitOffset bool;bindToId int32;bound bool;receivedDmg,receivedHits int32;name string;mctime int;counterHit bool;p,r *Char;info Info;requested int32}
type System struct{players map[int32]*Char}
var sys=System{players:map[int32]*Char{}}
func(s *System)playerID(id int32)*Char{return s.players[id]}
func(s *System)appendToConsole(v string){}
func(s *System)gsf(flag int)bool{return false}
func(c *Char)warn()string{return "probe: "}
func(c *Char)csf(flag int)bool{return flag==CSF_gethit&&c.gethit}
func(c *Char)asf(flag int)bool{return false}
func(c *Char)isTargetBound()bool{return c.bound}
func(c *Char)resetBind(){c.bound=false;c.bindToId=-1}
func(c *Char)parent(log bool)*Char{return c.p}
func(c *Char)root(log bool)*Char{return c.r}
func(c *Char)gi()*Info{return &c.info}
func(c *Char)targetDrop(a,b int32,k bool){panic("HitOnce is outside this microprobe")}
// These host methods record the requested state. They DO NOT implement common states.
func(c *Char)selfState(no,a,b,d int32,ffx string){c.requested=no;c.ss.no=no}
func(c *Char)changeStateEx(no int32,pn int,a,b int32,ffx string){c.requested=no;c.ss.no=no}
func SliceDelete[T any](s []T,i int)[]T{return append(s[:i],s[i+1:]...)}
'''

MAIN = r'''
type Observation struct{Name string `json:"name"`;Attacker int32 `json:"attacker"`;Target int32 `json:"target"`;Targets []int32 `json:"targets"`;MoveType int32 `json:"moveType"`;Requested int32 `json:"requestedState"`}
var observations []Observation
func check(name string,ok bool,c,t *Char){if !ok{panic(name)};ids:=append([]int32{},c.targets...);observations=append(observations,Observation{name,c.id,t.id,ids,t.ss.moveType,t.requested})}
func pair(helper bool)(*Char,*Char){sys.players=map[int32]*Char{};a:=&Char{id:10,hoverIdx:-1,life:100};b:=&Char{id:20,hoverIdx:-1,life:100};if helper{a.helperIndex=1;b.helperIndex=2};a.info.data.airjuggle=15;b.info.data.airjuggle=15;b.ss.stateType=ST_S;sys.players[a.id]=a;sys.players[b.id]=b;return a,b}
func get(a,b *Char){acquire(a,b,HitDef{},false)}
func main(){
 for _,helper:=range []bool{false,true}{
  label:="root";if helper{label="helper"}
  for _,guard:=range []bool{false,true}{for _,damage:=range []int32{0,5}{
   a,b:=pair(helper);b.ghv.guarded=guard;b.ghv.damage=damage;b.gethit=true;get(a,b);get(a,b)
   check(label+"-accepted-dedup",len(a.targets)==1&&len(b.ghv.targetedBy)==1,a,b)
   enterGetHit(b);want:=int32(5000);if guard{want=150};check(label+"-native-entry-request",b.ss.moveType==MT_H&&b.requested==want,a,b)
   a.dropTargets();check(label+"-hold-H",a.hasTarget(b.id),a,b)
   a.ss.no=900;a.ss.moveType=MT_I;a.clearMoveHit();a.dropTargets();check(label+"-attacker-idle-and-movehitreset-retain",a.hasTarget(b.id),a,b)
   b.ss.moveType=MT_I;b.stchtmp=true;a.dropTargets();check(label+"-drop-deferred-by-state-change",a.hasTarget(b.id),a,b)
   updateRelease(b);check(label+"-receiver-update-exits-non-H",!a.hasTarget(b.id)&&len(b.ghv.targetedBy)==0,a,b)
  }}
  a,b:=pair(helper);get(a,b);b.ss.moveType=MT_H;b.life=0;updateRelease(b);check(label+"-KO-health-alone-retains",a.hasTarget(b.id),a,b)
  b.ss.no=5150;updateRelease(b);check(label+"-5150-exits",!a.hasTarget(b.id),a,b)
  a,b=pair(helper);b.hoverIdx=0;get(a,b);check(label+"-HitOverride-no-acquisition",len(a.targets)==0&&len(b.ghv.targetedBy)==0,a,b)
  a,b=pair(helper);b.ghv.keepstate=true;b.gethit=true;get(a,b);enterGetHit(b);check(label+"-KeepState-no-H-entry",a.hasTarget(b.id)&&b.ss.moveType==MT_I&&b.requested==0,a,b);updateRelease(b);check(label+"-KeepState-next-update-exits",!a.hasTarget(b.id),a,b)
  a,b=pair(helper);get(a,b);b.ss.moveType=MT_I;a.hitdef.reversal_attr=1;a.dropTargets();updateRelease(b);check(label+"-reversal-attacker-exception",a.hasTarget(b.id),a,b)
  a,b=pair(helper);get(a,b);b.hittmp=-1;updateRelease(b);check(label+"-reversed-receiver-exception",a.hasTarget(b.id),a,b)
  a,b=pair(helper);get(a,b);delete(sys.players,b.id);a.dropTargets();check(label+"-missing-ID-safe-lookup",a.hasTarget(b.id)&&a.targetTrigger(-1,0)==nil,a,b)
  a,b=pair(helper);b.life=0;forceKOState(b);wantKO:=int32(5030);if helper{wantKO=0};check(label+"-KO-forced-state-differs",b.requested==wantKO,a,b)
  a,b=pair(helper);get(a,b);b.ss.moveType=MT_H;b.ghv.hitshaketime=1;b.ghv.hittime=1;recoveryTimerFragment(b);check(label+"-shake-defers-recovery-debit",b.ghv.hittime==1,a,b)
  b.ghv.hitshaketime=0;recoveryTimerFragment(b);a.dropTargets();updateRelease(b);check(label+"-zero-recovery-timer-alone-retains",b.ghv.hittime==0&&a.hasTarget(b.id),a,b)
 }
 for _,inherit:=range []int32{0,1,2}{a,b:=pair(true);p:=&Char{id:30};r:=&Char{id:40};a.p=p;a.r=r;a.inheritJuggle=inherit;get(a,b)
  check(fmt.Sprintf("inherit-%d",inherit),a.hasTarget(b.id)&&p.hasTarget(b.id)==(inherit==1)&&r.hasTarget(b.id)==(inherit==2),a,b)
 }
 a,b:=pair(true);get(a,b);b.destroy();delete(sys.players,b.id);check("destroy-target-backlinks",!a.hasTarget(b.id)&&a.targetTrigger(-1,0)==nil,a,b)
 a,b=pair(true);get(a,b);a.destroy();delete(sys.players,a.id);check("destroy-attacker-backlinks",len(b.ghv.targetedBy)==0,a,b)
 // Round reset executes its actual target-clear statement, not an arbitrary hit rule.
 a,b=pair(false);get(a,b);ROUND_RESET;check("round-reset-clears",len(a.targets)==0,a,b)
 if err:=json.NewEncoder(os.Stdout).Encode(map[string]any{"observations":observations,"passed":len(observations),"scope":"pinned methods and phase fragments; not a full engine match"});err!=nil{panic(err)}
}
'''


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('reference', type=Path)
    p.add_argument('--go', default='go')
    p.add_argument('--out', type=Path, required=True)
    args = p.parse_args()
    code = build(args.reference)
    source = (args.reference / 'char.go').read_text(encoding='utf-8')
    reset = 'c.targets = c.targets[:0]'
    assert reset in source[source.index('func (c *Char) prepareNextRound()'):source.index('// Return Char Global Info normally')]
    code = code.replace('ROUND_RESET', reset.replace('c.targets', 'a.targets'))
    with tempfile.TemporaryDirectory() as folder:
        probe = Path(folder) / 'probe.go'
        probe.write_text(code, encoding='utf-8')
        result = subprocess.run([args.go, 'run', str(probe)], capture_output=True, text=True)
        if result.returncode:
            raise RuntimeError(result.stderr)
    receipt = json.loads(result.stdout)
    receipt.update(pin=PIN, blobs=BLOBS)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(receipt, ensure_ascii=False, indent=2), encoding='utf-8')
    print(f"{receipt['passed']}/{receipt['passed']} pinned target observations; full engine matches: 0")


if __name__ == '__main__':
    main()
