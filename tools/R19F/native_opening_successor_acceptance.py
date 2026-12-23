"""Original two-positive-state opening transfer fixture, independent of any licensed corpus."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_opening_exit_acceptance import generate as timed_exit
from component_acceptance import ROOT

def generate(out,case='amber'):
    actor='cobalt' if case=='cobalt' else 'amber'
    timed_exit(out/'base',actor)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text());n=domain['nativeOpeningState']
    if case!='unasserted':domain['nativeOpeningSuccessor']=True
    successor=1747 if actor=='cobalt' else 1733
    tick='0' if actor=='cobalt' else '2'
    predicate='AnimTime=0' if actor=='cobalt' else 'Time='+tick
    target=n if case=='cycle' else successor
    change=f'[State {n}, authored opening exit]\ntype=ChangeState\ntrigger1=Time={tick}\nvalue=0\nctrl=0'
    replacement=change.replace('value=0',f'value={target}').replace('Time='+tick,predicate)
    head='anim=9900\n' if actor=='cobalt' else ''
    if case=='ctrl':head+='ctrl=1\n'
    body=(f'[Statedef {successor}]\ntype=S\nmovetype=I\nphysics=N\n{head}\n'
          f'[State {successor}, stationary entry]\ntype=VelSet\ntrigger1=Time=0\nx=0\ny=0\n\n'
          f'[State {successor}, owned transition body]\ntype=ChangeAnim\ntriggerall=var(31)=1\ntrigger1=Time=1\nvalue=9901\n\n')
    if case=='motion':body=body.replace('x=0','x=2')
    if case=='extra-incoming':body+=(f'[Statedef 9996]\ntype=S\nmovetype=I\nphysics=N\nanim=9900\n'
                                        f'[State 9996, second owner]\ntype=ChangeState\ntrigger1=1\nvalue={successor}\nctrl=0\n\n')
    if case=='missing':body=''
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as dst:
        for member in src.namelist():
            data=src.read(member)
            if member=='Neutral/lantern.cns':
                text=data.decode();assert text.count(change)==1;text=text.replace(change,replacement)
                assert text.count('[Statedef 0]')==1;text=text.replace('[Statedef 0]',body+'[Statedef 0]',1)
                data=text.encode()
            dst.writestr(member,data)
    dp=out/'domain.json';dp.write_text(json.dumps(domain));fid='NativeSuccessorCobalt' if actor=='cobalt' else 'NativeSuccessorAmber'
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(home/'base/base/base/base/base/base/base/window/prelude/policy.json'),
        '--fighter-id',fid,'--visual-id',fid.lower(),'--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
