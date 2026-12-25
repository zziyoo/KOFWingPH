"""Original ordered alternative literal positive targets after actual native root RNG."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_opening_random_acceptance import generate as random_opening
from component_acceptance import ROOT

def generate(out,case='amber'):
    actor='cobalt' if case=='cobalt' else 'amber'
    random_opening(out/'base',actor)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text());n=domain['nativeOpeningState']
    domain.pop('nativeOpeningSuccessor');domain.pop('nativeOpeningExit')
    if case!='unasserted':domain['nativeOpeningBranches']=True
    primary=1747 if actor=='cobalt' else 1733;alternate=1767 if actor=='cobalt' else 1751
    old_predicate='AnimTime=0' if actor=='cobalt' else 'Time=2'
    old=f'[State {n}, authored opening exit]\ntype=ChangeState\ntrigger1={old_predicate}\nvalue={primary}\nctrl=0'
    tick=1 if actor=='cobalt' else 0
    first='var(17)>=3' if case=='no-match' else 'var(17)>=1'
    second='var(17)<0' if case=='no-match' else 'var(17)<=2'
    second_tick=tick+1 if case=='different-ticks' else tick
    target='var(17)' if case=='dynamic-target' else str(primary)
    ctrl='ctrl=1\n' if case=='ctrl-one' else ''
    rows=(f'[State {n}, first acceptable authored branch]\ntype=ChangeState\ntriggerall={first}\ntrigger1=Time={tick}\nvalue={target}\n{ctrl}\n'
          f'[State {n}, overlapping second branch]\ntype=ChangeState\ntriggerall={second}\ntrigger1=Time={second_tick}\nvalue={alternate}\nctrl=0')
    if case=='trailing-control':rows+=f'\n\n[State {n}, unproved later controller]\ntype=Null\ntrigger1=1'
    body=(f'[Statedef {alternate}]\ntype=S\nmovetype=I\nphysics=N\nanim={9902 if actor=="cobalt" else 9901}\n\n'
          f'[State {alternate}, stationary entry]\ntype=VelSet\ntrigger1=Time=0\nx=0\ny=0\n\n'
          f'[State {alternate}, real owned successor controller]\ntype=ChangeAnim\ntriggerall=var(31)=1\ntrigger1=Time=2\nvalue=9900\n\n')
    if case=='missing':body=''
    if case=='extra-incoming':body+=(f'[Statedef 9996]\ntype=S\nmovetype=I\nphysics=N\nanim=9900\n'
                                        f'[State 9996, another source owner]\ntype=ChangeState\ntrigger1=1\nvalue={alternate}\nctrl=0\n\n')
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as dst:
        for member in src.namelist():
            data=src.read(member)
            if member=='Neutral/lantern.cns':
                text=data.decode();assert text.count(old)==1;text=text.replace(old,rows)
                assert text.count('[Statedef 0]')==1;text=text.replace('[Statedef 0]',body+'[Statedef 0]',1)
                data=text.encode()
            dst.writestr(member,data)
    dp=out/'domain.json';dp.write_text(json.dumps(domain));fid='NativeBranchCobalt' if actor=='cobalt' else 'NativeBranchAmber'
    policies=[p for p in home.rglob('policy.json') if p.parent.name=='prelude'];assert len(policies)==1
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(policies[0]),'--fighter-id',fid,'--visual-id',fid.lower(),
        '--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
