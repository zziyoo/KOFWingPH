"""Original competing authored opening destinations with their own stopping return."""
import json,os,re,subprocess,sys,zipfile
from pathlib import Path
from native_opening_branch_identity_acceptance import generate as identity
from component_acceptance import ROOT

def generate(out,case='amber'):
    actor='cobalt' if case=='cobalt' else 'amber'
    identity(out/'base',actor)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text())
    if case!='unasserted':domain['nativeOpeningBranchReturns']=True
    targets={1747:'AnimTime=0',1767:'Time=2'} if actor=='cobalt' else {1733:'Time=3',1751:'Time=0'}
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as dst:
        for member in src.namelist():
            data=src.read(member)
            if member=='Neutral/lantern.cns':
                text=data.decode()
                def add(m):
                    state=int(m.group(1))
                    if state not in targets:return m.group(0)
                    if case=='missing' and state==1751:return m.group(0)
                    condition=targets[state]
                    value='1701' if case=='nonzero' and state==1751 else '0'
                    ctrl='ctrl=1\n' if case=='ctrl-one' and state==1751 else 'ctrl=-1\n' if state==1733 else 'ctrl=0\n' if state==1747 else ''
                    if case=='bad-predicate' and state==1751:condition='Time>=0'
                    if case=='extra-trigger' and state==1751:condition+='\ntriggerall=var(31)=1'
                    ending=f'[State {state}, own final authored return]\ntype=ChangeState\ntrigger1={condition}\nvalue={value}\n{ctrl}\n'
                    if case=='trailing' and state==1751:ending+=f'[State {state}, unproved later effect]\ntype=Null\ntrigger1=1\n\n'
                    return m.group(0)+ending
                assert all(len(re.findall(rf'(?m)^\[Statedef {state}\]$',text))==1 for state in targets)
                text=re.sub(r'(?ms)^\[Statedef (\d+)\].*?(?=^\[Statedef |\Z)',add,text)
                data=text.encode()
            dst.writestr(member,data)
    dp=out/'domain.json';dp.write_text(json.dumps(domain));fid='NativeReturnCobalt' if actor=='cobalt' else 'NativeReturnAmber'
    policies=[p for p in home.rglob('policy.json') if p.parent.name=='prelude'];assert len(policies)==1
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(policies[0]),'--fighter-id',fid,'--visual-id',fid.lower(),
        '--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
