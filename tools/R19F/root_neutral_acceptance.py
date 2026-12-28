import argparse,json,os,subprocess,sys,zipfile
from pathlib import Path
from component_acceptance import FIX, ROOT, sff

def generate(out: Path, fault: str='', *, def_info: str='localcoord=320,240', standing: bool=False):
    out.mkdir(parents=True, exist_ok=False)
    original=(FIX/'lantern.cns').read_text()
    # The selected neutral state is not zero and is not a CMD route.
    src=original.replace('value=0\nctrl=1','value=17\nctrl=1')
    src=src.replace('[Statedef -1]','[Statedef -2]\n[State -2, actual global qualification]\ntype=VarSet\ntrigger1=1\nvar(20)=1\n[Statedef -1]')
    src=src.replace('trigger1=ctrl && command="release lantern"', 'triggerall=var(20)=1\ntrigger1=ctrl && command="release lantern"')
    if fault.startswith('q161-'):
        # Two routes share one physical command; the preceding narrow route
        # and its fallback must be validated as one competition group.
        src='[Size]\nground.front=10\nground.back=8\nair.front=13\nair.back=9\n'+src
        src=src.replace('trigger1=ctrl && command="reverse lantern"',
                        'triggerall=var(20)=1\ntrigger1=ctrl && command="release lantern"')
        if fault!='q161-conflict':
            src=src.replace('trigger1=ctrl && command="release lantern"\nvalue=410',
                            'trigger1=ctrl && command="release lantern" && p2bodydist x < 32\nvalue=410')
        if fault=='q161-missing':
            src=src.replace('[Statedef 411]\ntype=S\nmovetype=A\nphysics=N\nctrl=0\nanim=1811',
                            '[Statedef 411]\ntype=S\nmovetype=A\nphysics=N\nctrl=0\nanim=99911')
        if fault=='q161-unknown-target':
            src=src.replace('trigger1=ctrl && command="release lantern"\nvalue=411',
                            'trigger1=ctrl && command="release lantern"\nvalue=99912')
    if fault=='automatic-route':
        src=src.replace('[Statedef -1]', '[Statedef -1]\n[State -1, automatic entry without command]\ntype=ChangeState\ntrigger1=var(20)=1 && stateno!=17\nvalue=17\nctrl=1')
    if fault=='cancel' or fault.startswith('f51-'):
        src=src.replace('trigger1=ctrl && command="reverse lantern"',
            'triggerall=command="reverse lantern"\ntriggerall=stateno=410\ntriggerall=time<=10\ntrigger1=time>=7 && movehit')
        src='[Size]\nground.front=10\nground.back=8\nair.front=13\nair.back=9\n'+src
    if fault.startswith('f51-'):
        writer='[State -2, baseline gate]\ntype=VarSet\ntrigger1=1\nvar(24)=0\n[State -2, live one-frame gate]\ntype=VarSet\ntrigger1=gametime=4\nvar(24)=1\n'
        src=src.replace('[Statedef -1]',writer+'[Statedef -1]')
        route='[State -1, player-independent return]\ntype=ChangeState\ntriggerall=var(24)=1\ntrigger1=stateno=410\nvalue=17\nctrl=1\n'
        if fault=='f51-noe3':
            src=src.replace('triggerall=command="reverse lantern"\ntriggerall=stateno=410\ntriggerall=time<=10\ntrigger1=time>=7 && movehit',
                'trigger1=ctrl && command="reverse lantern"')
        if fault=='f51-current':
            src=src.replace('[State 410, actual action exit]', '[State 410, confirmed autonomous successor]\ntype=ChangeState\ntrigger1=time=8 && movehit\nvalue=411\n[State 410, actual action exit]')
        if fault=='f51-clock-range':route=route.replace('stateno=410','stateno=410 && time=10000000')
        if fault=='f51-walk':route=route.replace('stateno=410','stateno=21')
        if fault=='f51-unknown':route=route.replace('var(24)','var(59)')
        if fault=='f51-holdctrl':route=route.replace('ctrl=1','ctrl=0')
        if fault=='f51-index':route=route.replace('trigger1=stateno=410','trigger1=stateno=410 && enemynear(var(58)),stateno=21')
        if fault in ('f51-first','f51-last','f51-competing-cancels','f51-competing-baseline'):
            # Let the two routes genuinely compete after contact in recovery.
            src=src.replace('gametime=4','gametime>=0')
            route=route.replace('stateno=410','stateno=410 && time=8')
        if fault in ('f51-prefix','f51-late-copy'):
            copies='[State -1, copy actual global bank]\ntype=VarSet\ntrigger1=1\nvar(25)=var(24)\n[State -1, copy actual prefix]\ntype=VarSet\ntrigger1=1\nvar(26)=var(25)\n'
            route=route.replace('var(24)','var(26)')
            marker='[State -1, first authored action]' if fault=='f51-prefix' else '[State -1, alternate authored action]'
            src=src.replace(marker,copies+marker)
        pos='[Statedef 410]' if fault in ('f51-last','f51-competing-cancels','f51-competing-baseline') else '[State -1, alternate authored action]'
        src=src.replace(pos,route+pos)
        if fault in ('f51-competing-cancels','f51-competing-baseline'):
            if fault=='f51-competing-baseline':src=src.replace(route,'')
            # Global CMD rank for "answer" comes from its earlier idle route. At Source Time 8
            # the actual -1 order is reverse->411, auto->17, then answer->412.
            src=src.replace('command=y\ntime=1','command=y\ntime=1\nbuffer.time=4\n[Command]\nname="answer lantern"\ncommand=a\ntime=1\nbuffer.time=4')
            src=src.replace('[State -1, first authored action]', '[State -1, earlier idle-only command]\ntype=ChangeState\ntriggerall=statetype=S\ntrigger1=ctrl && command="answer lantern"\nvalue=412\n[State -1, first authored action]')
            src=src.replace('triggerall=time<=10\ntrigger1=time>=7 && movehit','trigger1=time=8')
            src=src.replace('[Statedef 410]', '[State -1, later buffered cancel]\ntype=ChangeState\ntriggerall=statetype=S\ntriggerall=command="answer lantern"\ntriggerall=stateno=410\ntrigger1=time=8\nvalue=412\n[Statedef 410]')
            third=src[src.index('[Statedef 411]'):src.index('[Statedef 701]')].replace('411','412')
            src=src.replace('[Statedef 701]',third+'[Statedef 701]')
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
    definition=(FIX/'lantern.def').read_text().replace('localcoord=320,240',def_info)
    if standing:
        src=src.replace('[Statedef 17]\ntype=S\nmovetype=I\nphysics=N',
            '[Statedef 17]\ntype=S\nphysics=S')
        if fault!='s-no-cns':
            definition=definition.replace('cmd=lantern.cns','cmd=lantern.cns\ncns=lantern.cns')
        friction={'s-bad':'stand.friction=1e500', 's-negative':'stand.friction=-.4',
                  's-duplicate':'stand.friction=.9\nstand.friction=.8',
                  's-ambiguous':'stand.friction=.9\n[Movement]\nstand.friction=.8',
                  's-localized':'stand.friction=.9\n[en.Movement]\nstand.friction=.8',
                  's-default':'','s-zero':'stand.friction=0'}.get(fault,'stand.friction=.85')
        src='[Movement]\n'+friction+'\n'+src
        if fault=='s-z':
            src=src.replace('trigger1=Time=0\nx=0\ny=0','trigger1=Time=0\nx=0\ny=0\nz=0')
        if fault=='s-afterimage':
            src+='[State 17, actual presentation not yet supported]\ntype=AfterImage\ntrigger1=Time=0\ntime=1\n'
        if fault=='s-mode':
            src=src.replace('value=9900','value=ifelse(var(10)=1,9900,9902)')
    if fault=='birth-explicit-header':
        src=src.replace('[Statedef 17]\ntype=S\nmovetype=I\nphysics=N',
                        '[Statedef 17]\ntype=S\nmovetype=I\nphysics=N\nanim=9900')
    archive=out/'original.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        z.writestr('Neutral/lantern.def',definition)
        z.writestr('Neutral/lantern.cns',src)
        z.writestr('Neutral/lantern.air',air)
        z.writestr('Neutral/lantern.sff',sff())
    domain=json.loads((FIX/'domain.json').read_text());domain['nativeTerminals']={'17':'Standing'}
    if fault!='not-opted':domain['rootNeutralState']=17
    if fault=='cancel' or fault.startswith('q161-') or fault.startswith('f51-') and fault!='f51-noe3':domain['routeModel']='E3'
    (out/'domain.json').write_text(json.dumps(domain))
    policy_path=FIX/'policy.json'
    if fault.startswith('birth-'):
        policy=json.loads(policy_path.read_text())
        binding=policy['binding']
        if fault in ('birth-idle','birth-integer','birth-missing','birth-explicit-header'):
            binding.pop('states')
        if fault=='birth-integer':
            binding['schemaVersion']=1
            binding['clips']['idle']=9000
        if fault in ('birth-missing','birth-explicit-header'):
            del binding['clips']['idle']
            binding['fallback']='walk'
        if fault=='birth-alias':
            binding['states']['Standing']='walk'
        if fault=='birth-bad-override':
            binding['states']['Standing']='unknown'
        if fault=='birth-bad-states':
            binding['states']=None
        if fault=='birth-range':
            binding['clips']['idle']['firstFrame']=1
        if fault=='birth-offset':
            binding['clips']['idle']['offsetX']=3
        if fault=='birth-clock':
            binding['clips']['idle']['clock']='other'
        if fault=='birth-not-int':
            binding['clips']['idle']['action']=True
        if fault=='birth-unresolved':
            binding['clips']['idle']['action']=9980
        policy_path=out/'policy.json'
        policy_path.write_text(json.dumps(policy))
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
    p=argparse.ArgumentParser();p.add_argument('--out',type=Path,required=True);p.add_argument('--fault',default='');p.add_argument('--coord',default='320,240');p.add_argument('--standing-s',action='store_true')
    a=p.parse_args();generate(a.out,a.fault,def_info="localcoord="+a.coord,standing=a.standing_s)
