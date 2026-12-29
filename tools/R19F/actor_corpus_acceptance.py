"""Original F47 paired-opponent fixture; import real CNS/AIR/SFF, not edited sidecars."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile

from component_acceptance import ROOT, FIX, sff
from runtime_acceptance import archive_write
from target_acceptance import controller, sources


def generate(out: Path, actor: bool, fault: str = '', guard_entry: bool = False, *, def_coord: str = "320,240") -> Path:
    out.mkdir(parents=True, exist_ok=False)
    src, air = sources(copies=1)
    if actor:
        src=src.replace('pos=0,0','pos=36,0',1)
        initial=120 if guard_entry else 820
        src=src.replace('[Statedef 5000]',controller(800,'enter authored state','ChangeState','time=0',f'value={initial}')+'[Statedef 5000]',1)
        unsupported={'recoveryTurn':('Turn',''),'recoveryVelSet':('VelSet','x=1'),
            'recoveryVelAdd':('VelAdd','x=1'),'recoveryPosAdd':('PosAdd','x=1')}
        if fault in unsupported:
            kind,fields=unsupported[fault]
            src+=controller(801,'unproved recovery movement',kind,'time=0',fields)
        if fault=='recoveryHeadVelocity':
            src=src.replace('[Statedef 801]\n','[Statedef 801]\nvelset=1,0\n',1)
        src+=controller(801,'resume attack through own graph','ChangeState','time=1','value=820')
        src+='[Statedef 820]\ntype=S\nmovetype=A\nphysics=N\nanim=820\n'
        src+=controller(820,'state entry marker','VarSet','time=0','var(1)=820')
        src+=controller(820,'actual own attack','HitDef','time=3' if fault=='activation' else 'time=4',
            'id=61\nattr=S, NA\ndamage=7,1\nguardflag=MA\nhitflag=MAF\npausetime=3,2\nground.hittime=3\nguard.hittime=3\nground.velocity=0\nguard.velocity=0\ngetpower=0,0\ngivepower=0,0')
        if fault!='exit':src+=controller(820,'authored exit','ChangeState','time=11','value=801')
        air+='[Begin Action 820]\nClsn2Default: 1\nClsn2[0]=-11,-43,11,0\n1800,0,0,0,4\n'
        air+='Clsn1: 1\nClsn1[0]=4,-52,82,-2\n1800,1,0,0,3\n1800,0,0,0,5\n'
        if guard_entry:
            src+='[Statedef 120]\ntype=S\nmovetype=I\nphysics=N\nanim=120\n'
            src+=controller(120,'return from authored standing guard','ChangeState','time=8','value=820')
            air+='[Begin Action 120]\nClsn2Default: 1\nClsn2[0]=-11,-43,11,0\n1800,0,0,0,12\n'
        if fault=='inactiveAttack':air=air.replace('[Begin Action 801]\n','[Begin Action 801]\nClsn1Default: 1\nClsn1[0]=2,-40,40,-2\n')
    else:
        src=src.replace('pausetime=0,0','pausetime=0,5')
    name='CorpusActor' if actor else 'CorpusOpponent'
    archive=out/'original.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        archive_write(z,'Owned/workshop.def',f'[Info]\nname={name}\nauthor=NewKOF original\nmugenversion=1.0\nlocalcoord={def_coord}\n'
            '[Files]\ncmd=workshop.cns\nanim=workshop.air\nsprite=workshop.sff\n')
        archive_write(z,'Owned/workshop.cns',src)
        archive_write(z,'Owned/workshop.air',air)
        archive_write(z,'Owned/workshop.sff',sff())
    policy=json.loads((FIX/'policy.json').read_text());policy['fighter']['continueGroundGuardWhileHeld']=True
    (out/'policy.json').write_text(json.dumps(policy))
    object_domain={'schemaVersion':2,'hitStateObjects':[711]}
    if actor and fault!='notOptedIn':object_domain['attackStateObjects']=[711]
    (out/'domain.json').write_text(json.dumps({'schemaVersion':1,'entryPostures':['S'],'nativeTerminals':{'0':'Standing'},'sourceObjects':object_domain}))
    target=out/'generated'
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','workshop.def',
        '--source-domain',str(out/'domain.json'),'--policy',str(out/'policy.json'),'--fighter-id',name,'--visual-id',f'owned-f47-{name.lower()}',
        '--load-resources','--output',str(target)],cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},check=True)
    return target


if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--actor',action='store_true')
    p.add_argument('--guard-entry',action='store_true')
    p.add_argument("--coord",default="320,240")
    a=p.parse_args();print(generate(a.out,a.actor,guard_entry=a.guard_entry,def_coord=a.coord))
