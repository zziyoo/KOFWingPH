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
