"""F53 owned source variants; none of this fixture is derived from a real character."""
import argparse
import os
from pathlib import Path
import re
import subprocess
import sys
import zipfile

from component_acceptance import ROOT
from root_neutral_acceptance import generate as birth


def generate(out: Path, case="early", *, header_anim=None):
    out.mkdir(parents=True,exist_ok=False)
    base=birth(out/"base","birth-idle",standing=True).parent
    with zipfile.ZipFile(base/"original.zip") as z:
        members={name:z.read(name) for name in z.namelist()}
    source=members["Neutral/lantern.cns"].decode()
    air=members["Neutral/lantern.air"].decode()
    # The old canonical idle fixture deliberately has a held last frame.
    # This cohort tests only the positive-duration native clock subset.
    air,n=re.subn(r"(\[Begin Action 9000\]\n1800,0,0,0,)-1",r"\g<1>2",air)
    assert n==1
    change=11 if case=="late" else 5
    if case not in ("no-provider","unseeded"):
        source=source.replace("[Statedef -1]","""[State -2, real mode initialization]
type=VarSet
trigger1=1
var(31)=0
[Statedef -1]""")
    if case!="no-provider":
        source=source.replace("[Statedef -1]",f"""[State -2, actual mode activation]
type=VarSet
trigger1=GameTime>={change}
var(31)=1
[Statedef -1]""")
    if case in ("ordered-reader","early-reader"):
        initialize="[State -2, real mode initialization]\ntype=VarSet\ntrigger1=1\nvar(31)=0\n"
        activation=f"[State -2, actual mode activation]\ntype=VarSet\ntrigger1=GameTime>={change}\nvar(31)=1\n"
        actual=activation.replace(f"GameTime>={change}","Var(31)=0")
        assert initialize+activation in source
        source=source.replace(initialize+activation,
            initialize+actual if case=="ordered-reader" else actual+initialize)
    head=source.split("[State 17, initial authored transition]")[0]
    assert head!=source
    if header_anim is not None:
        marker="[Statedef 17]\ntype=S\nphysics=S"
        assert head.count(marker)==1
        head=head.replace(marker,marker+"\nanim="+header_anim)
    source=head+"""[State 17, initially enter source AIR]
type=ChangeAnim
triggerall=Time=0
trigger1=Anim=9000
value=9900
[State 17, stop at birth]
type=VelSet
trigger1=Time=0
x=0
y=0
[State 17, mode transition only at native AIR boundary]
type=ChangeAnim
triggerall=Anim=[9900,9900]
triggerall=Var(31)=1
trigger1=AnimTime=0
value=ifelse(var(31)=1,9901,9900)
[State 17, later controller observes new AIR with reset clock]
type=ChangeAnim
triggerall=Anim=9901
triggerall=Var(31)=1
trigger1=AnimTime=-4
value=9902
[State 17, unreachable for actual root]
type=DestroySelf
trigger1=IsHelper
"""
    if case=="missing-branch":
        source=source.replace("ifelse(var(31)=1,9901,9900)","ifelse(var(31)=1,9901,9913)")
    if case=="other-branch":
        source=source.replace("triggerall=Var(31)=1\ntrigger1=AnimTime=0","trigger1=AnimTime=0").replace(
            "ifelse(var(31)=1,9901,9900)","ifelse(var(31)=0,9901,9902)")
    if case=="reset":
        source+="""[State 17, restart identical AIR at source time three]
type=ChangeAnim
triggerall=Anim=9900
trigger1=Time=3
value=9900
[State 17, verify same-ID reset before the next control]
type=ChangeAnim
triggerall=Anim=9900
triggerall=Time=3
trigger1=AnimTime=-7
value=9902
"""
    out_of_scope={
        "afterimage":("AfterImage","Time=0","time=1"),
        "alive":("ChangeState","!Alive","value=5050"),
        "turn":("Turn","Time=1",""),
    }
    if case in out_of_scope:
        kind,cond,operands=out_of_scope[case]
        source+=f"[State 17, intentionally unproved]\ntype={kind}\ntrigger1={cond}\n{operands}\n"
    loop="" if case=="held" else "LoopStart\n"
    tail=-1 if case=="held" else 3
    finite=f"""[Begin Action 9900]
Clsn2:1
Clsn2[0]=-11,-83,11,0
1800,1,0,0,2
{loop}Clsn2:1
Clsn2[0]=-12,-83,12,0
1800,2,0,0,2
Clsn2:1
Clsn2[0]=-13,-83,13,0
1800,3,0,0,{tail}
"""
    air,n=re.subn(r"(?ms)^\[Begin Action 9900\]\n.*?(?=^\[Begin Action 9901\])",lambda _:finite,air)
    assert n==1
    if case=="zero-spelling":source=re.sub(r"(?i)var\(31\)","Var(03)",source)
    members["Neutral/lantern.cns"]=source.encode()
    members["Neutral/lantern.air"]=air.encode()
    archive=out/"original.zip"
    with zipfile.ZipFile(archive,"x",compression=zipfile.ZIP_DEFLATED) as z:
        for name,data in members.items():z.writestr(name,data)
    target=out/"generated"
    subprocess.run([sys.executable,"-m","mugen_importer.combat","--archive",str(archive),"--def-file","lantern.def",
        "--source-domain",str(base/"domain.json"),"--policy",str(base/"policy.json"),"--fighter-id","ReturnPilot",
        "--visual-id","owned-f53-air-clock","--load-resources","--output",str(target)],
        cwd=ROOT,env={**os.environ,"PYTHONPATH":str(ROOT/"tools/MugenImporter")},check=True)
    return target


if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--out",type=Path,required=True)
    p.add_argument("--case",default="early")
    a=p.parse_args()
    print(generate(a.out,a.case))
