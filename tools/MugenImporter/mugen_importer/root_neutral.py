"""Explicit source-owned standing program used by the unified registry."""
from fractions import Fraction
import re

from .combat import frac, rectangle
from .combat_profile import runtime_document, constant
from .expressions import Expr, trigger_expression, parse_expression
from .state200 import collision_boxes
from .whole_registry import SourceGap
from .source_coordinates import base_mugen1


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


def lower(row, actions, policy, info, sections=()):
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
    birth=({'action':number(row,'anim',head['anim']),'clip':None,'origin':'authored-state-header'}
           if 'anim' in head else standing_birth(row,policy))
    initial=birth['action']
    program=[];ignored=[];needed={initial}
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
        if kind=='destroyself':
            if condition!=parse_expression('ishelper') or set(fields)-common:
                fail(c,'destroyself','destroyself is excluded only by an exact root-false IsHelper condition')
            ignored.append(dict(file=c['file'],line=c['line'],kind='root-false-ishelper'));continue
        if kind in ('changeanim','velset'):
            keys=set(fields)-common
            if kind=='changeanim':
                if keys!={'value'}:fail(c,'changeanim','changeanim needs one local AIR value')
                value=number(c,'changeanim',f['value']);needed.add(value)
                operands={'animation':constant(value).document()}
            else:
                if keys!={'x','y'} or f.get('x')!='0' or f.get('y')!='0' or condition!=parse_expression('time=0'):
                    fail(c,'velset','velset requires explicit both-axis zero at entry')
                operands={'x':constant(0).document(),'y':constant(0).document()}
        elif kind=='null' and not set(fields)-common:
            operands={}
        else:fail(c,kind,'unproved controller '+kind)
        if not neutral_predicate(condition):
            fail(c,'trigger','only comparisons of Time or current Anim to literals, and boolean combinations, are proved')
        program.append(dict(kind=kind,condition=runtime_document(condition,{},predicate=True),
                            persistent=1,ignoreHitPause=False,values=operands))
    if sum(c['kind']=='velset' for c in program)!=1 or len(program)>64:
        fail(row,'velset','requires one explicit zero-velocity entry; residual source velocity is not modeled')
    if not any(c['kind']=='changeanim' for c in program) and 'anim' not in head:
        fail(row,'anim','no authored standing animation assignment')
    result=dict(state=row['number'],initialAnimation=initial,inheritAnimation='anim' not in head,
                program=dict(format=1,state=row['number'],animation=initial,frameStarts=[0],
                             initialMoveType='I',initialStateType='S',initialVariables={},attackOwners=[],controllers=program))
    if standing is not None:
        result['program']['initialPhysics']='S'
        result['immobileStandFriction']=standing['friction']
    return result,needed,ignored,standing,birth


def neutral_predicate(e):
    if e.kind=='number':return e.value in ('0','1')
    if e.kind in ('group','binary') and e.value in ('&&','||'):
        return bool(e.args) and all(neutral_predicate(a) for a in e.args)
    if e.kind=='group' and len(e.args)==1:return neutral_predicate(e.args[0])
    if e.kind!='binary' or e.value not in ('=','!=','<','<=','>','>='):return False
    a,b=e.args
    return (a==Expr('symbol','time') or a==Expr('symbol','anim')) and b.kind=='number' and b.value.isdecimal() and len(b.value)<=7


def air_data(row, actions, needed):
    timelines={}
    for n in sorted(needed):
        found=actions.get(n,())
        if len(found)!=1:raise SourceGap(row,'anim',f'source neutral AIR {n} is missing or ambiguous')
        action=found[0];frames=action['frames'];times=[f['time'] for f in frames]
        if not frames or len(frames)>128 or any(not 0<t<=3600 for t in times[:-1]) or times[-1]==0:
            raise SourceGap(row,'anim',f'source neutral AIR {n} has unproved element times')
        hold=times[-1]==-1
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
