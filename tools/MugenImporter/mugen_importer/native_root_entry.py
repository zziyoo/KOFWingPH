"""Bounded engine-selected positive root entry; never treats a generic state as an intro."""
import re
from .expressions import Expr
from .source_objects import expect,cond
from .native_range_set import inspect_local_ranges
from .root_neutral import standing_birth
from .whole_registry import SourceGap

def control_required(e):
    if e==Expr('symbol','ctrl'):return True
    if e.kind not in ('group','binary'):return False
    if e.value=='&&':return any(control_required(x) for x in e.args)
    if e.value=='||':return all(control_required(x) for x in e.args)
    return False

def prove(link,domain,states,actions,policy,air_text):
    anchor=link.original['states'][0]
    def unique(key):
        rows=states.get(key,[])
        expect(len(rows)==1,anchor,'nativeRoundEntry','missing or ambiguous source root state '+str(key))
        return rows[0]
    s=unique(5900)
    neutral=domain['rootNeutralState']
    target=unique(neutral)
    selected=domain.get('nativeOpeningState',neutral)
    if selected!=neutral:unique(selected)
    expect(neutral!=5900 and domain.get('nativeRoundStartState') is None,s,'nativeRoundEntry','ambiguous root lifecycle owner')
    # resetRound explicitly selects first AIR before entering source 5900.
    # Native StateDef anim=-1 leaves that selection (and its clock) untouched,
    # exactly like omitting anim. Do not admit arbitrary explicit resets.
    header=dict(s['entries'])
    expect(len(header)==len(s['entries']) and set(header)<={'type','anim'} and
           header.get('type','').upper()=='S' and header.get('anim','-1')=='-1',
           s,'nativeRoundEntry','unproved source entry header effects')
    expect(1<len(s['controllers'])<=33,s,'nativeRoundEntry','requires a bounded nonempty writer prefix and static exit')
    end=s['controllers'][-1]; fields=dict(end['entries'])
    opening=domain.get('nativeOpeningHost') is True
    # The fixed reference ctrl() is not an intro lock. An actual pre-fight
    # source pass must prove its own ctrl=0 exit and the engine's State 0
    # boundary, not reuse the historical immediately playable ctrl=1 lane.
    expect(not opening or neutral==0,end,'nativeOpeningHost','native opening host must reach actual source State 0')
    expected_ctrl='0' if opening else '1'
    expect(end['type']=='changestate' and len(fields)==len(end['entries'])==4 and {k:v.lower() for k,v in fields.items()}=={'type':'changestate','trigger1':'1','value':str(selected),'ctrl':expected_ctrl},end,'nativeRoundEntry','needs a final unconditional change to its authored neutral with ctrl='+expected_ctrl)
    for n,rows in states.items():
        if n in (-4,-3):expect(not any(r['controllers'] for r in rows),s,'nativeRoundEntry','unproved early global owner')
        for r in rows:
            for c in r['controllers']:
                if n==-2:
                    palette=c['type']=='palfx' and link.root_palette_enabled
                    expect(c['type'] in ('varset','varadd') or palette,c,'nativeRoundEntry','unproved startup negative-state ordering')
                    from .root_palette_source import native_early_guard
                    early=cond(c)
                    expect(native_early_guard(early,link.root_identity is not None) if palette else
                        all(node.kind in ('number','binary','unary','group') or
                        node.kind=='call' and node.value in ('var','fvar') for node in early.walk()),
                        c,'nativeRoundEntry','early guard could observe a different player, positive state or animation')

                if n==-1:expect(c['type']=='changestate' and control_required(cond(c)),c,'nativeRoundEntry','earlier command or automatic entry can preempt root bootstrap')
                if r!=s:expect(5900 not in c.get('stateDependencies',[]),c,'nativeRoundEntry','other source transfer can enter the native bootstrap')
                if selected!=neutral and (r!=s or c!=end):
                    expect(selected not in c.get('stateDependencies',[]),c,'nativeOpeningState','distinct opening state has another source owner or incoming transfer')
    # Do not infer the full table from just headers the generic AIR reader recognized.
    # Unknown clone/Copy Action, signed-but-unsupported keys, or duplicate headers can
    # change zero/least selection. Refuse ambiguity rather than choosing a positive fallback.
    ids=[]
    for line in air_text.splitlines():
        decl=line.split(';',1)[0].strip()
        expect(re.match(r'copy\s+action(?:\s|$)',decl,re.I) is None,s,'nativeRoundEntry','unproved Copy Action body in source AIR table')
        if not decl.startswith('['):continue
        header=re.fullmatch(r'\[\s*begin\s+action\s+([0-9]{1,9})\s*\]',decl,re.I)
        expect(header is not None,s,'nativeRoundEntry','unproved source AIR table declaration')
        ids.append(int(header[1]))
    expect(len(set(ids))==len(ids) and set(ids)=={n for n,rows in actions.items() if rows},s,'nativeRoundEntry','conflicting or incomplete AIR table for native birth')

    expect(bool(ids),s,'nativeRoundEntry','no source AIR at root selection')
    first=0 if 0 in ids else min(ids)
    expect(first>=0 and len(actions[first])==1,s,'nativeRoundEntry','source start animation is ambiguous or unavailable')
    try:birth=standing_birth(target,policy)
    except SourceGap as err:expect(False,target,'nativeRoundEntry',str(err))
    expect(birth['action']==first and dict(target['entries']).get('anim',str(first)) in (str(first),'-1'),
           target,'nativeRoundEntry','neutral birth binding must match actual zero/least native AIR')
    ops=inspect_local_ranges({'states':[s]}) or {'products':[]}
    ops={x['controller']:x for x in ops['products']};writes=[];animation_steps=[];life_steps=[];effect_steps=[]
    from .native_entry_animation import parse as parse_animation,layouts,literal_air
    raw_layout=None
    for order,c in enumerate(s['controllers'][:-1]):
        if c['type']=='explod':
            from .native_entry_effect import lower as lower_effect
            effect_steps.append(dict(beforeInstruction=len(writes)+len(animation_steps)+len(life_steps),**lower_effect(c,actions,link,owner_state=s['number'])));continue
        if c['type']=='lifeset':
            from .native_entry_life import parse as parse_life
            value=parse_life(c)
            expect(value is not None,c,'nativeRoundEntry','unproved LifeSet value, first-round/time guard or actor')
            life_steps.append(dict(beforeWrite=len(writes),beforeAnimation=len(animation_steps),value=value));continue
        if c['type']=='changeanim':
            step=parse_animation(c)
            expect(step is not None,c,'nativeRoundEntry','unproved own ChangeAnim guard, source owner or AIR value')
            expect(step['slot'] in domain['rootIntegerSlots'] and len(actions.get(step['animation'],()))==1,
                   c,'nativeRoundEntry','ChangeAnim requires an owned source integer and an actual unambiguous AIR')
            if raw_layout is None:raw_layout=layouts(air_text)
            expect(literal_air(raw_layout,step['animation'],actions[step['animation']][0]),c,'nativeRoundEntry',
                   'selected source AIR has unproved interpolation, blend, transform, geometry, number spelling or element')
            animation_steps.append(dict(beforeWrite=len(writes),**step)); continue
        if c['type']=='varset' and domain.get('rootIdentityPredicates') is True:
            from .native_entry_identity import lower as lower_identity
            writes.append(lower_identity(c,link,domain));continue
        op=ops.get(order)
        expect(op is not None and op['cardinality']>0,c,'nativeRoundEntry','unsupported or unproved startup controller/guard/range')
        floating=op['bank']!='int';allowed=domain.get('rootFloatSlots' if floating else 'rootIntegerSlots',[])
        expect(all(i in allowed for i in range(op['first'],op['last']+1)),c,'nativeRoundEntry','native range would write undeclared root cells')
        writes.append(dict(first=op['first'],last=op['last'],operand=op['operand'],floating=floating,
                           firstTeamRound=op['guard']!='unconditional'))
    expect(writes,s,'nativeRoundEntry','requires an independently owned entry range')
    result=dict(firstAnimation=first,target=selected,writes=writes)
    if opening:result['openingHost']=True
    if animation_steps:result['animationSteps']=animation_steps
    if life_steps:
        expect(len(life_steps)>=2 and life_steps[0]['value']=='zero' and life_steps[-1]['value']=='maximum' and
               len(writes)+len(animation_steps)+len(life_steps)<=32,s,'nativeRoundEntry','incomplete bounded LifeSet zero/restore pass')
        result['lifeSteps']=life_steps
    if effect_steps:
        expect(len(writes)+len(animation_steps)+len(life_steps)+len(effect_steps)<=32,s,'nativeRoundEntry','opening controller budget exceeded')
        result['effectSteps']=effect_steps
    expect(life_steps or not any('lifeEquals' in a or 'aliveEquals' in a for a in animation_steps),s,'nativeRoundEntry','opening Life/Alive has no admitted provider')
    return result

def initial_cells(entry):
    for op in (entry or {}).get('writes',()):
        for n in range(op['first'],op['last']+1):
            yield ('fvar' if op['floating'] else 'var')+'('+str(n)+')',op['operand']
