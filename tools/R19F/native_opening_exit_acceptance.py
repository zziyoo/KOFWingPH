"""Original early, authored stationary opening-to-State-0 transfer fixtures."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_opening_state_acceptance import generate as intro
from component_acceptance import ROOT

def generate(out,case='amber'):
    actor='cobalt' if case in ('cobalt','explicit') else 'amber'
    base='explicit-standing' if case=='explicit' else actor
    intro(out/'base',base)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text());n=domain['nativeOpeningState'];domain['nativeOpeningExit']=True
    time='0' if case=='cobalt' else '20' if case=='late' else '2'
    trigger='Time=var(31)' if case=='dynamic-time' else 'Time='+time
    target='var(31)' if case=='dynamic-target' else '0'
    ctrl='1' if case=='ctrl-one' else '0'
    row=f'[State {n}, authored opening exit]\ntype=ChangeState\ntrigger1={trigger}\nvalue={target}\nctrl={ctrl}\n\n'
    if case=='not-last':row+=f'[State {n}, unproved row after exit]\ntype=Null\ntrigger1=1\n\n'
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as dst:
        for member in src.namelist():
            data=src.read(member)
            if member=='Neutral/lantern.cns' and case!='no-exit':
                text=data.decode();assert text.count('[Statedef 0]')==1
                data=text.replace('[Statedef 0]',row+'[Statedef 0]',1).encode()
            dst.writestr(member,data)
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    fid='NativeEarlyCobalt' if actor=='cobalt' else 'NativeEarlyAmber'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(home/'base/base/base/base/base/base/window/prelude/policy.json'),
        '--fighter-id',fid,'--visual-id',fid.lower(),'--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
