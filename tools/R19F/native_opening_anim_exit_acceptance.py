"""Original native opening exit with a real post-controller AnimTime predicate."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_opening_exit_acceptance import generate as timed_exit
from component_acceptance import ROOT

def generate(out,case='amber'):
    actor='cobalt' if case in ('cobalt','explicit') else 'amber'
    base='explicit' if case=='explicit' else actor
    timed_exit(out/'base',base)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text());n=domain['nativeOpeningState']
    old_time='0' if case=='cobalt' else '2'
    mark=f'[State {n}, authored opening exit]\ntype=ChangeState\ntrigger1=Time={old_time}\nvalue=0\nctrl=0'
    predicate={'nonzero':'AnimTime=-1','inequality':'AnimTime!=0','dynamic':'AnimTime=var(31)',
               'other-guard':'AnimTime=0\ntriggerall=var(31)=1'}.get(case,'AnimTime=0')
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as dst:
        for member in src.namelist():
            data=src.read(member)
            if member=='Neutral/lantern.cns':
                text=data.decode();assert text.count(mark)==1;text=text.replace(mark,mark.replace('Time='+old_time,predicate))
                if case=='cobalt':
                    prior=f'[State {n}, owned bank and time]\ntype=ChangeAnim\ntriggerall=var(31)=1\ntrigger1=Time=2\nvalue=9902'
                    assert text.count(prior)==1
                    text=text.replace(prior,prior.replace('trigger1=Time=2','triggerall=Anim=9901\ntrigger1=AnimTime=0'))
                data=text.encode()
            dst.writestr(member,data)
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    fid='NativeAnimExitCobalt' if actor=='cobalt' else 'NativeAnimExitAmber'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(home/'base/base/base/base/base/base/base/window/prelude/policy.json'),
        '--fighter-id',fid,'--visual-id',fid.lower(),'--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
