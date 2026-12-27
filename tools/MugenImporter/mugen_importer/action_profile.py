"""Compile one finite, non-attacking source action for an explicit test domain.

This is not whole-character compatibility. The profile declares the source
environment and neutral entry; every active body controller must map exactly.
"""
from copy import deepcopy
import re

from .combat import fields, command, rectangle
from .state200 import read_sections, collision_boxes
from .air import parse_air
from .expressions import evaluate, parse_expression, trigger_expression, ExpressionError
from .source_ir import build_ir, source_sections
from .source_text import source_lines


def integer(text, context=None):
    value=evaluate(parse_expression(text),context or {})
    if not isinstance(value,int):
        raise ValueError('source integer value required; float coercion is not silently applied')
    return value


def validate_air_subset(text, action_id):
    active=False
    for raw in source_lines(text):
        value=raw.partition(';')[0].strip()
        if not value:continue
        match=re.fullmatch(r'\[\s*begin\s+action\s+(-?\d+)\s*\]',value,re.I)
        if match:active=int(match[1])==action_id;continue
        if not active:continue
        if re.fullmatch(r'clsn[12](?:default)?\s*:\s*\d+',value,re.I):continue
        if re.fullmatch(r'clsn[12]\[\s*\d+\s*\]\s*=\s*-?\d+\s*,\s*-?\d+\s*,\s*-?\d+\s*,\s*-?\d+',value,re.I):continue
        parts=[p.strip() for p in value.split(',')]
        while parts and parts[-1]=='':parts.pop()
        if len(parts) not in (5,6) or any(not re.fullmatch(r'-?\d+',s) for s in parts[:5]) or (len(parts)==6 and parts[5].upper() not in ('H','V','HV','VH')):
            raise ValueError('unmapped selected AIR directive/appearance: '+value)


def compile_action_profile(sources, air, policy, profile, entry_state, fighter_id, visual_id):
    return compile_ir_profile(build_ir(sources,air),air,policy,profile,entry_state,fighter_id,visual_id)


def compile_ir_profile(ir, air, policy, profile, entry_state, fighter_id, visual_id):
    if not re.fullmatch(r'[A-Za-z][A-Za-z0-9_-]{0,45}',fighter_id):raise ValueError('invalid fighter ID')
    if not re.fullmatch(r'[a-z0-9_-]+',visual_id):raise ValueError('invalid visual ID')
    candidates=[s for s in ir['states'] if s['number']==entry_state]
    if len(candidates)==1:
        row=dict(candidates[0]['entries'])
        if row.get('movetype','I').upper()=='A':
            from .combat_profile import compile_battle_profile
            return compile_battle_profile(ir,air,policy,profile,entry_state,fighter_id,visual_id)
        # R19-E1: a looping, non-attacking source state is a ground-movement action.
        try:
            action_id=int(row['anim'])
        except (KeyError,ValueError):
            action_id=None
        if action_id is not None:
            looping=[a for a in ir['actions'] if a['action']==action_id]
            if len(looping)==1 and looping[0].get('loop_start') is not None:
                from .source_motion import compile_motion_profile
                return compile_motion_profile(ir,air,policy,profile,entry_state,fighter_id,visual_id)

    return compile_finite_profile(ir, air, policy, profile, entry_state, fighter_id, visual_id)


def compile_finite_profile(ir, air, policy, profile, entry_state, fighter_id, visual_id):
    """Finite non-attacking adapter, also used by the whole-character registry."""
    fighter=deepcopy(policy['fighter'])
    fighter.update(schemaVersion=2,fighterId=fighter_id,displayName=fighter_id,
                   useCommandPriority=True,commands=[],moves=[])
    binding=deepcopy(policy.get('binding',{'schemaVersion':2,'scale':1,'fallback':None,'clips':{},'states':{}}))
    binding.update(visualId=visual_id,moves={},moveSounds={},effects={})
    report={'format':1,'fighterId':fighter_id,'status':'unsupported','releaseAccepted':False,
            'actionType':'non-attacking','wholeCharacterStatus':'partial','profile':deepcopy(profile),
            'gaps':[],'mappedBodyControllers':0,'entryRoutesMatched':0,'excludedEntryRoutes':0,
            'controllerSchedules':[],'scope':'Only the declared source environment and neutral entry; not AI, guard-cancel or full-character equivalence.'}
    file='profile';line=0
    try:
        sections=[];owners=[];selected=[];commands=[]
        owner=None;previous_file=None
        for name,section in source_sections(ir):
            if name!=previous_file:owner=None;previous_file=name
            sections.append((name,section))
            if section.title.startswith('statedef '):owner=integer(section.title.split()[1])
            owners.append((name,owner,section))
            if section.title=='command' and fields(section).get('name','').strip('"')==profile['entryCommand']:
                commands.append(section)
            if section.title==f'statedef {entry_state}':selected.append((name,section))
        defaults={'command.time':'15','command.buffer.time':'1'}
        for name,section in sections:
            if section.title=='remap':
                if any(key!=value for key,value in section.entries):
                    raise ValueError('nonidentity CMD remapping is not supported by this adapter')
            elif section.title=='defaults':
                row=fields(section)
                if set(row)-set(defaults):raise ValueError('unmapped CMD defaults')
                defaults.update(row)
        if len(selected)!=1:raise ValueError('selected state must have exactly one source definition')
        file,header=selected[0];line=header.line;head=fields(header)
        unknown=set(head)-{'type','movetype','physics','anim','ctrl','velset','sprpriority','facep2','poweradd','juggle'}
        if unknown:raise ValueError('unmapped state properties: '+','.join(sorted(unknown)))
        if head.get('movetype','I').upper()!='I':raise ValueError('this adapter requires a non-attacking state')
        if head.get('type','').upper() not in ('S','C') or head.get('physics','N').upper() not in ('N','S','C'):
            raise ValueError('grounded finite action required')
        if head.get('ctrl','0')!='0':raise ValueError('action starts with control; requires a different runtime contract')
        if any(integer(x) for x in head.get('velset','0,0').split(',')):
            raise ValueError('nonzero source velocity requires movement lowering')
        if integer(head.get('poweradd','0')) or integer(head.get('juggle','0')):
            raise ValueError('nonzero entry resource effect requires explicit lowering')
        action_id=integer(head['anim'])
        validate_air_subset(air,action_id)
        actions,diagnostics=parse_air(air)
        chosen=[a for a in actions if a['action']==action_id]
        if len(chosen)!=1:raise ValueError('selected AIR action must be unique')
        action=chosen[0]
        if action.get('loop_start') is not None or not action['frames'] or any(f['time']<=0 for f in action['frames']):
            raise ValueError('nonfinite or looping AIR requires an explicit termination schedule')
        total=sum(f['time'] for f in action['frames'])
        if total>3600:raise ValueError('action duration exceeds budget')
        if any(collision_boxes(action,1,normalize_edges=True)):
            raise ValueError('source attack boxes are not permitted in the non-attacking adapter')
        stable=profile['stableContext'];entry={**stable,**profile['entryContext']}
        reserved={'time','anim','animtime','stateno','ctrl','statetype','movetype'}
        if reserved & set(stable):raise ValueError('profile cannot replace derived source clocks or state')
        for key in stable:
            if key.startswith('animelemtime('):raise ValueError('profile cannot replace derived animation clocks')
        if entry.get('ctrl')!=1 or entry.get('statetype') not in ('S','C') or entry.get('command')!=profile['entryCommand']:
            raise ValueError('profile must declare a controlled grounded neutral entry and its source command')
        entries=[];excluded=[]
        for name,owner,section in owners:
            if owner!=-1 or not section.title.startswith('state '):continue
            row=dict(section.entries)
            if row.get('type','').lower()!='changestate' or row.get('value')!=str(entry_state):continue
            row=fields(section)
            # Trigger groups short-circuit in source order; unsupported syntax is
            # never pruned by guessing. All selected entry conditions must parse.
            condition=trigger_expression(section.entries)
            if evaluate(condition,entry):
                if evaluate(condition,{**entry,'command':''}):
                    raise ValueError('selected source route does not require its declared command')
                entries.append((name,section))
            else:excluded.append({'file':name,'line':section.line,'reason':'condition false in explicit profile'})
        if not entries or not commands:raise ValueError('no original entry route/command is true in this profile')
        report['entryRoutesMatched']=len(entries);report['excludedEntryRoutes']=len(excluded)
        report['excludedRoutes']=excluded
        for _,section in entries:
            unknown=set(fields(section))-{'type','value',*[k for k,_ in section.entries if k.startswith('trigger')]}
            if unknown:raise ValueError('unmapped selected entry route fields: '+','.join(sorted(unknown)))
        move_id=f'{fighter_id}State{entry_state}';command_id=move_id+'Command'
        for index,section in enumerate(commands):
            row=fields(section)
            if set(row)-{'name','command','time','buffer.time'}:raise ValueError('unmapped command attributes')
            if row.get('buffer.time',defaults['command.buffer.time'])!='1':raise ValueError('source command latch requires explicit translation')
            for token in row['command'].split(',')[:-1]:
                if any(button in token.strip().split('+') for button in policy['buttons']):
                    raise ValueError('sequential buttons cannot become a simultaneous chord')
            item=command(row['command'],policy['buttons'])
            item.update(commandId=command_id if index==0 else command_id+'Alias'+str(index),
                        maxSequenceFrames=integer(row.get('time',defaults['command.time'])),priority=0)
            if index:item['aliasOf']=command_id
            fighter['commands'].append(item)
        controllers=[(name,s) for name,owner,s in owners if owner==entry_state and s.title.startswith('state ')]
        specs=[]
        supported={'ctrlset':{'value'},'playsnd':{'value','channel'},'changestate':{'value','ctrl'},'null':set()}
        for name,s in controllers:
            row=fields(s);kind=row.get('type','').lower()
            if kind not in supported:raise ValueError('unmapped body controller: '+kind)
            extra=set(row)-supported[kind]-{'type','persistent','ignorehitpause',*[k for k,_ in s.entries if k.startswith('trigger')]}
            if extra:raise ValueError('unmapped controller fields: '+','.join(sorted(extra)))
            if not all(re.fullmatch(r'\d+',row.get(key,default)) for key,default in [('persistent','1'),('ignorehitpause','0')]):
                raise ValueError('persistent/ignorehitpause require literal source parameters')
            persistent=integer(row.get('persistent','1'))
            if persistent not in (0,1) or integer(row.get('ignorehitpause','0'))!=0:
                raise ValueError('controller repetition/hitpause requires another execution contract')
            specs.append((name,s,row,kind,persistent,trigger_expression(s.entries)))
        starts=[];at=0
        for frame in action['frames']:starts.append(at);at+=frame['time']
        ctrl=0;control=[];sounds=[];ended=None;target=None;schedules=[[] for _ in specs]
        for tick in range(total+1):
            context={**stable,'time':tick,'animtime':tick-total,'anim':action_id,
                     'stateno':entry_state,'statetype':head['type'].upper(),'movetype':'I','ctrl':ctrl,
                     **{f'animelemtime({i+1})':tick-start for i,start in enumerate(starts)}}
            for index,(name,s,row,kind,persistent,condition) in enumerate(specs):
                file=name;line=s.line
                if persistent==0 and schedules[index]:continue
                if not evaluate(condition,context):continue
                schedules[index].append(tick)
                if kind=='ctrlset':
                    ctrl=integer(row['value'],context)
                    if ctrl not in (0,1):raise ValueError('invalid CtrlSet value')
                    context['ctrl']=ctrl
                elif kind=='playsnd':
                    if tick==total:raise ValueError('sound on terminal boundary requires another mapping')
                    match=re.fullmatch(r'[sS]?(\d+)\s*,\s*(\d+)',row['value'])
                    if not match:raise ValueError('dynamic/common sound reference requires explicit adapter')
                    channel=integer(row.get('channel','-1'),context)
                    if not -1<=channel<=255:raise ValueError('sound channel outside supported range')
                    item={'tick':tick,'original':f'{match[1]},{match[2]}',
                          'sound':f'res://data/characters/{visual_id}/sounds/{match[1]}-{match[2]}.wav'}
                    if 'soundResources' in policy:
                        item['sound']=policy['soundResources'][item['original']]
                        if not isinstance(item['sound'],str):raise ValueError('ambiguous authorized sound identity: '+item['original'])
                    if channel>=0:item['channel']=channel
                    sounds.append(item)
                elif kind=='changestate':
                    target=integer(row['value'],context)
                    if tick!=total or profile['terminalStates'].get(str(target))!='Standing' or row.get('ctrl')!='1':
                        raise ValueError('transition is not an explicit end-of-animation controlled standing terminal')
                    ended=tick;break
            control.append(ctrl)
            if ended is not None:break
        if ended!=total:raise ValueError('source action has no proved terminal at the end of AIR')
        unlock=next((i for i,v in enumerate(control) if v),total)
        if not 0<unlock<total:
            raise ValueError('current recovery-only runtime adapter requires an explicit early control return')
        if any(not v for v in control[unlock:]):raise ValueError('control is revoked after its first return')
        move={'moveId':move_id,'commandId':command_id,'displayName':f'Non-attack State {entry_state}',
              'allowedFrom':{'S':'Standing','C':'Crouching'}[entry['statetype']],
              'startupFrames':0,'activeFrames':0,'recoveryFrames':total,
              'attacks':[],'throws':[],'projectiles':[],'cancels':[],
              'hurtboxTimeline':[{'frames':frame['time'],'boxes':[rectangle(b) for b in boxes]}
                    for frame,boxes in zip(action['frames'],collision_boxes(action,2,normalize_edges=True))]}
        if unlock<total:move['controlReturnsAt']=unlock
        if 'facep2' in head:move['faceOpponentOnStart']=bool(integer(head['facep2']))
        fighter['moves'].append(move)
        clip='source_'+str(entry_state)
        binding['clips'][clip]={'action':action_id,'clock':'move','loop':False,'layer':integer(head.get('sprpriority','0'))}
        binding['moves'][move_id]={p:clip for p in ('Startup','Active','Recovery')}
        if sounds:binding['moveSounds'][move_id]=sounds
        report.update(status='complete-in-profile-pending-runtime-validation',mappedBodyControllers=len(specs),
                      sourceAnimation=action_id,animationFrames=total,controlReturnsAt=unlock,
                      stateFile=selected[0][0],stateLine=header.line,
                      dependencyCoverage={'required':[entry_state,target],'sourceBodies':[entry_state],
                          'declaredTerminalAdapters':[target],'resolved':2,'total':2},
                      controllerSchedules=[{'file':name,'line':s.line,'type':kind,'ticks':schedule}
                          for (name,s,_,kind,_,_),schedule in zip(specs,schedules)])
    except (ValueError,KeyError,ExpressionError) as error:
        fighter['moves']=[];fighter['commands']=[]
        report['gaps'].append({'file':file,'line':line,'field':'action-profile','reason':str(error)})
    return fighter,binding,report


def load_adapter_inputs(fighter_path,binding_path,profile_path):
    import json
    from .combat import decode
    baseline=json.loads(decode(fighter_path.read_bytes()))
    binding=json.loads(decode(binding_path.read_bytes()))
    profile=json.loads(decode(profile_path.read_bytes()))
    common=('movement','groundBodyWidths','airBodyWidths','groundHurtboxes','originalPush')
    policy={'buttons':profile['buttonMapping'],'fighter':{k:baseline[k] for k in common if k in baseline},'binding':binding}
    sound_resources={}
    for sounds in binding.get('moveSounds',{}).values():
        for sound in sounds:
            identity=sound.get('original')
            if identity:sound_resources.setdefault(identity,set()).add(sound['sound'])
    policy['soundResources']={key:next(iter(paths)) if len(paths)==1 else sorted(paths)
                              for key,paths in sound_resources.items()}
    for identity,resource in profile.get('additionalSoundResources',{}).items():
        if not re.fullmatch(r'\d+,\d+',identity) or not isinstance(resource,str) or not resource.startswith('res://') or not resource.endswith('.wav'):
            raise ValueError('invalid explicit source sound resource')
        if identity in policy['soundResources'] and policy['soundResources'][identity]!=resource:
            raise ValueError('explicit source sound conflicts with baseline binding')
        policy['soundResources'][identity]=resource
    for key,value in profile.get('nativeCombatPolicy',{}).items():
        if key not in ('attack','publicFeedbackAdapter','publicAirHitAdapter'):
            raise ValueError('unmapped native combat policy: '+key)
        policy[key]=deepcopy(value)
    return policy,profile


def main():
    import argparse
    import hashlib
    import json
    from pathlib import Path
    from .combat import archive_inputs
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--archive',type=Path,required=True);p.add_argument('--def-file',required=True)
    p.add_argument('--baseline-fighter',type=Path,required=True);p.add_argument('--baseline-binding',type=Path,required=True)
    p.add_argument('--profile',type=Path,required=True);p.add_argument('--entry-state',type=int,required=True)
    p.add_argument('--fighter-id',required=True);p.add_argument('--visual-id',required=True)
    p.add_argument('--output',type=Path,required=True)
    a=p.parse_args()
    if a.output.exists():p.error('output must be new; no production files are overwritten')
    # Public adapter mechanics come from the explicit validated project baseline,
    # never from the synthetic example's tuning or manually copied move frames.
    policy,profile=load_adapter_inputs(a.baseline_fighter,a.baseline_binding,a.profile)
    sources,air,missing,provenance=archive_inputs(a.archive,a.def_file)
    f,b,r=compile_action_profile(sources,air,policy,profile,a.entry_state,a.fighter_id,a.visual_id)
    r.update(provenance,inputFingerprints={str(path):hashlib.sha256(path.read_bytes()).hexdigest()
        for path in (a.baseline_fighter,a.baseline_binding,a.profile)})
    r['entryState']=a.entry_state
    r['adapterInputs']={'baselineFighter':str(a.baseline_fighter),'baselineBinding':str(a.baseline_binding),'profile':str(a.profile)}
    r['gaps'].extend(missing)
    if missing:r['status']='unsupported';f['commands']=[];f['moves']=[]
    a.output.mkdir(parents=True)
    for name,value in [('fighter.json',f),('binding.json',b),('import-report.json',r)]:
        (a.output/name).write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(f'{len(f["moves"])} {r["actionType"]} action; {r["status"]}; whole character: partial.')
    return 0 if not r['gaps'] else 1


if __name__=='__main__':raise SystemExit(main())
