"""Unified original ZIP: root default/reversed VarRandom and helper single bound."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile
from component_acceptance import ROOT,FIX,generate as base


def generate(out, *, root_slot="8", helper_range="37", allow_gaps=False):
    out.mkdir(parents=True,exist_ok=False)
    base(out/'original')
    archive=out/'varrandom-source.zip'
    def write(slot,span=None):
        return f'[State 12345, ordered native sample]\ntype=VarRandom\ntrigger1=1\nv={slot}\n'+('' if span is None else 'range='+span+'\n')
    with zipfile.ZipFile(out/'original/lantern-pilot-owned.zip') as z,zipfile.ZipFile(archive,'x') as target:
        for name in z.namelist():
            data=z.read(name)
            if name.endswith('lantern.cns'):
                src=data.decode('utf-8')
                src=src.replace('[State 410, source offset bank]',write(root_slot)+write(9,'19,-13')+'[State 410, source offset bank]')
                src=src.replace('[State 701, source acceleration]',write(3,helper_range)+'[State 701, source acceleration]')
                data=src.encode('utf-8')
            target.writestr(name,data)
    dest=out/'generated'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive.resolve()),
        '--def-file','lantern.def','--source-domain',str(FIX/'domain.json'),'--policy',str(FIX/'policy.json'),
        '--fighter-id','NativeRange','--visual-id','native-range','--load-resources','--output',str(dest.resolve())],
        cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise RuntimeError(cp.stdout+cp.stderr)
    report=json.loads((dest/'import-report.json').read_text(encoding='utf-8'))
    if report['gaps'] and not allow_gaps:raise AssertionError(report['gaps'])
    return dest,report


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();dest,r=generate(a.out);print(dest)
