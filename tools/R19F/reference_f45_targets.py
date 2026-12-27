#!/usr/bin/env python3
"""Pinned native target selection/drop methods on original controlled entities.

No character resources or full engine match. The host supplies lookup, primitive
bytecode values and a deliberately rejected random branch. Compiler defaults
are audited separately; this probe does not pretend to execute its compiler.
"""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile
import reference_f44_targets as f44


def build(reference):
    code = f44.build(reference).split('type Observation struct')[0]
    ch = (reference / 'char.go').read_text(encoding='utf-8')
    def method(anchor):
        start = ch.index(anchor)
        return ch[start:ch.index('\n}', start)+2] + '\n'
    code = code.replace('func(c *Char)targetDrop(a,b int32,k bool){panic("HitOnce is outside this microprobe")}', '')
    code += method('func (c *Char) numTarget(') + method('func (c *Char) targetDrop(')
    # This exact assignment executes before the acquisition fragment in hitDef
    # when ghvset is true. Cases explicitly control that predicate.
    statement = 'getter.ghv.hitid = hd.id'
    assert statement in ch
    code = code.replace('type HitDef struct{', 'type HitDef struct{id int32;')
    code += '\nfunc hit(c,getter *Char,id int32,ghvset bool){hd:=HitDef{id:id};if ghvset{'+statement+'};acquire(c,getter,hd,false)}\n'
    return code + HOST + MAIN


HOST = r'''
type BytecodeValue struct{n int32;undefined bool}
func(v BytecodeValue)IsUndefined()bool{return v.undefined}
func(v BytecodeValue)ToI()int32{return v.n}
func BytecodeUndefined()BytecodeValue{return BytecodeValue{undefined:true}}
func BytecodeInt(v int32)BytecodeValue{return BytecodeValue{n:v}}
func Rand(a,b int32)int32{panic("random selection is explicitly outside admitted scope")}
var checks []string
func check(name string,ok bool){if !ok{panic(name)};checks=append(checks,name)}
func entity(id int32)*Char{c:=&Char{id:id,hoverIdx:-1};c.ss.moveType=MT_H;sys.players[id]=c;return c}
func ids(c *Char)string{return fmt.Sprint(c.targets)}
'''

MAIN = r'''
func main(){for _,helper:=range []bool{false,true}{
 label:="root";if helper{label="helper"}
 sys.players=map[int32]*Char{};a,b,c,d:=entity(10),entity(20),entity(30),entity(40)
 if helper{a.helperIndex=1;b.helperIndex=2}
 hit(a,c,71,true);hit(a,b,72,true);hit(a,d,71,true)
 check(label+"-append-order",ids(a)=="[30 20 40]")
 check(label+"-unfiltered-first",a.targetTrigger(-1,0)==c)
 check(label+"-filtered-first-and-index",a.targetTrigger(71,0)==c&&a.targetTrigger(71,1)==d)
 check(label+"-negative-wildcard",a.numTarget(BytecodeInt(-7)).n==3&&a.targetTrigger(-7,2)==d)
 check(label+"-undefined-not-zero",a.numTarget(BytecodeUndefined()).IsUndefined())
 hit(a,c,73,true)
 check(label+"-repeat-updates-id-without-moving",ids(a)=="[30 20 40]"&&a.numTarget(BytecodeInt(71)).n==1&&a.targetTrigger(73,0)==c)
 e:=entity(50);hit(e,c,74,true)
 check(label+"-receiver-id-shared-by-attackers",a.numTarget(BytecodeInt(73)).n==0&&a.targetTrigger(74,0)==c&&e.targetTrigger(74,0)==c)
 hit(a,c,75,false)
 check(label+"-ghvset-false-retains-id",a.targetTrigger(74,0)==c)
 delete(sys.players,b.id)
 check(label+"-raw-count-retains-stale",a.numTarget(BytecodeInt(-1)).n==3)
 check(label+"-filtered-count-resolves",a.numTarget(BytecodeInt(72)).n==0)
 check(label+"-redirect-skips-stale",a.targetTrigger(-1,1)==d&&a.targetTrigger(72,0)==nil)
 sys.players[b.id]=b;c.ss.moveType=MT_I;a.dropTargets()
 check(label+"-prepare-swap-removal-reorders",ids(a)=="[40 20]")
 c.ss.moveType=MT_H;hit(a,c,76,true)
 check(label+"-reacquire-appends",ids(a)=="[40 20 30]")
 a.removeTarget(d.id)
 check(label+"-update-removal-preserves-order",ids(a)=="[20 30]")
 // Fresh graph for destructive targetDrop tests; every backlink was acquired.
 sys.players=map[int32]*Char{};a,b,c,d=entity(10),entity(20),entity(30),entity(40)
 hit(a,b,81,true);hit(a,c,82,true);hit(a,d,81,true)
 a.targetDrop(81,-1,false)
 check(label+"-drop-preserves-all-excluded-id",ids(a)=="[20 40]"&&len(c.ghv.targetedBy)==0&&len(b.ghv.targetedBy)==1)
 a.targetDrop(99,-1,false)
 check(label+"-drop-no-match-drops-all",len(a.targets)==0&&len(b.ghv.targetedBy)==0&&len(d.ghv.targetedBy)==0)
 hit(a,b,81,true);hit(a,c,82,true);a.targetDrop(82,-1,false)
 check(label+"-unique-excluded-id",ids(a)=="[30]"&&len(b.ghv.targetedBy)==0)
 a.targetDrop(-1,-1,true)
 check(label+"-default-drop-clears",len(a.targets)==0&&len(c.ghv.targetedBy)==0)
 hit(a,b,0,true);a.targetDrop(-7,-1,false)
 check(label+"-negative-exclude-clears",len(a.targets)==0)
 }
 json.NewEncoder(os.Stdout).Encode(map[string]any{"passed":len(checks),"checks":checks,"scope":"pinned methods and ghvset assignment; no full engine/compiler or random branch"})
}
'''


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('reference', type=Path)
    p.add_argument('--go', default='go')
    p.add_argument('--out', type=Path, required=True)
    args = p.parse_args()
    with tempfile.TemporaryDirectory() as folder:
        source = Path(folder) / 'probe.go'
        source.write_text(build(args.reference), encoding='utf-8')
        result = subprocess.run([args.go, 'run', str(source)], capture_output=True, text=True)
        if result.returncode:
            raise RuntimeError(result.stderr)
    receipt = json.loads(result.stdout)
    receipt.update(pin=f44.PIN, blobs=f44.BLOBS)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(receipt, indent=2), encoding='utf-8')
    print(f"{receipt['passed']} pinned selection/drop observations; full matches: 0")


if __name__ == '__main__':
    main()
