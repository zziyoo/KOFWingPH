"""F48 original two-corpus TargetBind and physical H prototype via the real CLI."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import zipfile

from component_acceptance import ROOT, FIX, sff
from runtime_acceptance import archive_write
from target_acceptance import controller, sources


def generate(out: Path, issuer: bool, mode: str = 'hit', fault: str = '', *, def_coord: str = "320,240") -> Path:
    out.mkdir(parents=True,exist_ok=False)
    src,air=sources(copies=1)
    if fault!='unguarded-state':
        src=src.replace('trigger1=NumTarget(27)>1\nvar(7)=(Target(27,1),StateNo)',
            'triggerall=NumTarget(27)>1\ntrigger1=(Target(27,1),IsHelper)=1\nvar(7)=(Target(27,1),StateNo)')
    if not issuer and mode in ('airborne','interrupt','interrupt-idle'):
        src=src.replace('pos=0,0','pos=0,-12' if mode=='airborne' else 'pos=32,0',1)
    if not issuer and mode=='airborne':
        src=src.replace('[Statedef 800]\ntype=S','[Statedef 800]\ntype=A',1)
    if not issuer and mode=='guard':
        src=src.replace('[Statedef 5000]',controller(800,'actual guard initiation','ChangeState','time=0','value=120')+'[Statedef 5000]',1)
        src+='[Statedef 120]\ntype=S\nmovetype=I\nphysics=N\nanim=120\n'
        air+='[Begin Action 120]\nClsn2Default: 1\nClsn2[0]=-10,-45,10,0\n1800,0,0,0,20\n'
    for n in (5000,5010,5020,150,152,154):
        pos=src.index(f'[State {n}, source recovery]')
        step=controller(n,'actual airborne H entry','ChangeState','Pos Y<0','value=5050')
        src=src[:pos]+step+src[pos:]
    src+='[Statedef 5050]\ntype=A\nmovetype=H\nphysics=N\nanim=5050\n'
    if fault=='fall':src=src.replace('[Statedef 5050]\ntype=A','[Statedef 5050]\ntype=S')
    src+=controller(5050,'real gravity while untethered','VelAdd','GetHitVar(isbound)=0','triggerall=GetHitVar(hitshaketime)=0\ntriggerall=Pos Y<0\ny=2')
    if fault=='bound-motion':src+=controller(5050,'unproved concurrent motion','PosAdd','1','x=6')
    if fault in ('recovery-add','recovery-set'):
        last=src.index('[Statedef 5050]')
        change=controller(801,'unproved recovery motion','PosAdd' if fault=='recovery-add' else 'PosSet','time=0',
                          'x=1' if fault=='recovery-add' else 'y=-10')
        src=src[:last]+change+src[last:]
    if fault=='unguarded-gravity':src=src.replace('trigger1=GetHitVar(isbound)=0','trigger1=1',1)
    src+=controller(5050,'count local physical state','VarSet','time=0','var(0)=5050')
    src+=controller(5050,'actual landing exit','SelfState','GetHitVar(hittime)<=0','triggerall=Pos Y>=0\ntriggerall=GetHitVar(isbound)=0\nvalue=801')
    air+='[Begin Action 5050]\nClsn2Default: 1\nClsn2[0]=-11,-43,11,0\n1800,1,0,0,24\n'
    if mode!='drop':src=src.replace('[State 100, explicit release]\ntype=TargetDrop\ntrigger1=time=4','[State 100, explicit release]\ntype=TargetDrop\ntrigger1=time=99')
    if mode=='drop':src=src.replace('[State 100, explicit release]\ntype=TargetDrop\ntrigger1=time=4','[State 100, explicit release]\ntype=TargetDrop\ntrigger1=time=5')
    if mode!='rehit':
        src=re.sub(r'\[State 100, (?:new contact epoch|second real attack after release)\]\n[^\[]*','',src)
    if issuer:
        src=src.replace('pausetime=0,0','pausetime=0,5')
        if mode in ('interrupt','interrupt-idle'):air=air.replace('Clsn1[0]=2,-54,54,-2','Clsn1[0]=2,-54,10,-2')
        if mode=='rehit':src=src.replace('time=6 && NumTarget=0','time=6')
        if mode!='airborne':
            index=0 if mode in ('interrupt','interrupt-idle') else 1
            cond=f'(Target(27,{index}),IsHelper)=1' if fault!='guard' else '1'
            timing='-1' if fault=='time' else '4'
            bind=controller(100,'actual TargetBind','TargetBind',cond,
                f'triggerall=time=3\ntriggerall=NumTarget(27)>{index}\nid=27\nindex={index}\ntime={timing}\npos=11,-18'+
                ('\nignorehitpause=1' if fault=='pause' else '\nredirectid=1' if fault=='redirect' else ',0' if fault=='z' else ''))
            if fault=='both':
                bind+=controller(100,'unproved overlap with state borrowing','TargetState',f'(Target(27,{index}),IsHelper)=1',
                            f'triggerall=NumTarget(27)>{index}\nid=27\nindex={index}\nvalue=5050')
            bind+=controller(100,'caster follows with live movement','PosAdd','time=4','x=4')
            if mode=='velocity':bind+=controller(100,'actual facing-relative source speed','VelSet','time=4','x=2')
            src=src.replace('[State 100, explicit release]',bind+'[State 100, explicit release]')
    name='F48Issuer' if issuer else 'F48Receiver'
    archive=out/'original.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        archive_write(z,'Owned/workshop.def',f'[Info]\nname={name}\nauthor=NewKOF original\nmugenversion=1.0\nlocalcoord={def_coord}\n'
                      '[Files]\ncmd=workshop.cns\nanim=workshop.air\nsprite=workshop.sff\n')
        archive_write(z,'Owned/workshop.cns',src)
        archive_write(z,'Owned/workshop.air',air)
        archive_write(z,'Owned/workshop.sff',sff())
    policy=json.loads((FIX/'policy.json').read_text());policy['fighter']['continueGroundGuardWhileHeld']=True
    (out/'policy.json').write_text(json.dumps(policy))
    object_domain={'schemaVersion':2,'hitStateObjects':[711],'targetStateRuntime':True,'targetBindRuntime':True}
    if fault=='without':object_domain.pop('targetBindRuntime')
    (out/'domain.json').write_text(json.dumps({'schemaVersion':1,'entryPostures':['S'],'nativeTerminals':{'0':'Standing'},'sourceObjects':object_domain}))
    target=out/'generated'
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','workshop.def',
        '--source-domain',str(out/'domain.json'),'--policy',str(out/'policy.json'),'--fighter-id',name,'--visual-id',f'owned-{name.lower()}',
        '--load-resources','--output',str(target)],cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},check=True)
    return target


if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--issuer',action='store_true');p.add_argument('--mode',default='hit')
    p.add_argument("--coord",default="320,240")
    a=p.parse_args();print(generate(a.out,a.issuer,a.mode,def_coord=a.coord))
