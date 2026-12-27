"""Original source ZIP with two independent root draws and live helper draws.
Generated through the unified CLI; no generated runtime configuration is edited.
"""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile
from component_acceptance import ROOT,FIX,generate as base


def generate(out):
    out.mkdir(parents=True,exist_ok=False)
    base(out/'original')
    archive=out/'shared-source.zip'
    def write(slot):return f'[State 12345, actual source order]\ntype=VarSet\ntrigger1=1\nv={slot}\nvalue=Random\n'
    with zipfile.ZipFile(out/'original/lantern-pilot-owned.zip') as z,zipfile.ZipFile(archive,'x') as target:
        for name in z.namelist():
            data=z.read(name)
            if name.endswith('lantern.cns'):
                src=data.decode('utf-8')
                src=src.replace('[State 410, source offset bank]',write(8)+write(9)+'[State 410, source offset bank]')
                src=src.replace('[State 701, source acceleration]',write(3)+'[State 701, source acceleration]')
                data=src.encode('utf-8')
            target.writestr(name,data)
    dest=out/'generated'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive.resolve()),
        '--def-file','lantern.def','--source-domain',str(FIX/'domain.json'),'--policy',str(FIX/'policy.json'),
        '--fighter-id','SharedSource','--visual-id','shared-source','--load-resources','--output',str(dest.resolve())],
        cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise RuntimeError(cp.stdout+cp.stderr)
    report=json.loads((dest/'import-report.json').read_text(encoding='utf-8'))
    if report['gaps']:raise AssertionError(report['gaps'])
    return dest,report


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();dest,r=generate(a.out);print(dest)
