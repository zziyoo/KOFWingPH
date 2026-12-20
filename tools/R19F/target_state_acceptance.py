"""Original, independently generated sender and receiver corpora for F46."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import zipfile
from component_acceptance import ROOT,FIX,sff
from runtime_acceptance import archive_write
from target_acceptance import controller,sources

def generate(out,owner,hitstop=0,early_rehit=False,*,observe_state=False,return_hurtbox=False,localcoord=True):
    out=Path(out);out.mkdir(parents=True,exist_ok=False)
    src,air=sources(copies=1 if observe_state and not owner else 2)
    if observe_state and not owner:
        observer=''
        for state in (5000,8820,8821):
            observer+=controller(-2,'observe actual helper state','VarSet',f'(Helper(711),StateNo)={state}',
                f'triggerall=gametime>1\ntriggerall=NumHelper(711)=1\nignorehitpause=1\nvar(10)={state}')
        src=src.replace('[Command]',observer+'[Command]',1)
    if return_hurtbox and not owner:
        before='[Begin Action 801]\n1800,0,0,0,20\n'
        assert air.count(before)==1
        # The three distinct elements cover no box, a nearby box, then no box.
        # This is literal authored AIR, not a generated runtime plan mutation.
        air=air.replace(before,'[Begin Action 801]\n1800,0,0,0,1\nClsn2: 1\nClsn2[0]=-13,-38,13,-4\n1800,0,0,0,1\n1800,0,0,0,18\n')
    # The early re-hit case needs an actual hittable current AIR while the
    # borrowed entry has not initialized. Its own AIR 5000 differs from the
    # empty AIR 8800 used by the incoming state. Preserve all battle assertions.
    borrowed_animation=8800 if early_rehit else 5000
    if early_rehit:
        air+='[Begin Action 8800]\n1800,0,0,0,20\n'
        if not owner:air=air.replace('[Begin Action 5000]\n','[Begin Action 5000]\nClsn2Default: 1\nClsn2[0]=-10,-45,10,0\n')
    if owner or not observe_state:
        src=re.sub(r'(\[State 5000, source recovery\].*?value=)801',r'\g<1>8820',src,flags=re.S)
        for number,marker,kind,dest in [(8820,4100 if owner else 9100,'ChangeState',8821),(8821,4200 if owner else 9200,'SelfState',801)]:
            src+=f'[Statedef {number}]\ntype=S\nmovetype=H\nphysics=N\nanim={borrowed_animation}\n'
            src+=controller(number,'identity marker','VarSet','time=0',f'var(0)={marker}')
            src+=controller(number,'state library','ChangeState' if kind=='ChangeState' else 'SelfState','time=2',f'value={dest}')
    src=src.replace('var(0)=801','var(0)='+('1881' if owner else '2881'))
    # Separate uninterrupted return from the intentional F45 time-six hit that can
    # replace a pending transfer. Move the Clsn1 interval and the HitDef together.
    if not early_rehit:
        root,tail=src.split('[Statedef 800]',1)
        src=root.replace('time=6','time=14')+'[Statedef 800]'+tail
        before='1800,0,0,0,2\nClsn1: 1\nClsn1[0]=2,-54,54,-2\n1800,1,0,0,3\n1800,0,0,0,11'
        assert air.count(before)==1
        air=air.replace(before,before.replace('0,0,2\n','0,0,10\n').replace('0,0,11','0,0,3'))
    if owner:
        insert=controller(100,'borrow state','TargetState','(Target(27,1),IsHelper)=1',
            'triggerall=NumTarget(27)>1\ntriggerall=time=3\nid=27\nindex=1\nvalue=8820')
        insert+=controller(100,'read number in issuer phase','VarSet','time=3 && NumTarget(27)>1','var(8)=(Target(27,1),StateNo)')
        src=src.replace('[State 100, explicit release]',insert+'[State 100, explicit release]')
    src=src.replace('pausetime=0,0',f'pausetime=0,{hitstop}')
    name='Donor' if owner else 'Receiver'
    archive=out/'original.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        archive_write(z,'Owned/workshop.def','[Info]\nname='+name+'\nauthor=NewKOF original\nmugenversion=1.0\n'+('localcoord=320,240\n' if localcoord else '')+'[Files]\ncmd=workshop.cns\nanim=workshop.air\nsprite=workshop.sff\n')
        archive_write(z,'Owned/workshop.cns',src);archive_write(z,'Owned/workshop.air',air);archive_write(z,'Owned/workshop.sff',sff())
    policy=json.loads((FIX/'policy.json').read_text());policy['fighter']['continueGroundGuardWhileHeld']=True
    (out/'policy.json').write_text(json.dumps(policy))
    domain={'schemaVersion':1,'entryPostures':['S'],'nativeTerminals':{'0':'Standing'},
            'sourceObjects':{'schemaVersion':2,'hitStateObjects':[711],'targetStateRuntime':True}}
    (out/'domain.json').write_text(json.dumps(domain))
    dest=out/'generated'
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','workshop.def',
        '--source-domain',str(out/'domain.json'),'--policy',str(out/'policy.json'),'--fighter-id',name,
        '--visual-id','owned-f46-'+name.lower(),'--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},check=True)
    report=json.loads((dest/'import-report.json').read_text())
    if report['gaps']:raise ValueError(json.dumps(report['gaps']))
    return dest

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--owner',action='store_true');p.add_argument('--hitstop',type=int,default=0)
    p.add_argument('--early-rehit',action='store_true');p.add_argument('--observe-state',action='store_true');p.add_argument('--return-hurtbox',action='store_true')
    a=p.parse_args();print(generate(a.out,a.owner,a.hitstop,a.early_rehit,observe_state=a.observe_state,return_hurtbox=a.return_hurtbox))
