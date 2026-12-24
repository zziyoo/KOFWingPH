"""Original native State 0 Turn fixture; no reference character source or assets."""
import json,os,subprocess,sys,zipfile
from pathlib import Path
from native_opening_host_acceptance import generate as opening
from component_acceptance import ROOT

TURN='''[State 0, own source turn at a valid no-control boundary]
type=Turn
triggerall=var(31)=1
triggerall=ctrl=0
triggerall=p2dist x<0
trigger1=TeamMode=Single
trigger2=TeamMode=Turns
'''

def generate(out,case='amber'):
    actor='cobalt' if case in ('cobalt','branch-cobalt') else 'amber'
    if case.startswith('branch-'):
        from native_opening_branch_return_acceptance import generate as returns
        returns(out/'base',actor)
    else:opening(out/'base',actor)
    home=out/'base';archive=out/'own.zip';dest=out/'generated'
    domain=json.loads((home/'domain.json').read_text())
    if case!='unmarked':domain['nativeStandingTurn']=True
    row=TURN
    if case=='same-trigger':
        row=('[State 0, three same-number source clauses]\ntype=Turn\n'
             'trigger1=var(31)=1 && ctrl=0\ntrigger1=teammode=single || teammode=turns\ntrigger1=p2dist x<0\n')
    if case=='ctrl-one':row=row.replace('ctrl=0','ctrl=1')
    if case=='single-only':row=row.replace('trigger2=TeamMode=Turns\n','')
    if case=='turns-only':row=row.replace('trigger1=TeamMode=Single\ntrigger2=TeamMode=Turns\n','trigger1=TeamMode=Turns\n')
    if case=='missing-mode':row=row.replace('trigger1=TeamMode=Single\ntrigger2=TeamMode=Turns\n','trigger1=1\n')
    if case=='wrong-mode':row=row.replace('TeamMode=Turns','TeamMode=Simul')
    if case=='redirect':row+='redirectid=0\n'
    if case=='late-row':row+='[State 0, unexpected controller after turn]\ntype=Null\ntrigger1=1\n'
    if case=='unknown-slot':row=row.replace('var(31)','var(60)')
    with zipfile.ZipFile(home/'own.zip') as src,zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as new:
        for name in src.namelist():
            b=src.read(name)
            if name=='Neutral/lantern.cns':
                text=b.decode();marker='[Statedef 5900]';assert text.count(marker)==1
                text=text.replace(marker,row+marker)
                if case=='physics-n':
                    old='[Statedef 0]\ntype=S\nphysics=S\n';assert text.count(old)==1
                    text=text.replace(old,old.replace('physics=S','physics=N'))
                b=text.encode()
            new.writestr(name,b)
    dp=out/'domain.json';dp.write_text(json.dumps(domain));fid='NativeTurnCobalt' if actor=='cobalt' else 'NativeTurnAmber'
    policies=[p for p in home.rglob('policy.json') if p.parent.name=='prelude'];assert len(policies)==1
    cp=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(dp),'--policy',str(policies[0]),
        '--fighter-id',fid,'--visual-id',fid.lower(),'--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if cp.returncode:raise ValueError(cp.stderr+cp.stdout)
    return dest
if __name__=='__main__':print(generate(Path(sys.argv[1]),*sys.argv[2:]))
