"""Build an original multi-phase source archive through the single whole-character CLI."""
import argparse
import io
import json
import math
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import wave
import zipfile
from component_acceptance import ROOT,FIX,sff
from winner_outro_acceptance import split_original_root_cmd

def archive_write(archive,name,payload):
    info=zipfile.ZipInfo(name,(1980,1,1,0,0,0));info.compress_type=zipfile.ZIP_DEFLATED
    info.external_attr=0o100600<<16
    archive.writestr(info,payload)

def snd():
    memory=io.BytesIO()
    with wave.open(memory,'wb') as w:
        w.setnchannels(1);w.setsampwidth(2);w.setframerate(22050)
        w.writeframes(b''.join(struct.pack('<h',int(2000*math.sin(2*math.pi*660*t/22050))) for t in range(1102)))
    sample=memory.getvalue();header=bytearray(24);header[:12]=b'ElecbyteSnd\0'
    struct.pack_into('<II',header,16,1,24)
    return bytes(header)+struct.pack('<IIii',0,len(sample),9,0)+sample

def full_combat_sources(base,runtime):
    """Assemble one authored source, before IR/compilation; never touch generated configuration."""
    chain=(ROOT/'tests/fixtures/r19-f9/chain.cns').read_text()
    chain=chain.replace('command=a\ntime=1','command=b\ntime=1',1)
    chain=chain.replace('command=/F+x','command=/F+a').replace('command=x\ntime=1','command=a\ntime=1')
    chain=chain.replace('[Statedef 181]\ntype=S\nmovetype=I','[Statedef 181]\ntype=S\nmovetype=A')
    chain=re.sub(r'\[State 181, early recovery control\].*?(?=\[State 181, return control\])','',chain,flags=re.S)
    root_hit='''[State 181, short original root strike]
type=HitDef
trigger1=time=2
attr=S, NA
damage=3,1
guardflag=MA
hitflag=MAF
pausetime=1,2
guard.pausetime=1,2
ground.hittime=12
guard.hittime=6
ground.velocity=0
guard.velocity=0
getpower=10,5
givepower=5,3
'''
    chain=chain.replace('[State 181, return control]',root_hit+'[State 181, return control]')
    effect='''[State 188, authored effect before the dynamic attack]
type=Explod
trigger1=time=0
anim=3300
id=88
pos=4,-20
bindtime=1
removetime=8
ownpal=1
'''
    chain=chain.replace('[State 188, dynamic attack]',effect+'[State 188, dynamic attack]')
    chain=chain.replace('trigger1=time=1\nattr=S, NA','trigger1=time=1 && NumExplod(88)=1\nattr=S, NA')
    chain=chain.replace('7+var(8)+var(7)+(helper(61),var(2)),2','7+var(8)+var(7)+(helper(61),var(2))+NumExplod(88),2')
    cancel='''[State -1, original contact-confirmed cancel]
type=ChangeState
triggerall=statetype=S
triggerall=stateno=410
triggerall=var(8)=5
triggerall=time>=5 && time<=10
trigger1=movecontact && command="direct"
value=188
'''
    headers=[];positive=[];negative={-1:[], -2:[]}
    for text in (base,chain,runtime):
        blocks=list(re.finditer(r'^\[Statedef\s+(-?\d+)\]\s*$',text,re.M|re.I))
        headers.append(text[:blocks[0].start()])
        for i,match in enumerate(blocks):
            block=text[match.start():blocks[i+1].start() if i+1<len(blocks) else len(text)]
            number=int(match[1])
            if number<0:negative.setdefault(number,[]).append(block[block.index('\n')+1:])
            else:positive.append(block)
    negative[-1].append(cancel)
    code='\n'.join(headers)+''.join(f'\n[Statedef {n}]\n'+''.join(rows) for n,rows in sorted(negative.items()))+'\n'.join(positive)
    air=(ROOT/'tests/fixtures/r19-f9/global.air').read_text()
    air=air.replace('[Begin Action 1801]\n1800,0,0,0,4','''[Begin Action 1801]
Clsn2Default:1
Clsn2[0]=-17,-83,17,0
1800,0,0,0,2
Clsn1:1
Clsn1[0]=4,-68,20,-15
1800,1,0,0,1
1800,0,0,0,1''')
    return code,air

def object_hitdef_source(source):
    # Own-scope writes straddle the HitDef on the activation tick. A later
    # contact, freeze, or restore must not reevaluate the post-write value.
    where='[State 802, independent attack]'
    before='[State 802, own initial]\ntype=VarSet\ntrigger1=time=0\nv=9\nvalue=0\n'
    before+='[State 802, own before attack]\ntype=VarSet\ntrigger1=time=2\nv=9\nvalue=4\n'
    after='[State 802, own after attack]\ntype=VarSet\ntrigger1=time=2\nv=9\nvalue=8\n'
    assert source.count(where)==1
    first,body=source.split(where)
    return first+before+where+body.replace('damage=18,2','damage=13+var(9)+(root,var(8)),var(9)',1).replace(
        'pausetime=3,5\nguard.pausetime=1,2','pausetime=var(9),var(9)+1\nguard.pausetime=var(9)/2,var(9)+2',1).replace(
        '[State 802, initialize provider]',after+'[State 802, initialize provider]',1)

def root_cmd_source(source,*,edge=False,clock=False):
    f=ROOT/'tests/fixtures/r19-f40'
    anchor='[State -2, reset provider observation'
    assert source.count(anchor)==1
    actor='damage=13+var(9)+(root,var(8)),var(9)'
    assert source.count(actor)==1
    source=source.replace(actor,actor.replace('var(8)','var(41)'))
    cmd=(ROOT/'tests/fixtures/r19-f42/clock.cmd' if clock else ROOT/'tests/fixtures/r19-f41/edge.cmd' if edge else f/'focus.cmd').read_text()
    return cmd+source.replace(anchor,(f/'writer.cns').read_text()+anchor)

def generate(out,*,phase_exit=False,long_outro=False,full_combat=False,object_hitdef=False,root_cmd=False,root_edge=False,root_clock=False,object_filter=False,filter_control=False,actor_filter=None):
    out.mkdir(parents=True,exist_ok=False)
    source,cmd=split_original_root_cmd((ROOT/'tests/fixtures/r19-f31/winner.cns').read_text())
    if long_outro and not phase_exit:raise ValueError('extended content requires its explicit phase exit policy')
    if long_outro:source=source.replace('trigger1=time=12','trigger1=time=300')
    runtime=(ROOT/'tests/fixtures/r19-f35/runtime.cns').read_text()
    if phase_exit:
        runtime='[NewKOF.RoundExit.v1]\nnominalTicks=20\nmaximumTicks=380\nfadeTicks=4\nskipAfterTicks=12\n'+runtime
        runtime=runtime.replace('[State 761, released by real effect count and inherited variable]', '[State 761, defer fade during the source effect]\ntype=AssertSpecial\ntrigger1=time<7\nflag=roundnotover\n[State 761, protect the first effect ticks against skipping]\ntype=AssertSpecial\ntrigger1=time<5\nflag=roundnotskip\n[State 761, released by real effect count and inherited variable]')
    base=(FIX/'lantern.cns').read_text()+'\n'+cmd
    extra_air=''
    if full_combat:base,extra_air=full_combat_sources(base,runtime)
    if object_hitdef:
        if not full_combat:raise ValueError("object activation requires full combat")
        base=object_hitdef_source(base)
    if root_cmd or root_edge or root_clock:
        if sum((root_cmd,root_edge,root_clock))>1: raise ValueError("choose one source CMD fixture")
        if not object_hitdef:raise ValueError('the F40 acceptance fixture requires the F39 live actor')
        base=root_cmd_source(base,edge=root_edge,clock=root_clock)
    if object_filter or filter_control or actor_filter:
        if not object_hitdef or sum(bool(x) for x in (object_filter,filter_control,actor_filter))!=1:
            raise ValueError('use one authored contact variant')
        site='[State 411, actual root strike]'
        assert base.count(site)==1
        pre,post=base.split(site)
        base=pre+site+post.replace('attr=S, NA','attr=S, SA',1)
    if object_filter:
        if not object_hitdef:raise ValueError('source qualification fixture needs the owned combat body')
        site='[State 802, independent attack]'
        assert base.count(site)==1
        base=base.replace(site,'[State 802, owned contact filter]\ntype=NotHitBy\ntrigger1=time=0\nvalue=C,NA\ntime=4\n'+site)
    if actor_filter:
        variants={
            "empty-hitby":("Time<=3","","value2=\n"),
            "empty-hitby-always":("1","","value2=\n"),
            "empty-hitby-duration":("1","","value2=\ntime=2\n"),
            "empty-hitby-missing":("1","",""),
            "empty-hitby-nonempty":("1","S,NA","value2=\n"),
            "empty-hitby-other-slot":("1","","value2=S,NA\n"),
            "empty-hitby-ignore":("1","","value2=\nignorehitpause=1\n"),
            "refresh":("Time<=3","C,NA",""),
            "posture":("Time<=3","S",""),
            "always":("1","C,NA",""),
            "bad-duration":("Time<=3","C,NA","time=2\n"),
            "bad-class":("Time<=3","C,AT",""),
            "bad-stop":("Time<=3","C,NA","ignorehitpause=1\n"),
            "bad-root-read":("Time<=3","C,NA",""),
            "bad-local-call":("Time<=3","C,NA",""),
            "bad-target":("Time<=3","C,NA",""),
            "bad-damage-policy":("Time<=3","C,NA",""),
            "bad-retained-policy":("Time<=3","C,NA",""),
            "bad-counter-policy":("Time<=3","C,NA",""),
            "own-stop-live":("Time<=3","C,NA",""),
            "own-stop-held":("Time<=3","C,NA",""),
            "own-stop-posture":("Time<=3","C",""),
            "own-stop-live-posture":("Time<=3","C",""),
        }
        condition,attribute,extra=variants[actor_filter]
        site='[State 802, independent attack]'
        assert base.count(site)==1
        controller_type="HitBy" if actor_filter.startswith("empty-hitby") else "NotHitBy"
        slot_label="slot" if controller_type=="HitBy" else "negative slot"
        base=base.replace(site,f'[State 802, controller-refreshed own {slot_label}]\ntype={controller_type}\n'
                              f'trigger1={condition}\nvalue={attribute}\n{extra}'+site)
        value={"bad-root-read":"(Root,Var(41))","bad-local-call":"Abs(Var(9))"}.get(actor_filter)
        if value:
            base=base.replace(site,f'[State 802, value outside the pure early pass]\ntype=VarSet\ntrigger1=1\nv=10\nvalue={value}\n'+site)
        if actor_filter=="bad-target":
            at='[State 411, actual action exit]'
            assert base.count(at)==1
            base=base.replace(at,'[State 411, owned target cleanup]\ntype=TargetDrop\ntrigger1=Time=3\nexcludeid=-1\nkeepone=0\n'+at)
        if actor_filter.startswith("own-stop-"):
            # This changes source controllers, never the generated runtime data.
            # Only the victim freezes: an ordinary root actually activates a second HitDef.
            first='[State 411, actual root strike]'
            end='[State 411, actual action exit]'
            assert base.count(first)==base.count(end)==1
            start,rest=base.split(first); hit,finish=rest.split(end)
            assert hit.count("pausetime=2,3")==hit.count("trigger1=time=4")==1
            pause=0 if actor_filter.startswith("own-stop-live") else 6
            held=hit.replace("pausetime=2,3",f"pausetime=0,{pause}",1)
            second=hit.replace("time=4","time=5",1).replace("damage=13,1","damage=5,1",1).replace("pausetime=2,3","pausetime=0,0",1)
            rearm='[State 411, explicit rearm]\ntype=MoveHitReset\ntrigger1=time=5\n'
            if actor_filter.endswith("-posture"):
                rearm+='[State 411, now live crouching]\ntype=StateTypeSet\ntrigger1=time=5\nstatetype=C\n'
            base=start+first+held+rearm+'[State 411, second authored root strike]'+second+end+finish
    archive=out/'original-runtime.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        if root_clock:archive_write(z,'Owned/input.cns','[Constants]\ninput.pauseonhitpause=1\n')
        archive_write(z,'Owned/lantern.def',(FIX/'lantern.def').read_text()+('\ncns=input.cns\n' if root_clock else '')+'\nst=winner.cns\n'+('' if full_combat else 'st2=runtime.cns\n')+'sound=owned.snd\n')
        archive_write(z,'Owned/lantern.cns',base)
        archive_write(z,'Owned/winner.cns',source)
        if not full_combat:archive_write(z,'Owned/runtime.cns',runtime)
        archive_write(z,'Owned/lantern.air','\n'.join((ROOT/p).read_text() for p in
            ['tests/fixtures/r19-f23/lantern.air','tests/fixtures/r19-f32/winner.air','tests/fixtures/r19-f35/runtime.air'])+'\n'+extra_air)
        archive_write(z,'Owned/lantern.sff',sff());archive_write(z,'Owned/owned.snd',snd())
    policy=json.loads((FIX/'policy.json').read_text());policy['soundResources']={'9,0':'res://data/characters/owned-runtime/sounds/9-0.wav'}
    policy['fighter']['continueGroundGuardWhileHeld']=True
    if actor_filter=="bad-damage-policy":
        policy["attack"]["dynamicDamage"]={"normalBase":11,"counterBase":14,"useContactDivisor":False,"useVariance":False}
    if actor_filter=="bad-retained-policy":
        policy["attack"]["retainedHitDef"]={"identity":"owned-legacy","ticks":[2],"onlyWhileUnconfirmed":False}
    if actor_filter=="bad-counter-policy":
        policy["attack"]["counterDamage"]=99
    policy_path=out/'policy.json';policy_path.write_text(json.dumps(policy))
    dest=out/'generated'
    domain=json.loads((FIX/'domain.json').read_text())
    if full_combat:domain['routeModel']='E3'
    domain_path=out/'domain.json';domain_path.write_text(json.dumps(domain))
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(domain_path),'--policy',str(policy_path),'--fighter-id','LanternPilot',
        '--visual-id','owned-runtime','--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},check=True)
    report=json.loads((dest/'import-report.json').read_text())
    assert not report['gaps'],report['gaps']
    assert all(c['finalLinked'] for c in report['objectComponents']['components'])
    return dest

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True)
    p.add_argument('--phase-exit',action='store_true');p.add_argument('--long-outro',action='store_true');p.add_argument('--full-combat',action='store_true')
    p.add_argument("--filter-control",action="store_true")
    p.add_argument("--actor-filter",choices=("empty-hitby","empty-hitby-always","empty-hitby-duration","empty-hitby-missing","empty-hitby-nonempty","empty-hitby-other-slot","empty-hitby-ignore","refresh","posture","always","bad-duration","bad-class","bad-stop","bad-root-read","bad-local-call","bad-target","bad-damage-policy","bad-retained-policy","bad-counter-policy","own-stop-live","own-stop-held","own-stop-posture","own-stop-live-posture"))
    p.add_argument("--object-filter",action="store_true")
    p.add_argument("--object-hitdef",action="store_true")
    p.add_argument("--root-clock",action="store_true")
    p.add_argument("--root-cmd",action="store_true")
    p.add_argument("--root-edge",action="store_true")
    a=p.parse_args();print(generate(a.out,phase_exit=a.phase_exit,long_outro=a.long_outro,full_combat=a.full_combat,object_hitdef=a.object_hitdef,root_cmd=a.root_cmd,root_edge=a.root_edge,root_clock=a.root_clock,object_filter=a.object_filter,filter_control=a.filter_control,actor_filter=a.actor_filter))
