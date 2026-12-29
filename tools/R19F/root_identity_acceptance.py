"""Original two-root identity fixtures generated via the unified archive CLI."""
import argparse,json,os,subprocess,sys,zipfile
from pathlib import Path
from component_acceptance import ROOT,FIX,sff

SOURCE='''[Statedef -2]
[State -2, reset identity outcome]
type=VarSet
trigger1=1
var(20)=0
[State -2, own source and enemy author]
type=VarSet
triggerall=name="aMBer actor"
trigger1=enemy,authorname="RED LAB"
var(20)=7
[State -2, reset peer result]
type=VarSet
trigger1=1
var(21)=0
[State -2, peer name differs]
type=VarSet
trigger1=enemy(0),name!="AMBER ACTOR"
var(21)=9
[State -2, reset author result]
type=VarSet
trigger1=1
var(22)=0
[State -2, own original author, not display label]
type=VarSet
trigger1=authorname="bLUE LaB"
var(22)=4
'''

def generate(out,case='amber'):
    out.mkdir(parents=True,exist_ok=False)
    domain=json.loads((FIX/'domain.json').read_text())
    if case!='disabled':domain['sourceObjects']['rootIdentityPredicates']=True
    src=(FIX/'lantern.cns').read_text().replace('[Statedef -1]',SOURCE+'[Statedef -1]',1)
    names=('Cobalt Actor','Red Lab') if case in ('cobalt','provider') else ('Amber Actor','Blue Lab')
    if case=='nonascii':names=('天蓝','Blue Lab')
    definition=(FIX/'lantern.def').read_text().replace('name=LanternPilot','name="'+names[0]+'"\ndisplayname="Unrelated Display Label"',1).replace(
        'author=NewKOF original test project','author="'+names[1]+'"',1)
    if case=='missing':definition=definition.replace('author="Blue Lab"\n','')
    if case=='duplicate':definition=definition.replace('name="Amber Actor"','name="Amber Actor"\nname="Different actor"',1)
    if case=='unquoted':definition=definition.replace('name="Amber Actor"','name=Amber Actor',1)
    if case=='p2':src=src.replace('enemy(0),name','p2name',1)
    if case=='enemy1':src=src.replace('enemy(0),name','enemy(1),name',1)
    if case=='near':src=src.replace('enemy(0),name','enemynear,name',1)
    if case=='literal':src=src.replace('name="aMBer actor"','name=A',1)
    if case=='self-only':src=src.replace('enemy,authorname','authorname',1).replace('enemy(0),name','name',1)
    if case=='provider':src=(FIX/'lantern.cns').read_text()
    dp=out/'domain.json';dp.write_text(json.dumps(domain))
    archive=out/'original.zip'
    with zipfile.ZipFile(archive,'w',compression=zipfile.ZIP_DEFLATED) as z:
        z.writestr('owned/lantern.def',definition)
        z.writestr('owned/lantern.cns',src)
        air=(FIX/'lantern.air').read_text()
        if case=='resource-gap':air+='\n[Begin Action 80219]\n48842,17,0,0,3\n'
        z.writestr('owned/lantern.air',air)
        z.writestr('owned/lantern.sff',sff())
    target=out/'generated'
    fighter_id='RootIdentityCobalt' if case in ('cobalt','provider') else 'RootIdentityAmber'
    result=subprocess.run([sys.executable,'-B','-m','mugen_importer.combat','--archive',str(archive),
        '--source-domain',str(dp),'--policy',str(FIX/'policy.json'),'--fighter-id',fighter_id,
        '--visual-id',fighter_id.lower(),'--load-resources','--emit-source-ir','--output',str(target)],
        cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if result.returncode:raise ValueError(result.stderr+result.stdout)
    return target

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--case',default='amber')
    a=p.parse_args();print(generate(a.out,a.case))
