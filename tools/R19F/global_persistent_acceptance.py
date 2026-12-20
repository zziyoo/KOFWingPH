"""Compile an owned late-phase Helper via the actual archive CLI."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile

ROOT=Path(__file__).resolve().parents[2]
FIX=ROOT/"tests/fixtures/r19-f9"


def generate(out: Path, case: str):
    out.mkdir(parents=True,exist_ok=False)
    source=(FIX/"global.cns").read_text()
    marker="trigger1=numhelper(61)=0"
    assert source.count(marker)==1
    declaration={"default":"","zero":"persistent=0\n","duplicate":"persistent=0\npersistent=1\n",
                 "zss":"persistent=0\n","unsupported":"persistent=2\n"}[case]
    source=source.replace(marker,declaration+marker)
    # Real authored retirement; never change a compiled plan or live state.
    source=source.replace("[Statedef 802]","""[State 801, retire owned helper]
type=DestroySelf
trigger1=time=3
[Statedef 802]""")
    # Use F10's own budget model so the helper body runs in its born phase.
    source=source.replace("stateno=801\nkeyctrl=1","stateno=801\nkeyctrl=1\npausemovetime=0\nsupermovetime=0")
    def_name="source.cns.zss" if case=="zss" else "source.cns"
    archive=out/"owned.zip"
    with zipfile.ZipFile(archive,"x",compression=zipfile.ZIP_DEFLATED) as z:
        z.writestr("Workshop/owned.def",f"[Info]\nmugenversion=1.0\nlocalcoord=320,240\n[Files]\ncmd={def_name}\ncns={def_name}\nanim=source.air\n")
        z.writestr("Workshop/"+def_name,source)
        air=(FIX/"global.air").read_text().replace("-1,0,0,0,-1","LoopStart\n-1,0,0,0,5",1)
        z.writestr("Workshop/source.air",air)
    output=out/"generated"
    subprocess.run([sys.executable,"-m","mugen_importer.combat","--archive",str(archive),"--def-file","owned.def",
                    "--source-domain",str(FIX/"domain.json"),"--policy",str(ROOT/"tests/fixtures/generic-import/policy.json"),
                    "--fighter-id","GlobalOwned","--visual-id","global-owned","--output",str(output)],
                   cwd=ROOT,env={**os.environ,"PYTHONPATH":str(ROOT/"tools/MugenImporter")},check=True)
    return output


if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--out",type=Path,required=True)
    p.add_argument("--case",required=True)
    args=p.parse_args()
    print(generate(args.out,args.case))
