"""Bounded source projection for a physical-input Helper latch, not a battle object.

Only a root disjunction whose direct branch is identical to the provider's set
predicate can produce this proof artifact. A trace supplies the independently
observed owner-relative facings, existence and step permission. Missing facts
must not be replaced by the root's facing, its hitstop flag, or synthetic data.
"""
from collections import defaultdict
import re
from .expressions import parse_expression, ExpressionError

def clauses(node,op):
    if node.kind=='binary' and node.value==op:
        return clauses(node.args[0],op)+clauses(node.args[1],op)
    return [node]

def input_pattern(node,commands):
    result={}
    for term in clauses(node,'&&'):
        if term.kind!='binary' or term.value not in ('=','!='):return
        k,v=term.args
        if (k.kind,k.value,v.kind)!=('symbol','command','string'):return
        defs=commands[v.value]
        if len(defs)!=1:return
        source=defs[0].get('command','').strip()
        if term.value=='=' and re.fullmatch('[xyzabc]',source):
            if defs[0].get('time','')!='1' or defs[0].get('buffer.time','1')!='1':return
            key='button'
        elif re.fullmatch(r'/\$[BFUD]',source):
            key='requiredHeld' if term.value=='=' else 'forbiddenHeld';source=source[-1]
        else:return
        if key in result:return
        result[key]=source
    if set(result)=={'button','requiredHeld','forbiddenHeld'} and result['requiredHeld']!=result['forbiddenHeld']:
        return result

def project(ir,a):
    commands=defaultdict(list); raws={}
    for c in ir['commands']:
        f=dict(c['entries']);commands[f.get('name','').strip('"')].append(f)
    if any(row['title']=='remap' and any(k!=v for k,v in row['entries']) or
           row['title']=='defaults' and dict(row['entries']).get('command.buffer.time','1')!='1'
           for row in ir['otherSections']):return []
    for state in ir['states']:
        for c in state['controllers']:
            raws[c['file'],c['line']]=c
    objects={o['id']:o for o in a['objects']};result=[]
    for r in a['reads']:
        if (r['bank']!='var' or r['state']!=-1 or r['target'] is None or
            r['type']!='changestate' or not r['field'].startswith('trigger')):continue
        obj=objects[r['helperId']]
        if set(obj['issues'])-{'dynamic-creator-id'} or len(obj['creators'])!=1 or len(obj['bodies'])!=1:continue
        creator=obj['creators'][0]
        if creator['fields'].get('keyctrl')!='1':continue
        body=obj['bodies'][0]
        if any(c['type'] in ('varrangeset','varrandom') for c in body['lifecycle']):continue
        writers=[w for w in body['writes'] if (w['bank'],w['slot'])==(r['bank'],r['slot'])]
        if [w['type'] for w in writers]!=['varset','varadd']:continue
        wr,dec=writers
        if any(w['modifiers'] or [k for k,_ in w['conditions']]!=['trigger1'] for w in writers):continue
        val,delta=wr['value'],dec['value']
        if not re.fullmatch(r'[1-9]\d{0,8}',val or '') or not re.fullmatch(r'-[1-9]\d{0,8}',delta or ''):continue
        # Source subtraction is not clamped: a decrement larger than one can
        # cross zero without clamping. Keep the exact (possibly negative) raw value.
        try:
            dec_pred=parse_expression(dec['conditions'][0][1])
            if dec_pred!=parse_expression(f"var({r['slot']})>0"):continue
            cond=parse_expression(wr['conditions'][0][1])
            pattern=input_pattern(cond,commands)
            if not pattern:continue
            vv=[v for k,v in raws[r['file'],r['line']]['entries'] if k==r['field']]
            read=parse_expression(f"helper({r['helperId']}),var({r['slot']})>0")
            if not any((parts:=clauses(parse_expression(v),'||')) and len(parts)==2 and
                       parts[0]==cond and parts[1]==read for v in vv):continue
        except (ValueError,ExpressionError):continue
        result.append(dict(helperId=r['helperId'],slot=r['slot'],target=r['target'],setValue=int(val),decay=-int(delta),**pattern,
                           reader=[r['file'],r['line']],creator=[creator['file'],creator['line']],
                           writes=[[w['file'],w['line']] for w in writers],
                           status='isolated-input-slot-projection',eligibilityUnproven=list(obj['issues']),runtimeVerified=False))
    return result

def observe(prog, samples):
    """Observe one object's slot, with root-before-helper phase and caller-supplied physical edges.

    'readerInput' is just the input alternative, NOT the enclosing CMD decision or
    a consumed move. A caller observing the engine's independent root input clock
    may supply its measured rootDirect, e.g. when buttons/directions span hitstop.
    """
    slot=0;out=[]
    for tick,s in enumerate(samples):
        if (type(s['active']) is not bool or type(s['advances']) is not bool or
            type(s['rootFacing']) is not int or s['rootFacing'] not in (-1,1) or
            type(s['helperFacing']) is not int or s['helperFacing'] not in (-1,1) or
            any(type(s[k]) is not int or s[k] not in (-1,0,1) for k in ('worldX','worldY'))):
            raise ValueError('explicit existence, clock eligibility, signed facings and physical axes required')
        def direct(facing):
            axes={'F':s['worldX']*facing>0,'B':s['worldX']*facing<0,'U':s['worldY']<0,'D':s['worldY']>0}
            return s['edge']==prog['button'] and axes[prog['requiredHeld']] and not axes[prog['forbiddenHeld']]
        if not s['active']:slot=0
        before=slot
        root=s.get('rootDirect',direct(s['rootFacing']))
        if type(root) is not bool:raise ValueError('rootDirect must be an observed boolean')
        if s['active'] and s['advances']:
            if direct(s['helperFacing']):slot=prog['setValue']
            if slot>0:slot-=prog['decay']
        out.append(dict(tick=tick,readerInput=root or before>0,before=before,after=slot))
    return out


_NATIVE_BUTTONS={'LightPunch':'A','LightKick':'B','HeavyPunch':'C','HeavyKick':'D'}


def latch_edge(controller, predicate, commands, policy):
    from .expressions import Expr
    from .source_objects import clauses, command_ref, expect, ObjectGap

    button=None
    held=[]
    for term in clauses(predicate,'&&'):
        name=command_ref(term)
        expect(name is not None and len(commands[name])==1,controller,'trigger','object latch input is not a unique physical CMD')
        raw=dict(commands[name][0]['entries'])
        shape=raw.get('command','')
        if shape=='/$F':
            held.append('holdfwd')
        elif policy['buttons'].get(shape) in _NATIVE_BUTTONS and raw.get('time')=='1' and raw.get('buffer.time','1')=='1':
            expect(button is None,controller,'trigger','each object latch setter requires one physical edge')
            button=shape
        else:
            raise ObjectGap(controller,'trigger','unsupported physical latch command shape')
    expect(button is not None and held==['holdfwd'],controller,'trigger','object latch requires an exact edge and held forward')
    return button, Expr('group','&&',(Expr('command','press'+_NATIVE_BUTTONS[policy['buttons'][button]]),Expr('command','holdfwd')))


def input_profile(bindings, policy, face, *, explicit=False):
    rows=[{'button':_NATIVE_BUTTONS[policy['buttons'][button]],'slot':slot} for slot,button in sorted(bindings.items())]
    return {**({'channels':rows} if explicit else rows[0]),'faceOpponent':face,'sampleDuring':0,'advanceDuring':0}


def latch_decay(controller, condition, slot, raw, commands, policy):
    from .combat_profile import constant
    from .expressions import Expr, evaluate
    from .source_objects import clauses, command_ref, expect, ObjectGap

    def held(node):
        if node.kind in ('group','binary') and node.value in ('&&','||'):
            return Expr(node.kind,node.value,tuple(held(child) for child in node.args))
        name=command_ref(node)
        expect(name is not None and len(commands[name])==1,controller,'trigger','unproved object latch decay condition')
        fields=dict(commands[name][0]['entries'])
        shape=fields.get('command','')
        expect(fields.get('time')=='1' and fields.get('buffer.time','1')=='1' and shape.startswith('/$'),
               controller,'trigger','latch decay requires unbuffered physical hold')
        if shape=='/$F':return Expr('command','holdfwd')
        button=_NATIVE_BUTTONS.get(policy['buttons'].get(shape[2:]))
        expect(button is not None,controller,'trigger','unmapped physical hold in latch decay')
        return Expr('command','hold'+button)

    positive=parse_expression(slot+'>0')
    terms=clauses(condition,'&&')
    expect(terms.count(positive)==1,controller,'variable','latch decay requires its own positive slot guard')
    guarded=positive
    for term in terms:
        if term!=positive:guarded=Expr('group','&&',(guarded,held(term)))
    try:
        value=parse_expression(raw)
        if value.kind=='call' and value.value in ('ifelse','cond') and len(value.args)==3:
            delta=[evaluate(branch,{}) for branch in value.args[1:]]
            result=Expr('call',value.value,(held(value.args[0]),*(constant(step) for step in delta)))
        else:
            delta=[evaluate(value,{})]
            result=constant(delta[0])
        expect(all(type(step) is int and -3600<=step<0 for step in delta),controller,'value','latch decrement requires finite negative integer branches')
        return guarded,result,min(delta)
    except ObjectGap:
        raise
    except ValueError as error:
        raise ObjectGap(controller,'value',str(error)) from error
