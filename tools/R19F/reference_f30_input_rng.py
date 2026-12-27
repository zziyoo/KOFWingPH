#!/usr/bin/env python3
"""Run additional owned branch scheduling cases over the pinned F29 native source excerpts.

The battle host, guard thresholds, and named commands are authored, not a real
character's state or a Windows/native full-match trace.
"""
import argparse
import importlib.util
from pathlib import Path
import subprocess
import tempfile

CASES = r'''
    startF30 := n
    sys.intro=0;sys.winposetime=0;sys.curRoundTime=90;c.special=0
    c.keyctrl[0]=true;c.hitpaused=false
    pair:=&CommandList{Buffer:NewInputBuffer(),Names:map[string]int{"edge":0,"hold":1},
             Commands:[][]Command{{makeCommand("edge",CK_a,false)},{makeCommand("hold",CK_x,true)}}}
    c.cmd=[]*CommandList{pair}
    for i:=0;i<30;i++ { cmdtick(c,pair,true,true) }
    ok("F30 thirty-frame hold remains available but does not repeat bare button edge",
       pair.Buffer.xb==30 && c.command(0,1) && !c.command(0,0))
    sys.intro=-5
    for i:=0;i<13;i++ { cmdtick(c,pair,true,true) }
    ok("F30 held across thirteen closed referee frames does not retain inherited age or CMD",
       pair.Buffer.xb==0 && !c.command(0,1) && !c.command(0,0))
    cmdtick(c,pair,true,false)
    sys.winposetime=-1
    cmdtick(c,pair,true,false)
    ok("F30 release before reopen does not synthesize held command while another held button can edge",
       pair.Buffer.xb<=0 && !c.command(0,1) && c.command(0,0))
    cmdtick(c,pair,true,true)
    ok("F30 late held button is visible at its real eligible sampler pass",
       pair.Buffer.xb==1 && c.command(0,1) && !c.command(0,0))

    choose := func(limits []int32) (int, []int32) {
        picked:=-1
        samples:=[]int32{}
        handlers:=[]StateController{FixtureOp(func()bool{
            if c.command(0,1){picked=9;return true}
            return false
        })}
        for i,limit:=range limits {
            handlers=append(handlers,FixtureOp(func()bool{
                v:=int32(rand.run(c))
                samples=append(samples,v)
                if v<limit{picked=i;return true}
                return false
            }))
        }
        handlers=append(handlers,FixtureOp(func()bool{picked=8;return true}))
        state:=&StateBlock{persistentIndex:-1,ctrls:handlers}
        state.Run(c,nil)
        return picked,samples
    }
    Srand(1)
    picked,samples:=choose([]int32{0,100,800})
    ok("F30 valid held guard wins in order and consumes zero default random expressions",
       picked==9 && len(samples)==0 && sys.randseed==1)
    cmdtick(c,pair,false,false)
    Srand(1)
    picked,samples=choose([]int32{0,100,800})
    ok("F30 two failed guards consume individual draws before third eligible guard selects",
       picked==2 && len(samples)==3 && samples[0]==0 && samples[1]==131 && samples[2]==755 &&
       sys.randseed==1622650073)
    Srand(1)
    picked,samples=choose([]int32{0,132,800})
    ok("F30 middle branch stops execution before later third random expression",
       picked==1 && len(samples)==2 && sys.randseed==282475249)
    resumed:=sys.randseed
    want:=rand.run(c)
    Srand(resumed)
    ok("F30 resuming exact random state returns the same next native evaluation",rand.run(c)==want)
    Srand(1)
    picked,samples=choose([]int32{0,100,10})
    ok("F30 all failed guards still account for actual three draws before fallback",
       picked==8 && len(samples)==3 && sys.randseed==1622650073)
    Srand(1)
    pendingBranch:=-1
    assignmentSamples:=[]int32{}
    assign:=func(caseId int,limit int32) FixtureOp {
        return FixtureOp(func()bool{
            value:=int32(rand.run(c))
            assignmentSamples=append(assignmentSamples,value)
            if value<limit{pendingBranch=caseId}
            return false
        })
    }
    assignments:=&StateBlock{persistentIndex:-1,ctrls:[]StateController{
      assign(0,1),assign(1,132),assign(2,500),
      FixtureOp(func()bool{return pendingBranch>=0}),
      assign(3,1000),
    }}
    ok("F30 source-ordered nonterminal assignments each evaluate; later matching row overwrites",
       assignments.Run(c,nil) && len(assignmentSamples)==3 && pendingBranch==1 &&
       sys.randseed==1622650073)
    fmt.Printf("%d/%d additional F30 input/ordered-controller microcases\n",n-startF30,n-startF30)
'''

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("public_probe",type=Path)
    p.add_argument("fixed_checkout",type=Path)
    p.add_argument("--go",required=True)
    a=p.parse_args()
    spec=importlib.util.spec_from_file_location("fixed_f29",a.public_probe)
    probe=importlib.util.module_from_spec(spec)
    spec.loader.exec_module(probe)
    text=probe.program(a.fixed_checkout)
    marker='    fmt.Printf("%d/%d pinned Go referee/branch microcases'
    if text.count(marker)!=1:
        raise ValueError("original reviewed public probe formatter did not match uniquely")
    text=text.replace(marker,CASES+marker)
    with tempfile.TemporaryDirectory(prefix="newkof-f30-ref-") as td:
        file=Path(td)/"run.go"
        file.write_text(text,encoding="utf-8")
        subprocess.run([a.go,"run",str(file)],check=True)

if __name__=="__main__":
    main()
