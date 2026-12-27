#!/usr/bin/env python3
"""Run focused, actual pinned public Go clock source slices, not a game/binary playback.
Usage: python reference_helper_clock.py PATH_TO_IKEMEN_GIT [--go PATH_TO_GO]
No game assets or network needed. Generates the ephemeral Go translation unit from Git.
"""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
BLOBS = {"char":"82c17cfd35a9a404979b97f0aa708b10a441e837",
         "bytecode":"f8e6981c11a59f191220192473ba185c3e5bb9f1",
         "system":"3d1adce48d8ad64babb590fe865af41966612029"}

def make_program(repo):
    files = {}
    for name, blob in BLOBS.items():
        key = f"{PIN}:src/{name}.go"
        def git(*args):
            return subprocess.check_output(["git", "-C", str(repo), *args])
        if git("rev-parse",key).decode().strip() != blob:
            raise ValueError(f"Wrong pinned upstream blob: {name}")
        files[name] = git("show",key).decode().splitlines()
    def lines(name, first, last):
        return "\n".join(files[name][first-1:last])+"\n"
    c = lambda a,b: lines("char",a,b)
    g = lambda a,b: lines("system",a,b)
    b = lambda a,z: lines("bytecode",a,z)
    # Preserve the enclosing ifs as well as assignments. No compiler VM, renderer,
    # collision engine, helper scheduler or fighter assets are included in this probe.
    return (TYPES + c(9526,9532)
      + "func set(h *Char, which int, raw int32){c:=h; exp:=[]Raw{Raw(raw)};switch which{\n"
      + b(6220,6223) + "}}\n"
      + "func(c *Char) prepare(){\n" + c(12220,12236) + c(12285,12285) + c(12330,12337) + "}}}\n"
      + "func(c *Char) body(){\n" + c(12443,12443) + "c.visits++\n}\n" + c(12509,12510)
      + c(12530,12530) + "}}\n" + c(12684,12684) + "}\n"
      + "func(c *Char) tick(){\n" + c(12993,12993) + "c.animate=true\n}\n" + c(13150,13152) + "}}}\n"
      + "func globals(s *System){\n" + g(2871,2876) + g(2883,2890) + "}\n" + TESTS)

TYPES = """package main
import ("fmt";"math")
const (helper_pausemovetime=iota;helper_supermovetime;ASF_animatehitpause)
type System struct{supertime,pausetime,supertimebuffer,pausetimebuffer int32}
var sys System
type Char struct {pauseMovetime,superMovetime,prevPauseMovetime,prevSuperMovetime,hitPauseTime int32;cmd *int;pauseBool,animate,animateOnHit bool;acttmp int8;ss struct{time int32};visits int}
type Raw int32
func(v Raw)evalI(c *Char)int32{return int32(v)}
func Btoi(v bool)int{if v{return 1};return 0}
func(c *Char)asf(flag int)bool{return flag==ASF_animatehitpause && c.animateOnHit}
"""
TESTS = r"""
var count int
func ok(label string,v bool){if !v{panic(label)};count++;fmt.Println("PASS",label)}
func makeH(p,s int32,ready bool)*Char{ c:=&Char{};set(c,helper_pausemovetime,p);set(c,helper_supermovetime,s);if ready{c.cmd=new(int)};return c }
func step(c *Char,p,s int32)bool{sys.pausetime=p;sys.supertime=s;c.animate=false;c.prepare();c.body();c.tick();return !c.pauseBool}
func main(){
 c:=makeH(0,0,true)
 ok("zero ordinary and super",!step(c,2,0)&&!step(c,0,2)&&c.ss.time==0)
 c=makeH(2,0,true)
 ok("finite 2 ticks including last before zero",step(c,5,0)&&c.pauseMovetime==1&&step(c,4,0)&&c.pauseMovetime==0&&!step(c,3,0)&&c.ss.time==2)
 ok("resume no backfill",step(c,0,0)&&c.ss.time==3)
 ok("next unrelated pause does not replenish object",!step(c,6,0)&&c.ss.time==3)
 c=makeH(0,2,true)
 ok("super allocation independent",!step(c,7,0)&&step(c,0,3)&&step(c,0,2)&&!step(c,0,1)&&c.superMovetime==0)
 for _,v:=range []int32{-1,-2,math.MinInt32}{c=makeH(v,v,true); good:=true;for i:=0;i<32;i++{good=step(c,2,0)&&step(c,0,2)&&good};ok(fmt.Sprintf("negative %d",v),good&&c.pauseMovetime==v&&c.superMovetime==v&&c.ss.time==64)}
 c=makeH(math.MaxInt32,math.MaxInt32,true)
 ok("max signed int is finite, both tracks",step(c,2,0)&&step(c,0,2)&&c.superMovetime==math.MaxInt32-1&&c.pauseMovetime==math.MaxInt32-1)
 c=makeH(3,1,true)
 ok("super precedence, holds normal budget",step(c,3,2)&&!step(c,3,1)&&c.pauseMovetime==3&&step(c,3,0)&&c.pauseMovetime==2)
 c=makeH(0,0,false)
 ok("nil-cmd newborn zero gets initialization tick",step(c,4,0)&&c.ss.time==1);c.cmd=new(int)
 ok("next initialized tick freezes",!step(c,3,0)&&c.ss.time==1)
 c=makeH(2,3,false)
 ok("birth under super consumes only super",step(c,4,4)&&c.superMovetime==2&&c.pauseMovetime==2)
 c=makeH(3,2,true);c.hitPauseTime=2
 ok("own hitstop no debit, controller visit separate from time/animation",step(c,5,0)&&c.hitPauseTime==1&&c.pauseMovetime==3&&c.ss.time==0&&c.visits==1&&!c.animate)
 c.animateOnHit=true
 ok("animation-specific exception while time remains held",step(c,4,0)&&c.hitPauseTime==0&&c.pauseMovetime==3&&c.ss.time==0&&c.animate)
 ok("resume exactly one debit",step(c,3,0)&&c.pauseMovetime==2&&c.ss.time==1)
 c=makeH(0,0,true);c.hitPauseTime=1
 ok("exhausted global veto holds own hitstop",!step(c,2,0)&&c.hitPauseTime==1&&c.visits==0)
 ok("no global veto lets own hitstop elapse",step(c,0,0)&&c.hitPauseTime==0&&c.ss.time==0)
 a:=makeH(1,2,true);b:=makeH(4,0,true)
 ok("instances independent",step(a,5,0)&&step(b,5,0)&&a.pauseMovetime==0&&b.pauseMovetime==3&&a.superMovetime==2)
 g:=System{pausetime:5,supertime:2};globals(&g)
 ok("global super countdown suspends normal",g.supertime==1&&g.pausetime==5)
 g.supertimebuffer= ^int32(3);g.pausetimebuffer= ^int32(7);globals(&g)
 ok("queued timers committed after old countdown",g.supertime==3&&g.pausetime==7)
 globals(&g);globals(&g);globals(&g)
 ok("normal global countdown still held through last super tick",g.supertime==0&&g.pausetime==7)
 globals(&g);ok("normal advances on next global step",g.pausetime==6)
 fmt.Printf("%d/%d pinned upstream Go slice probes passed\n",count,count)
}
"""

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("repo",type=Path)
    parser.add_argument("--go",default="go")
    args=parser.parse_args()
    program=make_program(args.repo)
    with tempfile.TemporaryDirectory(prefix="r19f10-reference-") as folder:
        src=Path(folder,"clock.go")
        src.write_text(program,encoding="utf-8")
        subprocess.run([args.go,"run",str(src)],cwd=folder,check=True,
            env={**os.environ,"GOWORK":"off","GOTOOLCHAIN":"local","GO111MODULE":"off","CGO_ENABLED":"0"})
if __name__=="__main__":
    main()
