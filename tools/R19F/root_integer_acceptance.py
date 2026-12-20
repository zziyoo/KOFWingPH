"""Owned source cases for distinct native root integer initialization and persistence."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile

from component_acceptance import ROOT
from root_neutral_clock_acceptance import generate as make_input


def generate(out: Path, case="persistent"):
    out.mkdir(parents=True, exist_ok=False)
    base=make_input(out/"clock","unseeded").parent
    archive=out/"original.zip"
    with zipfile.ZipFile(base/"original.zip") as old, zipfile.ZipFile(archive,"x",compression=zipfile.ZIP_DEFLATED) as new:
        for member in old.namelist():
            content=old.read(member)
            if member=="Neutral/lantern.cns":
                source=content.decode()
                definitions='[Data]\nintpersistindex=31\n' if case in ('persistent','duplicate','unused','undeclared','terminal','padded','replacement','changed-corpus','ko-explod') else ''
                if case=='duplicate':
                    definitions+='IntPersistIndex=30\n'
                source=definitions+source
                source=source.replace('[Statedef -1]', '''[State -2, real resettable slot writer]
type=VarSet
trigger1=GameTime>=4
var(30)=9
[Statedef -1]''')
                if case=='terminal':
                    source=source.replace('[Statedef -1]',"""[State -2, terminal clock slot write]
type=VarSet
trigger1=GameTime=59
var(31)=7
[Statedef -1]""")
                if case=='padded' or case.startswith('alias-'):
                    source=source.replace('[State -2, real resettable slot writer]',"""[State -2, padded authored slot index]
type=VarSet
trigger1=1
var(03)=0
[State -2, real resettable slot writer]""").replace('trigger1=GameTime>=4','triggerall=Var(03)=0\ntrigger1=GameTime>=4')
                if case.startswith('alias-'):
                    field={'alias-direct':'var(03)=9','alias-field':'v=03\nvalue=9','alias-control':'var(05)=8'}[case]
                    source=source.replace('[State 410, source offset bank]',"""[State 410, ordinary authored action variable]
type=VarSet
trigger1=Time=0
"""+field+'\n[State 410, source offset bank]')
                if case=='no-neutral-consumer':
                    start='[State 17, mode transition only at native AIR boundary]'
                    end='[State 17, unreachable for actual root]'
                    prefix,tail=source.split(start,1)
                    source=prefix+end+tail.split(end,1)[1]
                    source=source.replace('[Statedef -1]', '''[State -2, another native slot used only by live globals]
type=VarSet
trigger1=GameTime>=5
var(31)=1
[Statedef -1]''')
                if case=='changed-corpus':
                    source=source.replace('trigger1=AnimTime=-4', 'trigger1=AnimTime=-3')
                if case=='ko-explod':
                    source=source.replace('[Statedef -1]', '''[State -2, bounded root tick counter]
type=VarAdd
trigger1=Var(32)<60
var(32)=1
[Statedef -1]''').replace('[State 410, actual action exit]', '''[State 410, authored effect retained during verdict]
type=Explod
trigger1=Time=0
anim=9904
id=88
pos=4,-20
bindtime=2
removetime=20
ownpal=1
[State 410, actual action exit]''')
                content=source.encode()
            if member=='Neutral/lantern.air' and case=='ko-explod':
                content+=b'\n[Begin Action 9904]\n1800,0,0,0,2\n'
            new.writestr(member,content)
    domain=json.loads((base/"base"/"domain.json").read_text())
    if case!='legacy':
        domain["rootIntegerSlots"]=[30] if case=='undeclared' else [30,31,32] if case in ('unused','ko-explod') else [3,30,31] if case=='padded' or case.startswith('alias-') else [30,31]
    typed=out/"domain.json"
    typed.write_text(json.dumps(domain))
    target=out/"generated"
    policy=base/"base"/"policy.json"
    if case=='ko-explod':
        rules=json.loads(policy.read_text())
        rules["fighter"]["allowStrikeClash"]=False
        policy=out/"nonclash-policy.json"
        policy.write_text(json.dumps(rules))
    subprocess.run([sys.executable,"-m","mugen_importer.combat","--archive",str(archive),"--def-file","lantern.def",
        "--source-domain",str(typed),"--policy",str(policy),"--fighter-id","ReplacementPilot" if case=="replacement" else "ReturnPilot",
        "--visual-id","owned-f54-integers","--load-resources","--output",str(target)],
        cwd=ROOT,env={**os.environ,"PYTHONPATH":str(ROOT/"tools/MugenImporter")},check=True)
    return target


if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument('--out',type=Path,required=True)
    p.add_argument('--case',default='persistent')
    a=p.parse_args()
    print(generate(a.out,a.case))
