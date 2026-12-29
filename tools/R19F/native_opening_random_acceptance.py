"""Original actual opening-state own integer VarRandom and same-tick AIR read."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_opening_successor_acceptance import generate as successor
from component_acceptance import ROOT

def generate(out,case='amber'):
    actor='cobalt' if case=='cobalt' else 'amber'
    successor(out/'base',actor)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text());n=domain['nativeOpeningState']
    if case!='unasserted':domain['nativeOpeningOwnRandom']=True
    draws=(f'[State {n}, actual initial choice]\ntype=VarRandom\ntrigger1=Time=0\nv=17\nrange=0,2\n\n'
           f'[State {n}, actual singleton also draws]\ntype=VarRandom\ntrigger1=Time=0\nv=18\nrange=5,5\n\n')
    if case=='dynamic-range':draws=draws.replace('range=0,2','range=0,var(31)')
    if case=='dynamic-slot':draws=draws.replace('v=17','v=var(31)')
    if case=='redirected':draws=draws.replace('v=17','v=17\nredirectid=1')
    if case=='late-guard':draws=draws.replace('Time=0','Time=1')
    if case=='ignored-pause':draws=draws.replace('v=17','v=17\nignorehitpause=1')
    reads=(f'[State {n}, use the actual draw same tick]\ntype=ChangeAnim\ntriggerall=var(17)=2\ntrigger1=Time=0\nvalue=9900\n\n'
           f'[State {n}, alternative low draw]\ntype=ChangeAnim\ntriggerall=var(17)!=2\ntrigger1=Time=0\nvalue=9902\n\n')
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as dst:
        for member in src.namelist():
            data=src.read(member)
            if member=='Neutral/lantern.cns':
                text=data.decode();mark=f'[State {n}, owned bank and time]'
                assert text.count(mark)==1;text=text.replace(mark,draws+reads+mark)
                data=text.encode()
            dst.writestr(member,data)
    dp=out/'domain.json';dp.write_text(json.dumps(domain));fid='NativeRandomCobalt' if actor=='cobalt' else 'NativeRandomAmber'
    policies=[p for p in home.rglob('policy.json') if p.parent.name=='prelude'];assert len(policies)==1
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(policies[0]),'--fighter-id',fid,'--visual-id',fid.lower(),
        '--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
