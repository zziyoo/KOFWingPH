"""Explicit source-owned standing program used by the unified registry."""
from fractions import Fraction
import re

from .combat import frac, rectangle
from .combat_profile import runtime_document, constant
from .expressions import Expr, trigger_expression, parse_expression
from .state200 import collision_boxes
from .whole_registry import SourceGap
from .source_coordinates import base_mugen1
from .source_global_bank import slot_ref


def immobile_standing_friction(row, info, sections):
    member=info.get('characterCnsMember')
    if not member:
        raise SourceGap(row,'stand.friction','source neutral S needs an unambiguous DEF-selected CNS')
    movement=[s for s in sections if s['file']==member and
              (s['title']=='movement' or s['title'].endswith('.movement'))]
    if len(movement)>1 or movement and movement[0]['title']!='movement':
        raise SourceGap(movement[0],'stand.friction','source neutral S needs an unambiguous nonlocalized [Movement] friction')
    section=movement[0] if movement else None
    values=[v for k,v in section['entries'] if k=='stand.friction'] if section else []
    if len(values)>1:
        raise SourceGap(section,'stand.friction','source neutral S has ambiguous duplicate friction')
    # Pinned CharMovement.init default. Explicit value remains exact; we
    # prove fixed zero motion only, not any rounded runtime movement coefficient.
    value=values[0] if values else '0.85'
    if not re.fullmatch(r'(?:[01](?:\.[0-9]{1,9})?|\.[0-9]{1,9})',value) or not 0<=Fraction(value)<=1:
        raise SourceGap(section or row,'stand.friction','source neutral S requires a finite decimal friction in [0,1]')
    return {'file':member,'line':section['line'] if section else None,
            'frictionOrigin':'authored' if values else 'source-default','friction':frac(value)}


def standing_birth(row, policy):
    """Resolve the isolated NewKOF Standing sprite role, not a source intro."""
    def fail(message):
        raise SourceGap(row,'anim','source neutral: '+message)
    binding=policy.get('binding')
    if not isinstance(binding,dict):
        fail('omitted animation needs an explicit standing birth binding')
    version=binding.get('schemaVersion',1)
    if type(version) is not int or version not in (1,2):
        fail('unproved standing birth binding schemaVersion')
    states=binding.get('states',{})
    if not isinstance(states,dict):
        fail('invalid states map for standing birth')
    explicit='Standing' in states
    # AnimationResolver supplies the canonical idle role in the isolated
    # native standing domain; SpriteBinding.ResolveStateClip preserves it
    # unless an explicit, valid Standing mapping is present. Visual fallback
    # and arbitrary clip ordering are not proof of an owned birth animation.
    clip=states['Standing'] if explicit else 'idle'
    origin='explicit-standing-role' if explicit else 'implicit-idle-role'
    clips=binding.get('clips')
    if not isinstance(clip,str) or not clip or not isinstance(clips,dict) or clip not in clips:
        fail('missing valid explicit Standing clip' if explicit else 'omitted animation needs a linked canonical idle clip')
    target=clips[clip]
    if type(target) is int:
        action=target
    elif isinstance(target,dict):
        action=target.get('action')
        if target.get('clock','move') not in ('move','phase'):
            fail('invalid standing birth clip clock')
        zero=('startTick','firstFrame','offsetX','offsetY','layer')
        if any(type(target.get(k,0)) is not int or target.get(k,0)!=0 for k in zero) or (
            'lastFrame' in target or 'frameSchedule' in target or target.get('loop',True) is not True or
            target.get('silhouetteColor') is not None):
            fail('standing birth must denote a whole AIR without slicing, retiming, or appearance overrides')
    else:
        fail('invalid standing birth clip action')
    if type(action) is not int or not 0<=action<=9_999_999:
        fail('standing birth clip action must be a bounded nonnegative integer')
    return {'action':action,'clip':clip,'origin':origin}


def prove_native_standing_turn(condition,link):
    """Only the final, exact no-control owned standing Turn guard is admitted.
    Keep the authored slot/constant and allowed topology modes; no character ID,
    root slot, missing predicate, or alternate state receives implicit semantics.
    """
    def flatten(e,op):
        if e.kind=='group' and len(e.args)==1:return flatten(e.args[0],op)
        if e.kind in ('group','binary') and e.value==op:
            return [value for child in e.args for value in flatten(child,op)]
        return [e]
    required=[parse_expression('ctrl=0'),parse_expression('p2dist x<0')]
    remaining=flatten(condition,'&&')
    for guard in required:
        if remaining.count(guard)!=1:raise ValueError('needs explicit no-control and live behind predicates')
        remaining.remove(guard)
    if len(remaining)!=2:raise ValueError('needs exactly one owned integer comparison and one explicit team-mode guard')
    operand=next((e for e in remaining if e.kind=='binary' and e.value=='=' and slot_ref(e.args[0])),None)
    if operand is None:raise ValueError('missing owned integer equality')
    slot=slot_ref(operand.args[0]);literal=operand.args[1]
    if not slot.startswith('var(') or literal.kind!='number' or not re.fullmatch(r'[0-9]{1,7}',literal.value):
        raise ValueError('requires a bounded literal owned integer equality')
    if not link or not link.native_integers or slot not in {f'var({n})' for n in link.native_integers['slots']} or not mode_initializer(link,slot):
        raise ValueError('missing initialized same-seat native integer bank for '+slot)
    remaining.remove(operand)
    modes=[]
    for e in flatten(remaining[0],'||'):
        if e not in (parse_expression('TeamMode=Single'),parse_expression('TeamMode=Turns')):
            raise ValueError('requires explicit supported Single/Turns topology guard')
        modes.append(e.args[1].value)
    if len(modes)!=len(set(modes)):raise ValueError('duplicate team mode guard')
    return {'slot':int(slot[4:-1]),'equals':int(literal.value),'teamModes':sorted(modes),'requiresCtrlFalse':True},slot


def lower(row, actions, policy, info, sections=(), link=None, *, opening_own_random=False,native_standing_turn=False):
    def fail(at, key, why):
        raise SourceGap(at,key,'source neutral: '+why)
    def number(at,key,s):
        if not isinstance(s,str) or not s.isascii() or not s.isdecimal() or len(s)>7:
            fail(at,key,'expected a bounded nonnegative integer '+key)
        return int(s)
    head=dict(row['entries'])
    try:base_mugen1(info)
    except ValueError as error:
        fail({'file':info.get('definitionMember',row['file']),'line':info.get('definitionInfoLine',row['line'])},
             'localcoord',str(error))
    if len(head)!=len(row['entries']) or not set(head)<={'type','movetype','physics','sprpriority','anim'} or (
       head.get('type')!='S' or head.get('movetype','I')!='I' or head.get('physics') not in ('N','S') or head.get('sprpriority','0')!='0'):
        fail(row,'statedef','requires standing nonattacking N or proved immobile S and default layer (no inferred physics)')
    standing=immobile_standing_friction(row,info,sections) if head['physics']=='S' else None
    # Native StateDef anim=-1 is the no-switch sentinel, not AIR -1.
    # Use exactly the existing inheritance path; the standing birth binding
    # is still required and the preserved runtime clock is never fabricated.
    inherit_anim='anim' not in head or head.get('anim')=='-1'
    birth=(standing_birth(row,policy) if inherit_anim else
           {'action':number(row,'anim',head['anim']),'clip':None,'origin':'authored-state-header'})
    if head.get('anim')=='-1':birth['headerAnimation']='explicit-minus-one'
    initial=birth['action']
    program=[];ignored=[];needed={initial};slots=set();native_clock=False;random_slots=set()
    turn=None
    for c in row['controllers']:
        kind=c['type'];f=dict(c['entries'])
        # Same trigger1 entries are conjunctions in the source parser; controller
        # properties are not. Reject duplicate nontrigger fields, not valid groups.
        fields=[k for k,v in c['entries'] if not k.startswith('trigger')]
        if len(fields)!=len(set(fields)):fail(c,'type','duplicate controller fields')
        try:condition=trigger_expression(c['entries'])
        except ValueError as e:raise SourceGap(c,'trigger',str(e)) from e
        common={'type','persistent','ignorehitpause'}
        if f.get('persistent','1')!='1' or f.get('ignorehitpause','0')!='0':
            fail(c,'pause','unsupported persistence or ignorehitpause')
        if kind=='turn':
            if (not native_standing_turn or turn is not None or row['number']!=0 or standing is None or c is not row['controllers'][-1] or
                set(fields)-common or not link or not link.round_entry or link.round_entry.get('openingHost') is not True):
                fail(c,'turn','requires the explicitly owned final State 0 Turn in an authoritative opening host')
            try:turn,slot=prove_native_standing_turn(condition,link)
            except ValueError as error:fail(c,'turn',str(error))
            native_clock=True;slots.add(slot);continue
        if kind=='afterimage':
            from .native_neutral_afterimage import prove
            ignored.append(prove(row,c,condition,link));continue
        if kind=='destroyself':
            if condition!=parse_expression('ishelper') or set(fields)-common:
                fail(c,'destroyself','destroyself is excluded only by an exact root-false IsHelper condition')
            ignored.append(dict(file=c['file'],line=c['line'],kind='root-false-ishelper'));continue
        if kind in ('changeanim','velset'):
            keys=set(fields)-common
            if kind=='changeanim':
                if keys!={'value'}:fail(c,'changeanim','changeanim needs one local AIR value')
                if re.fullmatch(r'[0-9]{1,7}',f['value']):
                    value=number(c,'changeanim',f['value']);needed.add(value)
                    operands={'animation':constant(value).document()}
                else:
                    try:
                        selector=parse_expression(f['value'])
                        if selector.kind!='call' or selector.value!='ifelse' or len(selector.args)!=3:
                            raise ValueError('expected a literal AIR or bounded ifelse with two literal AIR targets')
                        test,yes,no=selector.args
                        if any(n.kind!='number' or not re.fullmatch(r'[0-9]{1,7}',n.value) for n in (yes,no)):
                            raise ValueError('ifelse requires two bounded nonnegative literal AIR targets')
                        test,uses_clock,mode_slots=finite_predicate(test,link)
                        if not uses_clock and not mode_slots:
                            raise ValueError('dynamic AIR selection requires a proved native clock or -2 mode operand')
                        native_clock=True;slots.update(mode_slots);needed.update((int(yes.value),int(no.value)))
                        expression=Expr('call','ifelse',(test,yes,no))
                        operands={'animation':runtime_document(expression,{})}
                    except ValueError as e:raise SourceGap(c,'changeanim','source neutral: '+str(e)) from e
            else:
                if keys!={'x','y'} or f.get('x')!='0' or f.get('y')!='0' or condition!=parse_expression('time=0'):
                    fail(c,'velset','velset requires explicit both-axis zero at entry')
                operands={'x':constant(0).document(),'y':constant(0).document()}
        elif kind=='varrandom' and opening_own_random:
            from .native_random import opening_var_random
            try:slot,value,ends=opening_var_random(c)
            except ValueError as error:fail(c,'varrandom',str(error))
            if link is None or link.native_integers is None or slot not in {f'var({n})' for n in link.native_integers['slots']} or not mode_initializer(link,slot):
                fail(c,'varrandom','native opening random requires a proved initialized own root integer bank')
            bounds=link.native_opening_random_ranges.get(slot)
            if bounds is None or not bounds[0]<=ends[0]<=ends[1]<=bounds[1]:
                fail(c,'varrandom','missing exact earlier source range inventory for the own random write')
            kind='varset';native_clock=True;slots.add(slot);random_slots.add(slot)
            operands={slot:runtime_document(value,{})}
        elif kind=='null' and not set(fields)-common:
            operands={}
        else:fail(c,kind,'unproved controller '+kind)
        if not neutral_predicate(condition):
            try:condition,uses_clock,mode_slots=finite_predicate(condition,link)
            except ValueError as e:raise SourceGap(c,'trigger','source neutral: '+str(e)) from e
            native_clock |= uses_clock or bool(mode_slots)
            slots.update(mode_slots)
        program.append(dict(kind=kind,condition=runtime_document(condition,{},predicate=True),
                            persistent=1,ignoreHitPause=False,values=operands))
    if native_standing_turn and turn is None:fail(row,'turn','explicit native standing Turn domain has no proved final controller')
    if sum(c['kind']=='velset' for c in program)!=1 or len(program)+(turn is not None)>64:
        fail(row,'velset','requires one explicit zero-velocity entry; residual source velocity is not modeled')
    if not any(c['kind']=='changeanim' for c in program) and inherit_anim:
        fail(row,'anim','no authored standing animation assignment')
    if link and link.native_integers is not None and not slots.intersection(
            f'var({n})' for n in link.native_integers['slots']):
        fail(row,'rootIntegerSlots','native integer bank requires a real owned root-neutral mode read')
    result=dict(state=row['number'],initialAnimation=initial,inheritAnimation=inherit_anim,
                program=dict(format=1,state=row['number'],animation=initial,frameStarts=[0],
                             initialMoveType='I',initialStateType='S',initialVariables={},attackOwners=[],controllers=program))
    if random_slots:result['openingOwnRandom']=True
    if turn is not None:result['nativeStandingTurn']=turn
    if standing is not None:
        result['program']['initialPhysics']='S'
        result['immobileStandFriction']=standing['friction']
    clock=None
    if native_clock:
        result['sourceAirClock']=True
        clock={'model':'finite-owned-air/control-before-advance',
               'rootModeSlots':sorted(slots),
               'modeProvider':('same-seat-native-owner-and-source-writes' if slots.intersection(
                   f'var({n})' for n in (link.native_integers or {}).get('slots',())) else
                   'same-seat-source-minus-two') if slots else None}
    return result,needed,ignored,standing,birth,clock


def mode_initializer(link, slot):
    if not link or slot not in link.root_ranges:return False
    if any(slot==f'var({n})' for n in (link.native_integers or {}).get('slots',())):return True
    initial=min((w['order'] for w in link.global_controllers if w['slot']==slot and w['kind']=='VarSet' and
                 w['condition']==constant(1).document()),default=None)
    if initial is None:return False
    def reads(node):
        if not isinstance(node,dict):return False
        return (node.get('kind')=='rootvar' and node.get('value')=='var' and
                slot=='var('+str(int(node['args'][0]['value']))+')') or any(reads(a) for a in node.get('args',()))
    for w in link.global_controllers:
        if w['order']<initial and (reads(w['condition']) or reads(w['value']) or
                w['slot']==slot and w['kind']=='VarAdd'):
            raise ValueError('source reader precedes unconditional -2 initializer for '+slot)
    if any(rule['phase']=='GlobalTick' and rule.get('order',-1)<initial and reads(rule.get('condition'))
           for rule in link.rules):
        raise ValueError('source creation guard precedes unconditional -2 initializer for '+slot)
    return True


def finite_predicate(condition, link):
    slots=set();clock=False
    def literal(e, negative=False):
        neg=negative and e.kind=='unary' and e.value=='-' and len(e.args)==1
        n=e.args[0] if neg else e
        if n.kind!='number' or not re.fullmatch(r'[0-9]{1,7}',n.value):
            raise ValueError('AIR/mode comparison requires a bounded integer literal')
        return -int(n.value) if neg else int(n.value)
    def visit(e):
        nonlocal clock
        if e.kind=='group' and len(e.args)==1:return visit(e.args[0])
        if e.kind=='number' and e.value in ('0','1'):return e
        if e.kind in ('binary','group') and e.value in ('&&','||') and len(e.args)==2:
            return Expr(e.kind,e.value,tuple(visit(a) for a in e.args))
        if e.kind=='interval' and e.args[0]==Expr('symbol','anim'):
            a,b,c=e.args
            if literal(b)>literal(c):raise ValueError('AIR interval is reversed')
            left='>=' if e.value[-2]=='[' else '>'
            right='<=' if e.value[-1]==']' else '<'
            if e.value.startswith('!='):
                left,right={'<=':'>','<':'>=','>=':'<','>':'<='}[left],{'<=':'>','<':'>=','>=':'<','>':'<='}[right]
            return Expr('group','||' if e.value.startswith('!=') else '&&',
                        (Expr('binary',left,(a,b)),Expr('binary',right,(a,c))))
        if e.kind=='binary' and e.value in ('=','!=','<','<=','>','>=') and len(e.args)==2:
            a,b=e.args
            if a in (Expr('symbol','time'),Expr('symbol','anim')):
                return Expr('binary',e.value,(a,constant(literal(b))))
            if a==Expr('symbol','animtime'):
                clock=True
                return Expr('binary',e.value,(a,constant(literal(b,True))))
            if (slot:=slot_ref(a)) and slot.startswith('var('):
                if not mode_initializer(link,slot):
                    raise ValueError('missing unconditional same-seat -2 initializer for '+slot)
                slots.add(slot)
                lo,hi=link.root_ranges[slot]
                left=Expr('rootvar','var',(constant(int(a.args[0].value)),constant(lo),constant(hi)))
                return Expr('binary',e.value,(left,constant(literal(b,True))))
        raise ValueError('only bounded Time, Anim, finite AnimTime, and proved -2 integer modes are supported')
    return visit(condition),clock,slots


def neutral_predicate(e):
    if e.kind=='number':return e.value in ('0','1')
    if e.kind in ('group','binary') and e.value in ('&&','||'):
        return bool(e.args) and all(neutral_predicate(a) for a in e.args)
    if e.kind=='group' and len(e.args)==1:return neutral_predicate(e.args[0])
    if e.kind!='binary' or e.value not in ('=','!=','<','<=','>','>='):return False
    a,b=e.args
    return (a==Expr('symbol','time') or a==Expr('symbol','anim')) and b.kind=='number' and b.value.isdecimal() and len(b.value)<=7


def air_data(row, actions, needed, *, finite_clock=False, allowed_held=()):
    if finite_clock and len(needed)>128:
        raise SourceGap(row,'anim','source neutral finite AIR domain exceeds the runtime corpus budget')
    timelines={}
    for n in sorted(needed):
        found=actions.get(n,())
        if len(found)!=1:raise SourceGap(row,'anim',f'source neutral AIR {n} is missing or ambiguous')
        action=found[0];frames=action['frames'];times=[f['time'] for f in frames]
        if not frames or len(frames)>128 or any(not 0<t<=3600 for t in times[:-1]) or times[-1]==0:
            raise SourceGap(row,'anim',f'source neutral AIR {n} has unproved element times')
        hold=times[-1]==-1
        if finite_clock and hold and n not in allowed_held:raise SourceGap(row,'anim',f'source neutral AIR {n} must be finite for the native clock')
        loop=action['loop_start']
        if hold:times[-1]=1
        boxes=collision_boxes(action,2,normalize_edges=True)
        if sum(times)>3600 or min(times)<=0 or loop is not None and (hold or not 0<=loop<len(times)) or any(
            len(box)>16 or box and frame['flip'] for box,frame in zip(boxes,frames)):
            raise SourceGap(row,'anim',f'source neutral AIR {n} has unproved loop or Clsn2 geometry')
        starts=[];t=0
        for length in times:starts.append(t);t+=length
        timelines[n]=dict(animation=n,total=t,loopStart=None if loop is None else starts[loop],
                          held=hold,starts=starts,hurtboxes=[[rectangle(x) for x in hits] for hits in boxes])
    return timelines
