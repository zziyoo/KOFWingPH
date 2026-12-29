"""Original F45 source -> unified whole-character CLI. Never patch generated plans."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile
from component_acceptance import ROOT, FIX, sff
from runtime_acceptance import archive_write


def controller(state, title, kind, condition, fields=''):
    return f'[State {state}, {title}]\ntype={kind}\ntrigger1={condition}\n{fields}\n'


def sources(*, actor=False, copies=2, hp=40, immune=False, select_filter=False):
    header='; NewKOF original TargetWorkshop. No third-party character source/assets.\n'
    header+='[Statedef -2]\n'
    header+=controller(-2,'bounded source allocation','Helper',f'NumHelper(711)<{copies}',f'helpertype=normal\nid=711\nstateno={802 if actor else 800}\nkeyctrl=0\npostype=p1\npos={358 if immune or select_filter else 0},0')
    header+='[Command]\nname="strike"\ncommand=x\ntime=1\n[Statedef -1]\n'
    header+=controller(-1,'actual input','ChangeState','ctrl && statetype=S && command="strike"','value=100')
    header+='[Statedef 100]\ntype=S\nmovetype=A\nphysics=N\nanim=100\nctrl=0\n'
    header+=controller(100,'observe before contact','VarSet','1','var(0)=NumTarget')
    header+=controller(100,'read actual life','VarSet','NumTarget>0','var(1)=(Target,Life)')
    header+=controller(100,'read actual posture','VarSet','NumTarget>0','var(2)=((Target,MoveType)=H)')
    header+=controller(100,'explicit selection count','VarSet','1','var(4)=NumTarget(27)')
    header+=controller(100,'negative wildcard count','VarSet','1','var(5)=NumTarget(-7)')
    header+=controller(100,'explicit selection life','VarSet','NumTarget(27)>0','var(6)=(Target(27),Life)')
    header+=controller(100,'indexed actual local state','VarSet','NumTarget(27)>1','var(7)=(Target(27,1),StateNo)')
    header+=controller(100,'actual successor motion','PosAdd','(Target,Life)<1000','triggerall=NumTarget>0\ntriggerall=time=3\nx=3')
    header+=controller(100,'first real attack','HitDef','time=1',
        'id=27\nattr=S, NA\ndamage=11,0\nguardflag=MA\nhitflag=MAF\npausetime=0,0\nground.hittime=18\nguard.hittime=18\nground.velocity=0\nguard.velocity=0\ngetpower=0,0\ngivepower=0,0')
    header+=controller(100,'explicit release','TargetDrop','time=8' if select_filter else 'time=4','excludeid=27\nkeepone=0' if select_filter else '')
    header+=controller(100,'same list after release','VarSet','1','var(3)=NumTarget')
    header+=controller(100,'new contact epoch','MoveHitReset','time=6')
    header+=controller(100,'second real attack after release','HitDef','time=6' if select_filter else 'time=6 && NumTarget=0',
        'id=29\nattr=S, NA\ndamage=13,0\nguardflag=MA\nhitflag=MAF\npausetime=0,0\nground.hittime=18\nguard.hittime=18\nground.velocity=0\nguard.velocity=0\ngetpower=0,0\ngivepower=0,0')
    header+=controller(100,'actual action exit','ChangeState','animtime=0','value=0\nctrl=1')
    if actor:
        header+='[Statedef 802]\ntype=S\nmovetype=A\nphysics=N\nanim=802\n'
        header+=controller(802,'birth life','LifeSet','time=0','value=40\npersistent=0')
        header+=controller(802,'source count','VarSet','1','var(0)=NumTarget')
        header+=controller(802,'actual target life','VarSet','NumTarget>0','var(1)=(Target,Life)')
        header+=controller(802,'target controlled successor','VarSet','(Target,Life)<1000','triggerall=NumTarget>0\nvar(2)=77')
        if immune:header+=controller(802,'source protection','NotHitBy','time=0','value=SCA,NA,SA,HA\ntime=20')
        header+=controller(802,'real independent attack','HitDef','time=1',
            'id=37\nattr=S, NA\ndamage=7,0\nguardflag=MA\nhitflag=MAF\npausetime=0,0\nground.hittime=18\nguard.hittime=18\nground.velocity=0\nguard.velocity=0\ngetpower=0,0\ngivepower=0,0')
        header+=controller(802,'own explicit release','TargetDrop','time=4')
        header+=controller(802,'same list released count','VarSet','1','var(3)=NumTarget')
        header+=controller(802,'source retirement','DestroySelf','time=19')
    else:
        header+='[Statedef 800]\ntype=S\nmovetype=I\nphysics=N\nanim=800\n'
        header+=controller(800,'birth life','LifeSet','time=0',f'value={hp}\npersistent=0')
        header+=controller(800,'own birth variable','VarSet','time=0','var(0)=0')
        for state,posture in [(5000,'S'),(5010,'C'),(5020,'A'),(150,'S'),(152,'C'),(154,'A')]:
            header+=f'[Statedef {state}]\ntype={posture}\nmovetype=H\nphysics=N\nanim={state}\n'
            header+=controller(state,'real entry controller','VarSet','time=0',f'var(0)={state}')
            header+=controller(state,'source KO destruction','DestroySelf','alive=0 && time>=8')
            header+=controller(state,'source recovery','SelfState','GetHitVar(hittime)<=0 && time>=10','value=801')
        header+='[Statedef 801]\ntype=S\nmovetype=I\nphysics=N\nanim=801\n'
        header+=controller(801,'actual recovery marker','VarSet','time=0','var(0)=801')
    air=''
    for action in (9000,9001,9002,9003,800,801,5000,5010,5020,150,152,154):
        air+=f'[Begin Action {action}]\n'
        if action==800:air+='Clsn2Default: 1\nClsn2[0]=-10,-45,10,0\n'
        air+='1800,0,0,0,20\n'
    air+='[Begin Action 100]\nClsn2Default: 1\nClsn2[0]=-10,-45,10,0\n1800,0,0,0,1\n'
    air+='Clsn1: 1\nClsn1[0]=2,-54,54,-2\n1800,1,0,0,3\n1800,0,0,0,2\n'
    air+='Clsn1: 1\nClsn1[0]=2,-54,54,-2\n1800,1,0,0,3\n1800,0,0,0,11\n'
    air+='[Begin Action 802]\nClsn2Default: 1\nClsn2[0]=-10,-45,10,0\n1800,0,0,0,1\nClsn1: 1\nClsn1[0]=2,-54,54,-2\n1800,1,0,0,3\n1800,0,0,0,16\n'
    if select_filter:air=air.replace('Clsn1[0]=2,-54,54,-2\n1800,1,0,0,3\n1800,0,0,0,11','Clsn1[0]=388,-54,412,-2\n1800,1,0,0,3\n1800,0,0,0,11')
    if immune:air=air.replace('Clsn1[0]=2,-54,54,-2\n1800,1,0,0,3\n1800,0,0,0,16','Clsn1[0]=400,-54,452,-2\n1800,1,0,0,3\n1800,0,0,0,16')
    return header,air


def generate(out, **options):
    out=Path(out);out.mkdir(parents=True,exist_ok=False)
    source,air=sources(**options)
    archive=out/'target-workshop-owned.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        archive_write(z,'Owned/workshop.def','[Info]\nname=TargetWorkshop\nauthor=NewKOF original\nmugenversion=1.0\nlocalcoord=320,240\n[Files]\ncmd=workshop.cns\nanim=workshop.air\nsprite=workshop.sff\n')
        archive_write(z,'Owned/workshop.cns',source);archive_write(z,'Owned/workshop.air',air);archive_write(z,'Owned/workshop.sff',sff())
    policy=json.loads((FIX/'policy.json').read_text());policy['fighter']['continueGroundGuardWhileHeld']=True
    (out/'policy.json').write_text(json.dumps(policy))
    domain={'schemaVersion':1,'entryPostures':['S'],'nativeTerminals':{'0':'Standing'},
            'sourceObjects':{'schemaVersion':2}}
    if not options.get('actor'):domain['sourceObjects']['hitStateObjects']=[711]
    (out/'domain.json').write_text(json.dumps(domain))
    dest=out/'generated'
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','workshop.def',
        '--source-domain',str(out/'domain.json'),'--policy',str(out/'policy.json'),'--fighter-id','TargetWorkshop',
        '--visual-id','owned-target-workshop','--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},check=True)
    report=json.loads((dest/'import-report.json').read_text())
    if report['gaps']:raise ValueError(json.dumps(report['gaps'],ensure_ascii=False))
    if not all(c['finalLinked'] for c in report['objectComponents']['components']):raise ValueError('Original graph is not fully linked')
    return dest


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True)
    p.add_argument('--select-filter',action='store_true');p.add_argument('--immune',action='store_true');p.add_argument('--actor',action='store_true');p.add_argument('--copies',type=int,default=2);p.add_argument('--hp',type=int,default=40)
    args=p.parse_args();print(generate(args.out,actor=args.actor,copies=args.copies,hp=args.hp,immune=args.immune,select_filter=args.select_filter))
