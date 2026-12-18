"""Lower selected source IR to native attacks plus bounded dynamic controllers.

No source execution and no character/state dispatch. Unmapped semantics fail closed.
"""
from copy import deepcopy
from fractions import Fraction
import re
from .expressions import Expr,evaluate,ExpressionError
from .source_ir import selected_state
from .state200 import Section,collision_boxes
from .combat import fields,command,rectangle,frac

def ast_document(doc):
    return Expr(doc['kind'],doc['value'],tuple(ast_document(a) for a in doc['args']))

def key_of(n):
    if n.kind=='call' and n.value in ('var','fvar','helper') and len(n.args)==1:
        return n.value+'('+str(evaluate(n.args[0],{}))+')'
    if n.kind=='symbol':return n.value
    if n.kind=='redirect':return key_of(n.args[0])+','+key_of(n.args[1])
    raise ExpressionError('unmapped external reference')

def constant(value):
    if isinstance(value,str):return Expr('string',value)
    if isinstance(value,int):return Expr('number',str(value))
    if isinstance(value,Fraction):
        # This value can only survive a fold as an exact source float literal.
        return Expr('number',repr(float(value)))
    raise ValueError('unsupported source constant')

def lower_expression(n,constants,variables,externals):
    if n.kind=='redirect':
        key=key_of(n)
        if key not in externals:raise ValueError('unresolved external source value: '+key)
        return constant(externals[key])
    if n.kind=='symbol' and n.value in constants:return constant(constants[n.value])
    if n.kind=='call' and n.value in ('var','fvar'):
        key=key_of(n)
        if key in constants:return constant(Fraction(constants[key]) if n.value=='fvar' else constants[key])
        if key not in variables:raise ValueError('unresolved source variable: '+key)
        return Expr('symbol',key)
    if n.kind=='legacy-animelem':
        index=evaluate(n.args[0],{})
        return Expr('binary',n.value,(Expr('symbol',f'animelemtime({index})'),n.args[1]))
    if n.kind=='assign':
        key=key_of(n.args[0])
        if key not in variables:raise ValueError('assignment requires a declared mutable variable: '+key)
        return Expr('assign',':=',(Expr('symbol',key),lower_expression(n.args[1],constants,variables,externals)))
    args=[]
    for index,arg in enumerate(n.args):
        child=lower_expression(arg,constants,variables,externals);args.append(child)
        if n.kind=='group' and index==0 and child.kind=='number':
            truth=bool(evaluate(child,{}))
            if n.value=='&&' and not truth:return constant(0)
            if n.value=='||' and truth:return constant(1)
    node=Expr(n.kind,n.value,tuple(args))
    try:return constant(evaluate(node,{}))
    except ExpressionError:pass
    if node.kind=='call' and node.value=='animelemtime':return Expr('symbol','animelemtime('+str(evaluate(node.args[0],{}))+')')
    if node.kind=='call' and node.value=='floor':return node.args[0] # runtime subset is strictly integral
    if node.kind=='interval':
        if any(x.kind=='assign' for a in node.args for x in a.walk()):raise ValueError('effectful dynamic interval is unsupported')
        value,lo,hi=node.args;positive=Expr('group','&&',(
            Expr('binary','>=' if node.value[-2]=='[' else '>',(value,lo)),
            Expr('binary','<=' if node.value[-1]==']' else '<',(value,hi))))
        return positive if node.value.startswith('=') else Expr('unary','!',(positive,))
    return node

RUNTIME_SYMBOLS={'time','animtime','anim','stateno','ctrl','statetype','movetype','movehit',
    'moveguarded','movecontact','movereversed','p2movetype','hitpausetime','random'}

def runtime_document(expr,variables):
    for n in expr.walk():
        if n.kind=='number' and not re.fullmatch(r'-?\d+',n.value):raise ValueError('dynamic float expression requires exact runtime lowering')
        if n.kind=='symbol' and n.value not in RUNTIME_SYMBOLS and n.value not in variables and not re.fullmatch(r'animelemtime\([1-9]\d*\)',n.value):
            raise ValueError('unsupported dynamic source condition: '+n.value)
        if n.kind not in ('number','string','symbol','unary','binary','group','call','assign'):
            raise ValueError('unsupported dynamic expression node: '+n.kind)
        if n.kind=='call' and n.value not in ('ifelse','cond','abs'):raise ValueError('unsupported dynamic function: '+n.value)
        if n.kind=='binary' and n.value not in ('+','-','*','/','%','=','!=','<','>','<=','>=','&&','||','^^','&','|','^'):
            raise ValueError('unsupported dynamic operator: '+n.value)
        if n.kind=='symbol' and n.value.startswith('fvar('):raise ValueError('dynamic float reads require typed runtime lowering')
    return expr.document()

def split_values(text):
    result=[];start=depth=0
    for i,c in enumerate(text):
        if c in '([':depth+=1
        elif c in ')]':depth-=1
        elif c==',' and depth==0:result.append(text[start:i].strip());start=i+1
    result.append(text[start:].strip());return result

def compile_battle_profile(ir,air,policy,profile,entry_state,fighter_id,visual_id):
    from .action_profile import validate_air_subset
    from .expressions import parse_expression
    report={'format':1,'fighterId':fighter_id,'status':'unsupported','releaseAccepted':False,
        'actionType':'attacking','wholeCharacterStatus':'partial','profile':deepcopy(profile),'gaps':[],
        'mappedBodyControllers':0,'entryRoutesMatched':0,'excludedEntryRoutes':0,'adaptations':[],
        'scope':'Explicit isolated source environment; no global, AI or whole-character equivalence.'}
    fighter=deepcopy(policy['fighter']);fighter.update(schemaVersion=2,fighterId=fighter_id,displayName=fighter_id,
        useCommandPriority=True,commands=[],moves=[])
    binding=deepcopy(policy.get('binding',{'schemaVersion':2,'scale':1,'fallback':None,'clips':{},'states':{}}))
    binding.update(visualId=visual_id,moves={},moveSounds={},effects={})
    file='profile';line=0
    try:
        state=selected_state(ir,entry_state);file=state['file'];line=state['line'];header=fields(Section(state['title'],line,state['entries']))
        if set(header)-{'type','movetype','physics','anim','ctrl','velset','poweradd','juggle','sprpriority','facep2'}:raise ValueError('unmapped StateDef properties')
        if header.get('type') not in ('S','C') or header.get('movetype')!='A' or header.get('physics','N')!='N':raise ValueError('grounded native attack contract required')
        constants={k.lower():v for k,v in profile['stableContext'].items()};variables=deepcopy(profile.get('initialVariables',{}));externals=profile.get('externalConstants',{})
        if set(constants)&set(variables):raise ValueError('mutable variable cannot be declared constant')
        if set(constants)&RUNTIME_SYMBOLS:raise ValueError('profile cannot freeze live combat state')
        if any(not isinstance(v,int) or not re.fullmatch(r'(?:var|fvar)\(\d+\)',k) for k,v in variables.items()):raise ValueError('bounded integer initial variables required')
        def lower(text,context=None):return lower_expression(parse_expression(text),constants if context is None else context,variables,externals)
        def number(text):return evaluate(lower(text),{})
        def integer(text):
            value=number(text)
            if not isinstance(value,int):raise ValueError('source integer required')
            return value
        if integer(header.get('ctrl','0'))!=0 or any(number(x) for x in split_values(header.get('velset','0,0'))) or integer(header.get('poweradd','0')) or integer(header.get('juggle','0')):
            raise ValueError('entry control, velocity or resource effect needs explicit lowering')
        action_id=integer(header['anim']);validate_air_subset(air,action_id)
        actions=[a for a in ir['actions'] if a['action']==action_id]
        if len(actions)!=1:raise ValueError('selected AIR must be unique')
        action=actions[0]
        if action['loop_start'] is not None or not action['frames'] or any(f['time']<=0 for f in action['frames']):raise ValueError('nonfinite AIR needs an explicit termination contract')
        durations=[f['time'] for f in action['frames']];total=sum(durations)
        if total>3600:raise ValueError('source duration budget exceeded')
        starts=[];flat=[];at=0
        for i,duration in enumerate(durations):starts.append(at);flat.extend([i]*duration);at+=duration
        entry={**constants,**profile['entryContext']}
        if entry.get('ctrl')!=1 or entry.get('statetype') not in ('S','C') or entry.get('command')!=profile['entryCommand']:
            raise ValueError('selected entry must declare controlled grounded posture and source command')
        routes=[];excluded=[]
        for global_ in ir['states']:
            if global_['number']!=-1:continue
            for c in global_['controllers']:
                row=dict(c['entries'])
                if c['type']!='changestate' or row.get('value')!=str(entry_state):continue
                row=fields(Section(c['title'],c['line'],c['entries']))
                # Native trigger groups short circuit. Only provably excluded routes may be omitted.
                if c['condition'] is None:raise ValueError('selected entry route has an unparsed condition')
                expression=lower_expression(ast_document(c['condition']),entry,{},externals)
                if evaluate(expression,{}):
                    absent=lower_expression(ast_document(c['condition']),{**entry,'command':''},{},externals)
                    if evaluate(absent,{}):raise ValueError('entry route does not require its command')
                    if set(row)-{'type','value',*[k for k in row if k.startswith('trigger')]}:raise ValueError('unmapped entry fields')
                    routes.append(c)
                else:excluded.append({'file':c['file'],'line':c['line'],'reason':'proved false in declared entry environment'})
        if not routes:raise ValueError('no complete original command entry in this profile')
        defaults={'command.time':'15','command.buffer.time':'1'}
        for item in ir['otherSections']:
            if item['title'] not in ('remap','defaults'):continue
            row=fields(Section(item['title'],item['line'],item['entries']))
            if item['title']=='remap' and any(k!=v for k,v in row.items()):raise ValueError('nonidentity command remap unsupported')
            if item['title']=='defaults':
                if set(row)-set(defaults):raise ValueError('unmapped CMD defaults')
                defaults.update(row)
        commands=[c for c in ir['commands'] if dict(c['entries']).get('name','').strip('"')==profile['entryCommand']]
        if not commands:raise ValueError('selected command definition missing')
        move_id=f'{fighter_id}State{entry_state}'
        for i,c in enumerate(commands):
            row=fields(Section(c['title'],c['line'],c['entries']))
            if set(row)-{'name','command','time','buffer.time'} or row.get('buffer.time',defaults['command.buffer.time'])!='1':raise ValueError('unmapped command/latch attributes')
            if any(any(b in t.strip().split('+') for b in policy['buttons']) for t in row['command'].split(',')[:-1]):raise ValueError('sequential button cannot become a chord')
            item=command(row['command'],policy['buttons']);item.update(commandId=move_id if i==0 else move_id+'Alias'+str(i),maxSequenceFrames=integer(row.get('time',defaults['command.time'])),priority=0)
            if i:item['aliasOf']=move_id
            fighter['commands'].append(item)
        controllers=[];hitdefs={};sounds=[];terminal=None
        for index,c in enumerate(state['controllers']):
            file=c['file'];line=c['line'];row=fields(Section(c['title'],line,c['entries']));kind=c['type']
            if c['condition'] is None:raise ValueError('body controller has an unparsed condition')
            condition=lower_expression(ast_document(c['condition']),constants,variables,externals)
            persistent=integer(row.get('persistent','1'));pause=integer(row.get('ignorehitpause','0'))
            if persistent not in (0,1) or pause not in (0,1):raise ValueError('unmapped persistent/ignorehitpause semantics')
            common={'type','persistent','ignorehitpause',*[k for k in row if k.startswith('trigger')]};values={};allowed=set()
            if kind in ('varset','varadd'):
                keys=[k for k in row if re.fullmatch(r'(?:var|fvar)\(\d+\)',k)]
                if keys:
                    if len(keys)!=1:raise ValueError('one source variable write required')
                    key=keys[0];value=row[key];allowed={key}
                else:
                    if ('v' in row)==('fv' in row):raise ValueError('one variable index required')
                    family='var' if 'v' in row else 'fvar';key=f'{family}({integer(row.get("v",row.get("fv")))})';value=row['value'];allowed={'v','fv','value'}
                if key not in variables:raise ValueError('source write target must be declared mutable: '+key)
                values={key:runtime_document(lower(value),variables)}
            elif kind=='statetypeset':
                allowed={'movetype','statetype'}
                for key in allowed & set(row):
                    value=row[key].upper()
                    if value not in (('A','I') if key=='movetype' else ('S','C')):raise ValueError('unsupported dynamic state property')
                    values[key]=Expr('string',value).document()
            elif kind=='hitdef':
                allowed={'attr','damage','getpower','givepower','animtype','air.animtype','guardflag','hitflag','priority','pausetime','guard.pausetime','sparkno','guard.sparkno','sparkxy','hitsound','guardsound','ground.type','ground.slidetime','ground.hittime','guard.hittime','ground.velocity','guard.velocity','airguard.velocity','ground.cornerpush.veloff','air.cornerpush.veloff','air.type','air.velocity','air.hittime','fall.yvelocity','yaccel','id'}
                if not row.get('attr','').strip():
                    if set(row)-common-{'attr'}:raise ValueError('disabled HitDef cannot discard additional fields')
                    values={'disable':constant(1).document()}
                else:hitdefs[index]=row
            elif kind=='playsnd':
                if pause:raise ValueError('paused sound replay requires event-clock lowering')
                allowed={'value','channel'};match=re.fullmatch(r'[sS]?(\d+)\s*,\s*(\d+)',row['value'])
                if not match:raise ValueError('dynamic/common sound identity unsupported')
                identity=f'{match[1]},{match[2]}';sound=policy.get('soundResources',{}).get(identity,f'res://data/characters/{visual_id}/sounds/{match[1]}-{match[2]}.wav')
                if not isinstance(sound,str):raise ValueError('ambiguous source sound identity')
                item={'tick':0,'sourceController':index,'original':identity,'sound':sound}
                if 'channel' in row:item['channel']=integer(row['channel'])
                sounds.append(item)
            elif kind=='changestate':
                allowed={'value','ctrl'}
                if index!=len(state['controllers'])-1 or profile['terminalStates'].get(row['value'])!='Standing' or row.get('ctrl')!='1' or pause:
                    raise ValueError('unmapped state exit dependency')
                try:fires=[t for t in range(total+1) if evaluate(condition,{'animtime':t-total,'time':t})]
                except ExpressionError:raise ValueError('dynamic terminal requires runtime transition lowering')
                if fires!=[total]:raise ValueError('source exit is not exactly the native animation terminal')
                terminal=integer(row['value']);kind='null';condition=constant(0)
            elif kind!='null':raise ValueError('unmapped body controller: '+kind)
            if set(row)-common-allowed:raise ValueError('unmapped controller fields: '+','.join(sorted(set(row)-common-allowed)))
            controllers.append({'kind':kind,'condition':runtime_document(condition,variables),'persistent':persistent,'ignoreHitPause':bool(pause),'values':values})
        if terminal is None:raise ValueError('source action lacks a proved native terminal')
        boxes={k:collision_boxes(action,k,normalize_edges=True) for k in (1,2)}
        ticks=[t for t,i in enumerate(flat) if boxes[1][i]]
        if not ticks or not hitdefs:raise ValueError('ordinary attack needs original HitDef and AIR attack boxes')
        first,last=min(ticks),max(ticks)
        if first<1 or last>=total-1:raise ValueError('native attack phases require startup and recovery')
        attacks=[];owners=[];attack_kind=None
        for index,row in hitdefs.items():
            attr=split_values(row['attr'])
            if len(attr)!=2 or attr[1].upper() not in ('NA','SA','HA'):raise ValueError('unsupported HitDef attribute')
            if attack_kind is not None and attack_kind!=attr[1].upper():raise ValueError('mixed attack kinds need explicit input-buffer policy')
            attack_kind=attr[1].upper();guard=row['guardflag'].upper()
            height={'MA':'Mid','HA':'High','LA':'Low','M':'Mid','H':'High','L':'Low'}.get(guard)
            if height is None or row.get('hitflag','MAF').upper()!='MAF':raise ValueError('unmapped hit/guard eligibility')
            if row.get('animtype','Light').lower() not in ('light','hard'):raise ValueError('unmapped ground reaction')
            damage=[integer(v) for v in split_values(row.get('damage','0,0'))]
            pause=[integer(v) for v in split_values(row.get('pausetime','0,0'))];blockpause=[integer(v) for v in split_values(row.get('guard.pausetime',row.get('pausetime','0,0')))]
            if len(damage) not in (1,2) or min(damage)<0 or len(pause)!=2 or len(blockpause)!=2:raise ValueError('invalid HitDef damage/pause tuple')
            hit=integer(row['ground.hittime']);block=integer(row.get('guard.hittime',str(hit)))
            if min(hit,block)<1:raise ValueError('native stun must be positive')
            if 'ground.slidetime' in row and integer(row['ground.slidetime'])!=hit:raise ValueError('independent slide duration requires explicit motion lowering')
            velocities=[number(v) for v in split_values(row.get('ground.velocity','0'))]
            if len(velocities)!=1 or velocities[0]>0:raise ValueError('ground launch/pull needs another motion lowering')
            back=number(row.get('guard.velocity','0'))
            if back>0:raise ValueError('guard pull needs another motion lowering')
            for key in ('ground.cornerpush.veloff','air.cornerpush.veloff'):
                if key in row and number(row[key])!=0:raise ValueError('nonzero source corner push needs mapping')
            feedback_fields={'sparkno','guard.sparkno','sparkxy','hitsound','guardsound'} & set(row)
            if feedback_fields and policy.get('publicFeedbackAdapter')!='NewKOF':raise ValueError('source feedback requires explicit NewKOF public adapter')
            if feedback_fields:report['adaptations'].append({'fields':sorted(feedback_fields),'target':'NewKOF public combat feedback','sourceController':index})
            if 'priority' in row:
                if row['priority'].replace(' ','').lower()!='4,hit':raise ValueError('nonstandard source priority unsupported')
                report['adaptations'].append({'field':'priority','target':'native shared melee clash/settlement','sourceController':index})
            for key in ('ground.type','air.type'):
                if key in row and row[key].lower() not in ('high','low'):raise ValueError('unmapped source reaction type: '+key)
            if 'air.animtype' in row and row['air.animtype'].lower() not in ('light','hard','back'):raise ValueError('unmapped air animation type')
            if 'air.hittime' in row and integer(row['air.hittime'])<1:raise ValueError('invalid source air stun')
            if 'id' in row and integer(row['id'])<0:raise ValueError('invalid source hit identity')
            if 'sparkxy' in row and len([integer(v) for v in split_values(row['sparkxy'])])!=2:raise ValueError('invalid source spark position')
            for key in ('sparkno','guard.sparkno'):
                if key in row:integer(row[key].lstrip('sS'))
            for key in ('hitsound','guardsound'):
                if key in row and not re.fullmatch(r'[sS]?\d+\s*,\s*\d+',row[key]):raise ValueError('dynamic source feedback sound unsupported')
            if 'airguard.velocity' in row and len([number(v) for v in split_values(row['airguard.velocity'])])!=2:raise ValueError('invalid source air guard motion')
            if 'fall.yvelocity' in row:number(row['fall.yvelocity'])
            for t in ticks:
                for box in boxes[1][flat[t]]:
                    left,top,right,bottom=box;a=deepcopy(policy['attack'])
                    a.update(offsetForward=frac(Fraction(left+right,2)),offsetUp=frac(Fraction(-top-bottom,2)),halfWidth=frac(Fraction(abs(right-left),2)),halfHeight=frac(Fraction(abs(bottom-top),2)),
                        firstActiveFrame=t-first,lastActiveFrame=t-first,damage=damage[0],guardDamage=damage[1] if len(damage)>1 else 0,height=height,
                        hitstunFrames=hit,blockstunFrames=block,groundKnockback=frac(-velocities[0]),blockKnockback=frac(-back),
                        groundHitReaction='Light' if row.get('animtype','Light').lower()=='light' else 'Heavy',groundGuardOnly='A' not in guard,rejectsLyingTargets=True,contactGroup=1,
                        hitstopByOutcome={'hit':dict(zip(('attackerFrames','defenderFrames'),pause)),'block':dict(zip(('attackerFrames','defenderFrames'),blockpause))})
                    for source,prefix in [('getpower','getPower'),('givepower','givePower')]:
                        if source not in row:raise ValueError('missing explicit source power rule: '+source)
                        power=[integer(v) for v in split_values(row[source])]
                        if len(power)==1:power.append(power[0]//2)
                        if len(power)!=2 or min(power)<0:raise ValueError('invalid source power tuple')
                        a[prefix+'Hit'],a[prefix+'Guard']=power
                    if 'air.velocity' in row:
                        air_rules=policy.get('publicAirHitAdapter')
                        if not isinstance(air_rules,dict):raise ValueError('air response needs explicit public recovery rules')
                        velocity=[number(v) for v in split_values(row['air.velocity'])]
                        if len(velocity)!=2 or velocity[0]>0 or velocity[1]>=0:raise ValueError('unsupported source air trajectory')
                        a.update(launchVelocityX=frac(-velocity[0]),launchVelocityY=frac(-velocity[1]),launchGravity=frac(number(row['yaccel'])),
                            launchOnAirborneOnly=True,knockdownFrames=air_rules['knockdownFrames'],wakeupFrames=air_rules['wakeupFrames'])
                    attacks.append(a);owners.append(index)
            if 'air.velocity' in row:report['adaptations'].append({'fields':sorted(set(row)&{'air.animtype','air.type','air.hittime','airguard.velocity','fall.yvelocity'}),'target':'native public air hit/recovery rules','sourceController':index})
        move={'moveId':move_id,'commandId':move_id,'displayName':f'Attack State {entry_state}','allowedFrom':{'S':'Standing','C':'Crouching'}[entry['statetype']],
            'startupFrames':first,'activeFrames':last-first+1,'recoveryFrames':total-last-1,'attacks':attacks,'throws':[],'projectiles':[],'cancels':[],
            'hurtboxTimeline':[{'frames':f['time'],'boxes':[rectangle(b) for b in frame_boxes]} for f,frame_boxes in zip(action['frames'],boxes[2])],
            'sourceProgram':{'format':1,'state':entry_state,'animation':action_id,'frameStarts':starts,'initialMoveType':'A','initialStateType':header['type'],
                'initialVariables':variables,'attackOwners':owners,'controllers':controllers}}
        if attack_kind in ('NA','SA'):move['actionBufferFrames']=11 if attack_kind=='NA' else 5
        if 'facep2' in header:move['faceOpponentOnStart']=bool(integer(header['facep2']))
        fighter['moves']=[move];clip='source_'+str(entry_state)
        binding['clips'][clip]={'action':action_id,'clock':'move','loop':False,'layer':integer(header.get('sprpriority','0'))}
        binding['moves'][move_id]={phase:clip for phase in ('Startup','Active','Recovery')}
        if sounds:binding['moveSounds'][move_id]=sounds
        report.update(status='complete-in-profile-pending-runtime-validation',mappedBodyControllers=len(controllers),entryRoutesMatched=len(routes),
            excludedEntryRoutes=len(excluded),excludedRoutes=excluded,sourceAnimation=action_id,animationFrames=total,controlReturnsAt=total,
            stateFile=state['file'],stateLine=state['line'],dependencyCoverage={'required':[entry_state,terminal],'sourceBodies':[entry_state],
                'declaredTerminalAdapters':[terminal],'resolved':2,'total':2},controllerExecution='bounded-runtime-native-combat')
    except (ValueError,KeyError,ExpressionError) as error:
        fighter['moves']=[];fighter['commands']=[]
        report['gaps'].append({'file':file,'line':line,'field':'combat-profile','reason':str(error)})
    return fighter,binding,report
