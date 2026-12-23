"""Original root sprite package with intentionally invisible logical Helper AIR.

The source itself has blank object sprites, not a flag patched into an existing
visible program. It is safe to exercise a root-only palette before shared
Helper/Explod palette inheritance has been implemented.
"""
import json,os,re,subprocess,sys,zipfile
from pathlib import Path
from root_identity_acceptance import generate as identity
from component_acceptance import ROOT,FIX

def generate(out,case='amber'):
    out.mkdir(parents=True)
    prior=identity(out/'base',case)
    archive=out/'own.zip';dest=out/'generated';home=out/'base'
    with zipfile.ZipFile(home/'original.zip') as old,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        for name in old.namelist():
            b=old.read(name)
            if name.endswith('/lantern.air'):
                action=None;rows=[];blanked=0
                for line in b.decode().splitlines():
                    m=re.fullmatch(r'\[Begin Action (\d+)\]',line.strip(),re.I)
                    if m:action=int(m[1])
                    if action in (2201,2202) and re.match(r'^\s*\d+,\d+,',line):
                        line=re.sub(r'^\s*\d+,\d+,','-1,-1,',line);blanked+=1
                    rows.append(line)
                assert blanked==4
                b=('\n'.join(rows)+'\n').encode()
            z.writestr(name,b)
    fid=json.loads((prior/'fighter.json').read_text())['fighterId']
    vid=json.loads((prior/'visual/binding.json').read_text())['visualId']
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),
       '--source-domain',str(home/'domain.json'),'--policy',str(FIX/'policy.json'),'--fighter-id',fid,'--visual-id',vid,
       '--load-resources','--output',str(dest)],cwd=ROOT,
       env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr or cp.stdout)
    report=json.loads((dest/'import-report.json').read_text())
    assert not report['gaps'],report['gaps']
    plan=json.loads((dest/'source-object-plan.json').read_text())
    assert plan['definitions'] and not any(d.get('presentation') or d.get('combat') for d in plan['definitions'])
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
