"""Original ZIP with legacy byte command names and native comma-default AnimElem."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile
from component_acceptance import ROOT,FIX,generate as base


def generate(out):
    out.mkdir(parents=True,exist_ok=False);base(out/'base');archive=out/'original-legacy.zip'
    with zipfile.ZipFile(out/'base/lantern-pilot-owned.zip') as z,zipfile.ZipFile(archive,'x') as w:
        for name in z.namelist():
            data=z.read(name)
            if name.endswith('lantern.cns'):
                data=data.replace(b'release lantern',b'owned\x83\x85choice')
                data=data.replace(b'animelem=2',b'animelem=2,0')
            w.writestr(name,data)
    dest=out/'generated'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive.resolve()),'--def-file','lantern.def',
        '--source-domain',str(FIX/'domain.json'),'--policy',str(FIX/'policy.json'),'--fighter-id','LanternPilot',
        '--visual-id','legacy-bytes','--load-resources','--output',str(dest.resolve())],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise RuntimeError(cp.stdout+cp.stderr)
    report=json.loads((dest/'import-report.json').read_text(encoding='utf-8'))
    assert not report['gaps'];return dest,report


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();dest,_=generate(a.out);print(dest)
