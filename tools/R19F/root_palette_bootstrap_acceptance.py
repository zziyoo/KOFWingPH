"""Owned palette providers using real selected ACTs and source-opening controllers."""
import argparse
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import zipfile

from component_acceptance import ROOT
from root_integer_acceptance import generate as integer_recipe


def with_base_palette_sprite(body):
    data=bytearray(body)
    count=struct.unpack_from('<I',data,20)[0]
    first=struct.unpack_from('<I',data,24)[0]
    assert count and first==512
    record=first
    while (following:=struct.unpack_from('<I',data,record)[0]):record=following
    length=struct.unpack_from('<I',data,first+4)[0]
    copy=data[first:first+32+length]
    struct.pack_into('<I',copy,0,0)
    struct.pack_into('<HHH',copy,12,0,0,0)
    struct.pack_into('<I',data,record,len(data))
    struct.pack_into('<I',data,20,count+1)
    return bytes(data+copy)


def generate(out: Path, case="one"):
    out.mkdir(parents=True,exist_ok=False)
    base=integer_recipe(out/"bank","persistent").parent
    selected=2 if case in ("two","no-writer","reset-two") else 1
    archive=out/"owned.zip"
    with zipfile.ZipFile(base/"original.zip") as old, zipfile.ZipFile(archive,"x",compression=zipfile.ZIP_DEFLATED) as new:
        for key in old.namelist():
            raw=old.read(key)
            if key.endswith(".def"):
                raw+=b"\npal1=warm.act\npal2=cool.act\n"
            elif key.endswith(".sff"):
                raw=with_base_palette_sprite(raw)
            elif key.endswith(".air"):
                raw+=b"\n[Begin Action 9904]\n1800,0,0,0,2\n"
            elif key.endswith(".cns"):
                text=raw.decode()
                if case=="reset-two":text=text.replace("intpersistindex=31","intpersistindex=32")
                text,count=re.subn(r"(?s)\[State -2, actual mode activation\].*?(?=\[State -2, real resettable slot writer\])","",text)
                assert count==1
                phase=1 if case=="other-opening-writer" else 2
                text=text.replace("trigger1=1\nvar(20)=1",f"trigger1=RoundState={phase}\nvar(20)=1")
                text=text.replace("trigger1=GameTime>=4","triggerall=RoundState=2\ntrigger1=GameTime>=4")
                creator=f"""[State -2, source palette chooser]
type=Helper
triggerall=RoundState={2 if case=='during-live' else 1}
triggerall=Alive && !IsHelper
triggerall=Var(31)=0
trigger1=NumHelper(77)=0
id=77
stateno=705
keyctrl=0
pausemovetime=0
supermovetime=0
"""
                if case=='unresolved-command':
                    creator=creator.replace('trigger1=NumHelper(77)=0','trigger1=NumHelper(77)=0 && Command="release lantern"')
                text=text.replace("[Statedef -1]",creator+"[Statedef -1]")
                text=text.split("[State 17, initially enter source AIR]")[0]
                text+="""[State 17, use the actual selected mode after opening]
type=ChangeAnim
trigger1=Time=0
value=ifelse(Var(31)=4,9901,9902)
[State 17, immutable ground entry]
type=VelSet
trigger1=Time=0
x=0
y=0
[Statedef 705]
type=S
movetype=I
physics=N
anim=9904
[State 705, private same-number helper slot is not the root]
type=VarSet
trigger1=1
var(31)=99
[State 705, source author first palette branch]
type=ParentVarSet
triggerall=Time=0
trigger1=PalNo=1
var(31)=4
"""
                if case!='no-writer':
                    second=1 if case=='overlap' else 2
                    text+=f"""[State 705, source author second palette branch]
type=ParentVarSet
triggerall=Time=0
trigger1=PalNo={second}
var(31)=7
"""
                text+="""[State 705, one real controller phase]
type=DestroySelf
trigger1=Time=0
"""
                raw=text.encode()
            new.writestr(key,raw)
        new.writestr("Neutral/warm.act",bytes(v for n in range(256) for v in (n,n//3,n//6)))
        new.writestr("Neutral/cool.act",bytes(v for n in range(256) for v in (n//6,n//3,n)))
    domain=json.loads((base/"domain.json").read_text())
    domain["rootPaletteBootstrap"]=77
    domain_path=out/"domain.json";domain_path.write_text(json.dumps(domain))
    target=out/"generated"
    cmd=[sys.executable,"-m","mugen_importer.combat","--archive",str(archive),"--def-file","lantern.def",
        "--source-domain",str(domain_path),"--policy",str(base/"clock"/"base"/"policy.json"),"--fighter-id","ReturnPilot",
        "--visual-id",f"owned-f54-palette-bootstrap-{selected}","--load-resources","--output",str(target)]
    if case!="missing-selection":cmd+=["--act-selection",str(selected)]
    subprocess.run(cmd,cwd=ROOT,env={**os.environ,"PYTHONPATH":str(ROOT/"tools/MugenImporter")},check=True)
    return target


if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument('--out',type=Path,required=True)
    p.add_argument('--case',default='one')
    a=p.parse_args()
    print(generate(a.out,a.case))
