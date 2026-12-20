import argparse,json,os,subprocess,sys,zipfile
from pathlib import Path
from component_acceptance import FIX, ROOT, sff

def generate(out: Path, fault: str=''):
    out.mkdir(parents=True, exist_ok=False)
    original=(FIX/'lantern.cns').read_text()
    # The selected neutral state is not zero and is not a CMD route.
    src=original.replace('value=0\nctrl=1','value=17\nctrl=1')
    src=src.replace('[Statedef -1]','[Statedef -2]\n[State -2, actual global qualification]\ntype=VarSet\ntrigger1=1\nvar(20)=1\n[Statedef -1]')
    src=src.replace('trigger1=ctrl && command="release lantern"', 'triggerall=var(20)=1\ntrigger1=ctrl && command="release lantern"')
    if fault=='automatic-route':
        src=src.replace('[Statedef -1]', '[Statedef -1]\n[State -1, automatic entry without command]\ntype=ChangeState\ntrigger1=var(20)=1 && stateno!=17\nvalue=17\nctrl=1')
    if fault=='cancel':
        src=src.replace('trigger1=ctrl && command="reverse lantern"',
            'triggerall=command="reverse lantern"\ntriggerall=stateno=410\ntriggerall=time<=10\ntrigger1=time>=7 && movehit')
        src='[Size]\nground.front=10\nground.back=8\nair.front=13\nair.back=9\n'+src
    src+='''\n[Statedef 17]
type=S
movetype=I
physics=N
sprpriority=0
[State 17, initial authored transition]
type=ChangeAnim
triggerall=Time=0
trigger1=Anim=9000
value=9900
[State 17, reads the preceding animation]
type=ChangeAnim
triggerall=Time=0
trigger1=Anim=9900
value=9901
[State 17, real entry velocity]
type=VelSet
trigger1=Time=0
x=0
y=0
[State 17, delayed change on the neutral clock]
type=ChangeAnim
trigger1=Time=1
value=9902
[State 17, unreachable on a root]
type=DestroySelf
trigger1=IsHelper
'''
    if fault=='effect':
        src+='[State 17, needs presentation]\ntype=AfterImage\ntrigger1=Time=0\ntime=1\n'
    if fault=='unguarded':
        src=src.replace('trigger1=IsHelper','trigger1=IsHelper || Time=0')
    if fault=='residual':
        src=src.replace('[State 410, source offset bank]',
            '[State 410, unproved persistent source velocity]\ntype=VelSet\ntrigger1=time=1\nx=2\n[State 410, source offset bank]')
    if fault=='no-velocity':
        src=src.replace('[State 17, real entry velocity]\ntype=VelSet\ntrigger1=Time=0\nx=0\ny=0\n','')
    if fault=='motion':
        src=src.replace('trigger1=Time=0\nx=0','trigger1=Time=0\nx=1')
    if fault=='missing-air':
        src=src.replace('value=9902','value=9912')
    air=(FIX/'lantern.air').read_text()+''.join(
        f'\n[Begin Action {n}]\nClsn2Default:1\nClsn2[0]=-17,-83,17,0\n1800,{i},0,0,2\nLoopStart\n1800,{i+1},0,0,2\n'
        for n,i in [(9900,1),(9901,2),(9902,3)])
    if fault=='push':
        # Birth-frame Clsn2 is deliberately too narrow to meet the opponent.
        # Time=1 changes to wide Clsn2 before this frame's native body push.
        air=air.replace('[Begin Action 9901]\nClsn2Default:1\nClsn2[0]=-17,-83,17,0',
            '[Begin Action 9901]\nClsn2Default:1\nClsn2[0]=-2,-83,2,0')
    archive=out/'original.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        z.writestr('Neutral/lantern.def',(FIX/'lantern.def').read_bytes())
        z.writestr('Neutral/lantern.cns',src)
        z.writestr('Neutral/lantern.air',air)
        z.writestr('Neutral/lantern.sff',sff())
    domain=json.loads((FIX/'domain.json').read_text());domain['nativeTerminals']={'17':'Standing'}
    if fault!='not-opted':domain['rootNeutralState']=17
    if fault=='cancel':domain['routeModel']='E3'
    (out/'domain.json').write_text(json.dumps(domain))
    policy_path=FIX/'policy.json'
    if fault=='push':
        policy=json.loads(policy_path.read_text())
        q=lambda x:dict(numerator=x, denominator=1)
        width=dict(front=q(20),back=q(20))
        policy['fighter'].update(groundBodyWidths=width,airBodyWidths=width,originalPush=dict(height=q(90)))
        policy_path=out/'policy.json'
        policy_path.write_text(json.dumps(policy))
    target=out/'generated'
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(out/'domain.json'),'--policy',str(policy_path),'--fighter-id','ReturnPilot',
        '--visual-id','owned-f50-return-pilot','--load-resources','--output',str(target)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},check=True)
    return target

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--fault',default='')
    a=p.parse_args();generate(a.out,a.fault)
