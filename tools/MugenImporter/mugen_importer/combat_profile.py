"""Lower selected source IR to native attacks plus bounded dynamic controllers.

No source execution and no character/state dispatch. Unmapped semantics fail closed.
"""
from copy import deepcopy
from fractions import Fraction
import re
from .expressions import Expr,evaluate,ExpressionError,is_attr_comparison
from .source_ir import selected_state
from .state200 import Section,collision_boxes
from .combat import fields,command,rectangle,frac

def ast_document(doc):
    return Expr(doc['kind'],doc['value'],tuple(ast_document(a) for a in doc['args']))

def key_of(n):
    if n.kind=='call' and n.value in ('var','fvar','helper') and len(n.args)==1:
        return n.value+'('+str(evaluate(n.args[0],{}))+')'
    if n.kind=='symbol' and n.value=='hitdefattr':raise ExpressionError('bare HitDefAttr cannot be an external constant')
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
    if is_attr_comparison(n) or n==Expr('symbol','hitdefattr'):
        raise ValueError('HitDefAttr needs a live subject, MoveType and native attack mask; no BattleCore lowering')
    from .source_targets import query
    target=query(n)
    if target is not n:return target
    if n.kind=='call':
        arities={'var':1,'fvar':1,'helper':1,'animelemtime':1,'floor':1,'ceil':1,'abs':1,'ifelse':3,'cond':3,'const':1,'selfanimexist':1}
        if n.value in arities and len(n.args)!=arities[n.value]:raise ValueError('invalid source function arity: '+n.value)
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
        return lower_expression(Expr('binary',n.value,(Expr('symbol',f'animelemtime({index})'),n.args[1])),constants,variables,externals)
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
    if node.kind=='call' and node.value=='animelemtime':
        key='animelemtime('+str(evaluate(node.args[0],{}))+')'
        return constant(constants[key]) if key in constants else Expr('symbol',key)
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

def runtime_document(expr,variables,predicate=False,required_range=None,*,return_bounds=False,wide_integer=False):
    def command_reference(n):
        """`command = "name"` / `command != "name"` become the dedicated command node."""
        if n.kind!='binary' or n.value not in ('=','!=') or len(n.args)!=2:return None
        left,right=n.args
        if left.kind!='symbol' or left.value!='command' or right.kind!='string':return None
        return right.value,n.value=='!='
    def reverse_usage(n,boolean):
        if n==Expr('symbol','movereversed') and not boolean:
            raise ValueError('numeric reversal age requires contact-clock lowering')
        if n.kind in ('group','binary') and n.value in ('&&','||','^^'):
            for a in n.args:reverse_usage(a,True)
        elif n.kind=='unary' and n.value=='!':reverse_usage(n.args[0],True)
        elif n.kind=='binary' and n.value in ('=','!=') and constant(0) in n.args:
            for a in n.args:reverse_usage(a,a==Expr('symbol','movereversed'))
        elif n.kind=='call' and n.value in ('ifelse','cond'):
            reverse_usage(n.args[0],True)
            for a in n.args[1:]:reverse_usage(a,boolean)
        else:
            for a in n.args:reverse_usage(a,False)
    reverse_usage(expr,predicate)
    def rewrite(n):
        ref=command_reference(n)
        if ref is not None:
            name,negated=ref
            node=Expr('command',name,tuple())
            return Expr('unary','!',(node,)) if negated else node
        if n.args:return Expr(n.kind,n.value,tuple(rewrite(a) for a in n.args))
        return n
    from .source_explods import query
    expr=query(rewrite(expr))
    for n in expr.walk():
        if n==Expr('symbol','hitdefattr'):raise ValueError('HitDefAttr has no live BattleCore provider')
        if n.kind=='number' and not re.fullmatch(r'-?\d+',n.value):raise ValueError('dynamic float expression requires exact runtime lowering')
        if n.kind=='symbol' and n.value not in RUNTIME_SYMBOLS and n.value not in variables and not re.fullmatch(r'animelemtime\([1-9]\d*\)',n.value):
            raise ValueError('unsupported dynamic source condition: '+n.value)
        if n.kind not in ('number','string','symbol','unary','binary','group','call','assign','command','objectvar','objectstate','numhelper','numexplod','rootvar','parentvar','bounded','numtarget','targetread','gethitvar','randomrange'):
            raise ValueError('unsupported dynamic expression node: '+n.kind)
        if n.kind=='randomrange' and (n.value!='' or len(n.args)!=2 or any(a.kind!='number' or a.args or not -2147483648<=int(a.value)<=2147483647 for a in n.args)):
            raise ValueError('VarRandom requires two literal int32 endpoints')
        if n.kind=='call' and n.value not in ('ifelse','cond','abs'):raise ValueError('unsupported dynamic function: '+n.value)
        if n.kind=='binary' and n.value not in ('+','-','*','/','%','**','=','!=','<','>','<=','>=','&&','||','^^','&','|','^'):
            raise ValueError('unsupported dynamic operator: '+n.value)
        if n.kind=='binary' and n.value=='**' and not wide_integer:raise ValueError('dynamic power is outside this source profile')
        if n.kind=='symbol' and n.value.startswith('fvar('):raise ValueError('dynamic float reads require typed runtime lowering')
    def category(n):
        if n.kind=='targetread':return 'string' if n.value in ('movetype','statetype') else 'int'
        if n.kind=='string':return 'string'
        if n.kind=='number':return 'int'
        if n.kind=='command':return 'int'
        if n.kind=='symbol':return 'string' if n.value in ('movetype','statetype','p2movetype') else 'int'
        types=[category(a) for a in n.args]
        if n.kind=='call' and n.value in ('ifelse','cond'):
            if types[0]!='int' or types[1]!=types[2]:raise ValueError('invalid conditional expression operand types')
            return types[1]
        if n.kind=='binary' and n.value in ('=','!='):
            if types[0]!=types[1]:raise ValueError('incompatible source comparison types')
            return 'int'
        if any(t!='int' for t in types):raise ValueError('numeric source operands required')
        if not wide_integer and n.kind=='binary' and n.value in ('/','%') and (n.args[1].kind!='number' or int(n.args[1].value) in (0,-1)):
            raise ValueError('dynamic or unsafe divisor requires a proved domain')
        return 'int'
    if category(expr)!='int':raise ValueError('numeric source expression required')
    def bounds(n):
        full=(-2147483648,2147483647)
        if n.kind=='number':return (int(n.value),int(n.value))
        if n.kind=='gethitvar':return (-1,3600) if n.value=='hittime' else (0,60)
        if n.kind=='numtarget':return (0,130)
        if n.kind=='targetread':return (0,0) if n.value in ('movetype','statetype') else (0,2147483647) if n.value=='life' else full
        if n.kind=='string':return (0,0)
        if n.kind=='symbol':
            if n.value=='time':return (0,3600)
            if n.value=='animtime':return (-3600,0)
            if n.value in ('movehit','moveguarded','movecontact','movereversed'):return (0,3601)
            if n.value=='random':return (0,999)
            if n.value=='ctrl':return (0,0)
            if n.value=='hitpausetime':return (0,600)
            if n.value.startswith('animelemtime('):return (-3600,3600)
            return full
        if n.kind=='bounded':return (int(n.args[1].value),int(n.args[2].value))
        if n.kind=='randomrange':return tuple(sorted(int(a.value) for a in n.args))
        args=[bounds(a) for a in n.args];op=n.value
        if n.kind=='assign':value=args[1]
        elif n.kind=='command':value=(0,1)
        elif n.kind in ('numhelper','numexplod'):value=(0,128)
        elif n.kind in ('objectvar','objectstate','rootvar','parentvar'):value=(int(n.args[-2].value),int(n.args[-1].value))
        elif n.kind=='group' or n.kind=='binary' and op in ('=','!=','<','>','<=','>=','&&','||','^^'):value=(0,1)
        elif n.kind=='unary':
            lo,hi=args[0];value=(0,1) if op=='!' else (-hi,-lo) if op=='-' else (~hi,~lo) if op=='~' else (lo,hi)
        elif n.kind=='call':
            if op=='abs':value=(0,max(abs(args[0][0]),abs(args[0][1])))
            else:value=(min(args[1][0],args[2][0]),max(args[1][1],args[2][1]))
        else:
            (a,b),(c,d)=args
            if op=='+':value=(a+c,b+d)
            elif op=='-':value=(a-d,b-c)
            elif op=='*':v=[a*c,a*d,b*c,b*d];value=(min(v),max(v))
            elif op in ('/','%'):
                if c<=0<=d or (a==full[0] and c<=-1<=d):
                    raise ValueError('divisor may be zero or overflow int32')
                if op=='/':
                    values=[int(Fraction(x,y)) for x in (a,b) for y in (c,d)]
                    value=(min(values),max(values))
                else:
                    limit=max(abs(c),abs(d))-1
                    value=(max(-limit,min(a,0)),min(limit,max(b,0)))
            elif op=='**':
                if n.args[1].kind!='number' or c!=d or not 0<=c<=30:
                    raise ValueError('integer power requires a bounded literal exponent')
                values=[a**c,b**c]
                if c and c%2==0 and a<=0<=b:values.append(0)
                value=(min(values),max(values))
            else:value=full
        if value[0]<full[0] or value[1]>full[1]:raise ValueError('source arithmetic range cannot be proved safe in int32')
        return value
    lo,hi=bounds(expr)
    if required_range and not (required_range[0]<=lo<=hi<=required_range[1]):
        raise ValueError('source attack field range cannot be proved inside '+str(required_range))
    return (expr.document(),(lo,hi)) if return_bounds else expr.document()

def split_values(text):
    result=[];start=depth=0
    for i,c in enumerate(text):
        if c in '([':depth+=1
        elif c in ')]':depth-=1
        elif c==',' and depth==0:result.append(text[start:i].strip());start=i+1
    result.append(text[start:].strip());return result

def contact_guard(n):
    """Prove a mandatory no-contact guard; do not rewrite effectful runtime trees."""
    if n.kind=='unary' and n.value=='!' and n.args[0]==Expr('symbol','movecontact'):return True
    if n.kind=='binary' and n.value=='=' and n.args[0]==Expr('symbol','movecontact') and n.args[1]==constant(0):return True
    if n.kind in ('binary','group') and n.value=='&&':return any(contact_guard(a) for a in n.args)
    if n.kind in ('binary','group') and n.value=='||':return all(contact_guard(a) for a in n.args)
    return False

def clock_truth(expr, context):
    """True/False when proved, otherwise None; never execute source side effects."""
    if expr.kind in ('group','binary') and expr.value in ('&&','||'):
        vals=[clock_truth(a,context) for a in expr.args]
        decisive=expr.value=='||'
        if decisive in vals:return decisive
        return None if None in vals else not decisive
    try:return bool(evaluate(expr,context))
    except ExpressionError:return None


def latched_payload_ticks(controllers, payload_order, clocks, box_ticks):
    """Upper-bound live HitDef owners at the end of each source tick.

    A HitDef is an assignment, not a one-tick attack. Known overwrites remove
    the previous owner; a conditional overwrite forks the possible owners.
    The runtime selects the actual owner before collision, not after damage.
    """
    code=[(c,ast_document(c['condition']),
           {k:ast_document(v) for k,v in c['values'].items()}) for c in controllers]
    # Entry variables can carry across moves. Prove only explicit, ordered writes;
    # expression assignments and freeze-time writes are deliberately opaque.
    opaque={n.args[0].value for _,cond,values in code for expr in [cond,*values.values()]
            for n in expr.walk() if n.kind=='assign'}
    opaque.update(k for c,_,values in code if c['ignoreHitPause']
                  and c['kind'] in ('varset','varadd') for k in values)
    known={}; may_fired=set(); must_fired=set()
    live=set(); attacking=True
    windows={i:[] for i in payload_order}
    for tick,clock in enumerate(clocks):
        for i,(ctrl,cond,values) in enumerate(code):
            kind=ctrl['kind']
            if kind not in ('varset','varadd','hitdef','statetypeset'):continue
            once=ctrl['persistent']==0
            if once and i in must_fired:continue
            context={**clock,**known}
            truth=clock_truth(cond,context)
            if truth is False:continue
            guaranteed=truth is True and not (once and i in may_fired)
            if once:
                may_fired.add(i)
                if truth is True:must_fired.add(i)
            if kind in ('varset','varadd'):
                key,val=next(iter(values.items()))
                if key in opaque:continue
                try:
                    value=evaluate(val,context)
                    if kind=='varadd':value=known[key]+value
                except (ExpressionError,KeyError):value=None
                if value is not None and (guaranteed or known.get(key)==value):known[key]=value
                else:known.pop(key,None)
            elif kind=='hitdef':
                if guaranteed:live.clear()
                if i in windows:
                    live.add(i)
            elif 'movetype' in values:
                enabled=values['movetype'].value=='A'
                attacking=enabled if guaranteed else attacking or enabled
        # A supported freeze-time StateTypeSet may re-enable A on the same
        # clock. A freeze-time HitDef is rejected (no contact-clock contract).
        for i,(ctrl,cond,values) in enumerate(code):
            if (ctrl['kind']=='statetypeset' and ctrl['ignoreHitPause'] and i not in must_fired
                    and 'movetype' in values and clock_truth(cond,clock) is not False):
                if ctrl['persistent']==0:may_fired.add(i)
                if values['movetype'].value=='A':attacking=True
        if attacking and tick in box_ticks:
            for i in live:windows[i].append(tick)
    return windows

def compile_battle_profile(ir,air,policy,profile,entry_state,fighter_id,visual_id, *, ordered=None):
    from .action_profile import validate_air_subset
    from .expressions import parse_expression
    from .source_motion import MOTION_KINDS, motion_values, assert_special_values, landing_trigger, fixed_point_raw
    report={'format':1,'fighterId':fighter_id,'status':'unsupported','releaseAccepted':False,
        'actionType':'attacking','wholeCharacterStatus':'partial','profile':deepcopy({k:v for k,v in profile.items() if k!='objectOperandResolver'}),'gaps':[],
        'mappedBodyControllers':0,'entryRoutesMatched':0,'excludedEntryRoutes':0,'adaptations':[],
        'scope':'Explicit isolated source environment; no global, AI or whole-character equivalence.'}
    fighter=deepcopy(policy['fighter']);fighter.update(schemaVersion=2,fighterId=fighter_id,displayName=fighter_id,
        useCommandPriority=True,commands=[],moves=[])
    binding=deepcopy(policy.get('binding',{'schemaVersion':2,'scale':1,'fallback':None,'clips':{},'states':{}}))
    binding.update(visualId=visual_id,moves={},moveSounds={},effects={})
    file='profile';line=0
    try:
        emit_priority=profile.get('emitStaticHitPriority',False)
        if type(emit_priority) is not bool or 'hitPriority' in policy['attack']:
            raise ValueError('static HitDef priority requires explicit source profile opt-in')
        state=selected_state(ir,entry_state);file=state['file'];line=state['line'];header=fields(Section(state['title'],line,state['entries']))
        if set(header)-{'type','movetype','physics','anim','ctrl','velset','poweradd','juggle','sprpriority','facep2'}:raise ValueError('unmapped StateDef properties')
        air_attack=header.get('type')=='A' and header.get('physics')=='A'
        if header.get('movetype')!='A' or (not air_attack and
            (header.get('type') not in ('S','C') or header.get('physics','N')!='N')):
            raise ValueError('unsupported source attack posture/physics')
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
        velocity=[number(x) for x in split_values(header['velset'])] if 'velset' in header else None
        if velocity is not None and len(velocity)!=2:raise ValueError('velset requires two components')
        if integer(header.get('ctrl','0'))!=0 or (not air_attack and any(velocity or [])) or integer(header.get('poweradd','0')) or integer(header.get('juggle','0')):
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
        if entry.get('ctrl')!=1 or entry.get('statetype') not in (('A',) if air_attack else ('S','C')) or entry.get('command')!=profile['entryCommand']:
            raise ValueError('selected entry must declare supported controlled posture and source command')
        if ordered is not None:
            routes=ordered['routes'];excluded=[]
        else:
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
        command_id=ordered['id'] if ordered else move_id
        for i,c in enumerate(commands):
            row=fields(Section(c['title'],c['line'],c['entries']))
            if set(row)-{'name','command','time','buffer.time'} or (ordered is None and row.get('buffer.time',defaults['command.buffer.time'])!='1'):raise ValueError('unmapped command/latch attributes')
            if any(any(b in t.strip().split('+') for b in policy['buttons']) for t in row['command'].split(',')[:-1]):raise ValueError('sequential button cannot become a chord')
            item=command(row['command'],policy['buttons']);item.update(commandId=command_id if i==0 else command_id+'Alias'+str(i),maxSequenceFrames=integer(row.get('time',defaults['command.time'])),priority=0)
            if ordered:
                item.update(bufferLifetimeFrames=ordered['buffer']-1,priority=ordered['priority'])
            if i:item['aliasOf']=command_id
            fighter['commands'].append(item)
        controllers=[];hitdefs={};sounds=[];terminal=None;zero_attack_dist=False
        for index,c in enumerate(state['controllers']):
            file=c['file'];line=c['line'];row=fields(Section(c['title'],line,c['entries']));kind=c['type']
            if c['condition'] is None:raise ValueError('body controller has an unparsed condition')
            condition=lower_expression(ast_document(c['condition']),constants,variables,externals)
            persistent=integer(row.get('persistent','1'));pause=integer(row.get('ignorehitpause','0'))
            if (persistent not in (0,1) and not (kind=='helper' and 2<=persistent<=128)) or pause not in (0,1):raise ValueError('unmapped persistent/ignorehitpause semantics')
            common={'type','persistent','ignorehitpause',*[k for k in row if k.startswith('trigger')]};values={};allowed=set()
            if kind=='varrangeset':
                from .native_range_set import literal_range_set
                op=literal_range_set(row)
                if not all(s in variables for s in op.slots):raise ValueError('VarRangeSet may not write an undeclared slot')
                allowed={'first','last',op.field};values=op.document()
            elif kind=='varrandom':
                from .native_random import literal_var_random
                key,value,_=literal_var_random(row)
                if key not in variables:raise ValueError('source write target must be declared mutable: '+key)
                allowed={'v','range'};values={key:runtime_document(value,variables)};kind='varset'
            elif kind in ('varset','varadd'):
                keys=[k for k in row if re.fullmatch(r'(?:var|fvar)\(\d+\)',k)]
                if keys:
                    if len(keys)!=1:raise ValueError('one source variable write required')
                    key=keys[0];value=row[key];allowed={key}
                else:
                    if ('v' in row)==('fv' in row):raise ValueError('one variable index required')
                    family='var' if 'v' in row else 'fvar';key=f'{family}({integer(row.get("v",row.get("fv")))})';value=row['value'];allowed={'v','fv','value'}
                if key not in variables:raise ValueError('source write target must be declared mutable: '+key)
                values={key:runtime_document(lower(value),variables)}
            elif kind in ('explod','removeexplod') and 'effectLowerer' in profile:
                from .source_explods import accepted_fields
                allowed=accepted_fields(kind,row)
                values=profile['effectLowerer'](c)
            elif kind=='helper' and 'objectCreationLowerer' in profile:
                from .helper_presentation import ACTION_FIELDS
                allowed=ACTION_FIELDS
                values=profile['objectCreationLowerer'](c,variables)
            elif kind=='statetypeset':
                allowed={'movetype','statetype'}
                for key in allowed & set(row):
                    value=row[key].upper()
                    if value not in (('A','I') if key=='movetype' else ('A',) if air_attack else ('S','C')):raise ValueError('unsupported dynamic state property')
                    values[key]=Expr('string',value).document()
            elif kind in MOTION_KINDS:
                allowed={'x','y'}
                if pause:raise ValueError('paused aerial motion needs an explicit freeze-time policy')
                values=motion_values(kind,row,number,airborne=air_attack)
            elif kind=='assertspecial':
                allowed={'flag','flag2','flag3'}
                values=assert_special_values(row)
            elif kind=='targetstate':
                if pause or not profile.get('pairedTargetStateEnabled'):raise ValueError('TargetState requires bounded ordinary root phase and paired source proof')
                allowed={'value','id','index'}
                from .source_targets import integer as target_integer
                values={k:target_integer(parse_expression(row[k])).document() for k in ('value','id','index')}
            elif kind=='targetbind':
                if pause or not profile.get('pairedTargetBindEnabled'):raise ValueError('TargetBind requires bounded ordinary root phase and paired source proof')
                allowed={'id','index','time','pos'}
                from .source_target_bind import fields as bind_fields
                values=bind_fields(row)
            elif kind=='targetdrop':
                if pause:raise ValueError('paused TargetDrop requires its source phase proof')
                allowed={'excludeid','keepone'}
                from .source_targets import drop_values
                values=drop_values({k:v for k,v in row.items() if k not in common})
            elif kind=='attackdist':
                allowed={'value'}
                distance=fighter.get('forwardGuardDistance')
                # No arbitrary expressions, extra axes or inferred default source distance.
                valid_distance=(isinstance(distance,dict) and set(distance)=={'numerator','denominator'}
                    and type(distance['numerator']) is int and type(distance['denominator']) is int
                    and 0<distance['numerator']<=2147483647 and 0<distance['denominator']<=2147483647
                    and distance['denominator']<=65536*distance['numerator']
                    and distance['numerator']<=8192*distance['denominator'])
                valid_time=condition==constant(1)
                if condition.kind=='binary' and condition.value=='=' and len(condition.args)==2:
                    subject,at=condition.args
                    if subject==Expr('symbol','time') and at.kind=='number' and re.fullmatch(r'\d+',at.value):
                        valid_time=int(at.value)<total
                    elif subject.kind=='symbol' and at==constant(0):
                        match=re.fullmatch(r'animelemtime\(([1-9]\d*)\)',subject.value)
                        valid_time=match is not None and int(match[1])<=len(starts)
                if (zero_attack_dist or air_attack or pause or row.get('value')!='0' or not valid_distance or not valid_time):
                    raise ValueError('AttackDist requires one literal zero-front root write, explicit default range and finite clock')
                zero_attack_dist=True;values={'value':constant(0).document()}
            elif kind=='hitdef':
                if pause:raise ValueError('paused HitDef requires an explicit freeze-time contact policy')
                allowed={'attr','damage','getpower','givepower','animtype','air.animtype','guardflag','hitflag','priority','pausetime','guard.pausetime','sparkno','guard.sparkno','sparkxy','hitsound','guardsound','ground.type','ground.slidetime','ground.hittime','guard.hittime','ground.velocity','guard.velocity','airguard.velocity','ground.cornerpush.veloff','air.cornerpush.veloff','air.type','air.velocity','air.hittime','fall.yvelocity','yaccel','id'}
                if profile.get('sourceGuardContact') is True:allowed.update(('guard.slidetime','guard.ctrltime'))
                if not row.get('attr','').strip():
                    if set(row)-common-{'attr'}:raise ValueError('disabled HitDef cannot discard additional fields')
                    values={'disable':constant(1).document()}
                else:hitdefs[index]=row
            elif kind=='playsnd':
                if pause:raise ValueError('paused sound replay requires event-clock lowering')
                boundary={**constants,'time':total,'animtime':0,'anim':action_id,'stateno':entry_state,
                    **{f'animelemtime({i+1})':total-start for i,start in enumerate(starts)}}
                boundary_expression=lower_expression(ast_document(c['condition']),boundary,variables,externals)
                try:terminal_sound=bool(evaluate(boundary_expression,{}))
                except ExpressionError:terminal_sound=True
                if terminal_sound:raise ValueError('terminal sound needs an event clock independent of the cleared move')
                allowed={'value','channel'};match=re.fullmatch(r'[sS]?(\d+)\s*,\s*(\d+)',row['value'])
                if not match:raise ValueError('dynamic/common sound identity unsupported')
                identity=f'{match[1]},{match[2]}';sound=policy.get('soundResources',{}).get(identity,f'res://data/characters/{visual_id}/sounds/{match[1]}-{match[2]}.wav')
                if not isinstance(sound,str):raise ValueError('ambiguous source sound identity')
                item={'tick':0,'sourceController':index,'original':identity,'sound':sound}
                if 'channel' in row:item['channel']=integer(row['channel'])
                sounds.append(item)
            elif kind=='changestate' and ordered and index in ordered['autoControllers']:
                # Its precise conditions are linked as native ContactTransition after compilation.
                # Retain the slot so HitDef and sound ownership indices do not shift.
                kind='null';condition=constant(0);allowed={'value','ctrl'}
            elif kind=='changestate':
                allowed={'value','ctrl'}
                if air_attack:
                    if (index!=len(state['controllers'])-1 or row.get('ctrl','0')!='0' or pause or persistent!=1
                        or profile['terminalStates'].get(row['value'])!='Landing' or not landing_trigger(condition)):
                        raise ValueError('unsupported landing transition: expected native Landing adapter on downward floor contact')
                    terminal=integer(row['value'])
                    # Shared airborne integration owns floor crossing; no duplicate controller work.
                    if set(row)-common-allowed:raise ValueError('unmapped landing fields')
                    continue
                if index!=len(state['controllers'])-1 or (profile['terminalStates'].get(row['value'])!='Standing' and not (profile.get('sourceCrouchReturn') is True and header.get('type')=='C' and row['value']=='11' and profile['terminalStates'].get(row['value'])=='Crouching')) or row.get('ctrl')!='1' or pause:
                    raise ValueError('unmapped state exit dependency')
                try:fires=[t for t in range(total+1) if evaluate(condition,{'animtime':t-total,'time':t})]
                except ExpressionError:raise ValueError('dynamic terminal requires runtime transition lowering')
                if fires!=[total]:raise ValueError('source exit is not exactly the native animation terminal')
                terminal=integer(row['value']);kind='null';condition=constant(0)
            elif kind=='movehitreset':
                # 接触纪元重置：源语义「重置本招式的命中标志」，允许下一次接触重新结算。
                allowed=set()
                if pause:raise ValueError('paused contact reset needs an explicit contact policy')
            elif kind!='null':raise ValueError('unmapped body controller: '+kind)
            if set(row)-common-allowed:raise ValueError('unmapped controller fields: '+','.join(sorted(set(row)-common-allowed)))
            # This side-age condition is backed by MatchSession, not an input constant or Time=0.
            first_round=Expr('binary','=',(Expr('symbol','roundsexisted'),Expr('number','0')))
            if kind=='varrangeset' and ast_document(c['condition'])==first_round:
                predicate=first_round.document()
            else:predicate=runtime_document(condition,variables,predicate=True)
            if profile.get('pairedTargetBindEnabled'):
                from .source_target_bind import prove_state_reads
                prove_state_reads(predicate,values)
            controllers.append({'kind':kind,'condition':predicate,'persistent':persistent,'ignoreHitPause':bool(pause),'values':values})
        if terminal is None:raise ValueError('source action lacks a proved native terminal')
        clock_contexts=[{'time':t,'animtime':t-total,'anim':action_id,'stateno':entry_state,
            **{f'animelemtime({i+1})':t-start for i,start in enumerate(starts)}} for t in range(total+1)]
        # 接触实例身份：每个非空 HitDef 载荷占用一个独立接触组（1..32）。
        # 同一接触组在同一攻击实例内只结算一次；MoveHitReset 推进接触纪元，
        # 表示一次明确的重新发动（等价原引擎「重置命中标志」）。
        payload_order=sorted(hitdefs)
        if len(payload_order)>32:raise ValueError('too many HitDef payloads for the 32 contact-group identity')
        contact_groups={index:position+1 for position,index in enumerate(payload_order)}
        boxes={k:collision_boxes(action,k,normalize_edges=True) for k in (1,2)}
        ticks={t for t,i in enumerate(flat) if boxes[1][i]}
        if not ticks or not hitdefs:raise ValueError('ordinary attack needs original HitDef and AIR attack boxes')
        payload_ticks=latched_payload_ticks(controllers,payload_order,clock_contexts[:-1],ticks)
        for index in payload_order:
            if not payload_ticks[index]:
                c=state['controllers'][index];file=c['file'];line=c['line']
                raise ValueError('HitDef payload has no reachable contact window')
        active_ticks={t for selected in payload_ticks.values() for t in selected}
        first,last=min(active_ticks),max(active_ticks)
        if first<1:raise ValueError('native attack phases require startup')
        native_slots={};ordinary=0
        for i,controller in enumerate(controllers):
            if controller['kind'] not in MOTION_KINDS:
                native_slots[i]=ordinary;ordinary+=1
        for sound in sounds:sound['sourceController']=native_slots[sound['sourceController']]
        attacks=[];owners=[];attack_kind=None
        for index in payload_order:
            row=hitdefs[index]
            attr=split_values(row['attr'])
            if len(attr)!=2 or attr[0].upper()!=header['type'] or attr[1].upper() not in ('NA','SA','HA'):raise ValueError('unsupported HitDef attribute')
            if attack_kind is not None and attack_kind!=attr[1].upper():raise ValueError('mixed attack kinds need explicit input-buffer policy')
            attack_kind=attr[1].upper();guard=row['guardflag'].upper()
            height={'MA':'Mid','HA':'High','LA':'Low','M':'Mid','H':'High','L':'Low'}.get(guard)
            if height is None or row.get('hitflag','MAF').upper()!='MAF':raise ValueError('unmapped hit/guard eligibility')
            if row.get('animtype','Light').lower() not in (('light','medium','hard') if profile.get('sourceGroundHitContact') is True else ('light','hard')):raise ValueError('unmapped ground reaction')
            def capture_tuple(raw, source_field, destinations):
                c=state['controllers'][index]
                expressions=split_values(raw)
                if len(expressions)>len(destinations):raise ValueError('invalid dynamic HitDef tuple')
                out=[]
                for expression,destination in zip(expressions,destinations):
                    resolver=profile.get('objectOperandResolver')
                    tree=parse_expression(expression) if resolver else None
                    if tree is not None and any(x.kind=='redirect' or x.kind=='call' and (x.value=='numhelper' or x.value in ('var','fvar') and len(x.args)==1 and x.args[0].kind=='number' and key_of(x) in profile.get('rootObjectSlots',())) for x in tree.walk()):
                        try:
                            resolved=resolver(entry_state,c,source_field,tree)
                            legal=(0,100000) if destination in ('damage','guarddamage') else (0,60)
                            lowered=runtime_document(lower_expression(resolved,constants,variables,externals),variables,
                                                     required_range=legal)
                        except ValueError as error:
                            report['gaps'].append({'file':c['file'],'line':c['line'],
                                'field':source_field,'reason':str(error)})
                            raise
                        controllers[index]['values'][destination]=lowered
                        # The native descriptor requires a structural scalar. For dynamically
                        # authored fields F4 must use the activation, never this placeholder.
                        out.append(0)
                    else:
                        try:out.append(integer(expression))
                        except ValueError:
                            if resolver:report['gaps'].append({'file':c['file'],'line':c['line'],
                                'field':source_field,'reason':'unproved integer or dynamic HitDef field'})
                            raise
                return out
            damage=capture_tuple(row.get('damage','0,0'),'damage',('damage','guarddamage'))
            pause=capture_tuple(row.get('pausetime','0,0'),'pausetime',('hitpauseattacker','hitpausedefender'))
            block_field='guard.pausetime' if 'guard.pausetime' in row else 'pausetime'
            blockpause=capture_tuple(row.get(block_field,'0,0'),block_field,('guardpauseattacker','guardpausedefender'))
            if len(damage) not in (1,2) or min(damage)<0 or len(pause)!=2 or len(blockpause)!=2:raise ValueError('invalid HitDef damage/pause tuple')
            hit=integer(row['ground.hittime'])
            if profile.get('sourceGuardContact') is True:
                from .common_guard_contact import literal_guard_values
                native_pause,native_guard_hit,_,_,native_guard_velocity=literal_guard_values(row)
                if blockpause!=native_pause:raise ValueError('guard pause projection drift')
                # Legacy positive structural carrier; source receipt keeps true 0.
                block=max(1,native_guard_hit)
            else:
                block=integer(row.get('guard.hittime',str(hit)))
            if min(hit,block)<1:raise ValueError('native stun must be positive')
            if not profile.get('sourceGroundHitContact') and 'ground.slidetime' in row and integer(row['ground.slidetime'])!=hit:raise ValueError('independent slide duration requires explicit motion lowering')
            velocities=[number(v) for v in split_values(row.get('ground.velocity','0'))]
            if len(velocities)!=1 or velocities[0]>0:raise ValueError('ground launch/pull needs another motion lowering')
            back=native_guard_velocity if profile.get('sourceGuardContact') is True else number(row.get('guard.velocity','0'))
            if back>0:raise ValueError('guard pull needs another motion lowering')
            for key in ('ground.cornerpush.veloff','air.cornerpush.veloff'):
                if key in row and number(row[key])!=0:raise ValueError('nonzero source corner push needs mapping')
            feedback_fields={'sparkno','guard.sparkno','sparkxy','hitsound','guardsound'} & set(row)
            if feedback_fields and policy.get('publicFeedbackAdapter')!='NewKOF':raise ValueError('source feedback requires explicit NewKOF public adapter')
            if feedback_fields:report['adaptations'].append({'fields':sorted(feedback_fields),'target':'NewKOF public combat feedback','sourceController':index})
            hit_priority=None
            if emit_priority:
                # Only a literal bounded Hit trade type. Missing priority uses Ikemen's native 4,Hit default.
                match=re.fullmatch(r'([0-7])\s*,\s*hit',row.get('priority','4,Hit').strip(),re.IGNORECASE)
                if not match:raise ValueError('static HitDef priority requires literal 0..7,Hit')
                hit_priority=int(match[1])
                report['adaptations'].append({'field':'priority','target':'opt-in root melee settlement',
                    'sourceController':index,'value':hit_priority})
            elif 'priority' in row:
                if row['priority'].replace(' ','').lower()!='4,hit':raise ValueError('nonstandard source priority unsupported')
                report['adaptations'].append({'field':'priority','target':'native shared melee clash/settlement','sourceController':index})
            for key in ('ground.type','air.type'):
                if key in row and row[key].lower() not in ('high','low'):raise ValueError('unmapped source reaction type: '+key)
            if 'air.animtype' in row and row['air.animtype'].lower() not in ('light','hard','back'):raise ValueError('unmapped air animation type')
            if 'air.hittime' in row and integer(row['air.hittime'])<1:raise ValueError('invalid source air stun')
            if 'id' in row:
                selection_id=integer(row['id'])
                if not 0<=selection_id<=2147483647:raise ValueError('invalid source hit identity')
                controllers[index]['values']['id']=constant(selection_id).document()
            if 'sparkxy' in row and len([integer(v) for v in split_values(row['sparkxy'])])!=2:raise ValueError('invalid source spark position')
            for key in ('sparkno','guard.sparkno'):
                if key in row:integer(row[key].lstrip('sS'))
            for key in ('hitsound','guardsound'):
                if key in row and not re.fullmatch(r'[sS]?\d+\s*,\s*\d+',row[key]):raise ValueError('dynamic source feedback sound unsupported')
            if 'airguard.velocity' in row and len([number(v) for v in split_values(row['airguard.velocity'])])!=2:raise ValueError('invalid source air guard motion')
            if 'fall.yvelocity' in row:number(row['fall.yvelocity'])
            air_fields={k for k in row if k.startswith(('air.','airguard.')) or k in ('yaccel','fall.yvelocity')}
            if air_fields and 'air.velocity' not in row:raise ValueError('air response fields require a complete air velocity adapter')
            if 'yaccel' in row and number(row['yaccel'])<=0:raise ValueError('air gravity must be positive')
            for t in payload_ticks[index]:
                for box in boxes[1][flat[t]]:
                    left,top,right,bottom=box;a=deepcopy(policy['attack'])
                    a.update(offsetForward=frac(Fraction(left+right,2)),offsetUp=frac(Fraction(-top-bottom,2)),halfWidth=frac(Fraction(abs(right-left),2)),halfHeight=frac(Fraction(abs(bottom-top),2)),
                        firstActiveFrame=t-first,lastActiveFrame=t-first,damage=damage[0],guardDamage=damage[1] if len(damage)>1 else 0,height=height,
                        hitstunFrames=hit,blockstunFrames=block,groundKnockback=frac(-velocities[0]),blockKnockback=frac(-back),
                        groundHitReaction=('Light' if row.get('animtype','Light').lower()=='light' else 'Heavy')+('Low' if row.get('ground.type','High').lower()=='low' else ''),groundGuardOnly='A' not in guard,rejectsLyingTargets=True,contactGroup=contact_groups[index],
                        hitstopByOutcome={'hit':dict(zip(('attackerFrames','defenderFrames'),pause)),'block':dict(zip(('attackerFrames','defenderFrames'),blockpause))})
                    if profile.get('emitSourceHitAttr'):a['sourceHitAttr']=','.join(x.upper() for x in attr)
                    if hit_priority is not None:a['hitPriority']=hit_priority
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
                    attacks.append(a);owners.append(native_slots[index])
            if 'air.velocity' in row:report['adaptations'].append({'fields':sorted(set(row)&{'air.animtype','air.type','air.hittime','airguard.velocity','fall.yvelocity'}),'target':'native public air hit/recovery rules','sourceController':index})
        move={'moveId':move_id,'commandId':command_id,'displayName':f'Attack State {entry_state}','allowedFrom':{'S':'Standing','C':'Crouching','A':'Airborne'}[entry['statetype']],
            'startupFrames':first,'activeFrames':last-first+1,'recoveryFrames':total-last-1,'attacks':attacks,'throws':[],'projectiles':[],'cancels':[],
            'hurtboxTimeline':[{'frames':f['time'],'boxes':[rectangle(b) for b in frame_boxes]} for f,frame_boxes in zip(action['frames'],boxes[2])],
            'sourceProgram':{'format':1,'state':entry_state,'animation':action_id,'frameStarts':starts,'initialMoveType':'A','initialStateType':header['type'],
                'initialVariables':variables,'attackOwners':owners,'controllers':controllers}}
        if zero_attack_dist:
            move['guardThreatFrames']=total
        if air_attack:
            move['sourceProgram'].update(initialPhysics='A',landingState=terminal)
            if velocity is not None:
                move['sourceProgram']['initialVelocity']={axis:fixed_point_raw(v,'initial velocity')
                    for axis,v in zip(('x','y'),velocity)}
        if attack_kind in ('NA','SA'):move['actionBufferFrames']=11 if attack_kind=='NA' else 5
        if 'facep2' in header:move['faceOpponentOnStart']=bool(integer(header['facep2']))
        fighter['moves']=[move];clip='source_'+str(entry_state)
        binding['clips'][clip]={'action':action_id,'clock':'move','loop':False,'layer':integer(header.get('sprpriority','0'))}
        binding['moves'][move_id]={phase:clip for phase in ('Startup','Active','Recovery')}
        if sounds:binding['moveSounds'][move_id]=sounds
        report.update(status='complete-in-profile-pending-runtime-validation',mappedBodyControllers=len(controllers),entryRoutesMatched=len(routes),
            excludedEntryRoutes=len(excluded),excludedRoutes=excluded,sourceAnimation=action_id,animationFrames=total,controlReturnsAt=None if air_attack else total,
            stateFile=state['file'],stateLine=state['line'],dependencyCoverage={'required':[entry_state,terminal],'sourceBodies':[entry_state],
                'declaredTerminalAdapters':[terminal],'resolved':2,'total':2},controllerExecution='bounded-runtime-native-combat')
    except (ValueError,KeyError,ExpressionError) as error:
        fighter['moves']=[];fighter['commands']=[]
        report['gaps'].append({'file':file,'line':line,'field':'combat-profile','reason':str(error)})
    return fighter,binding,report
