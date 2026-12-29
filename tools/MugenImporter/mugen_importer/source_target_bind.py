"""Bounded, paired root-to-helper TargetBind proof for the unified compiler."""
import re

from .expressions import parse_expression
from .source_targets import integer


def fields(row):
    def num(text):
        return integer(parse_expression(text))
    positions=re.split(r'\s*,\s*', row['pos'].strip())
    if len(positions)!=2:raise ValueError('TargetBind requires exactly two literal position axes')
    x,y=positions
    out = {name: num(value) for name, value in (('id',row['id']),('index',row['index']),
        ('time',row['time']),('x',x),('y',y))}
    i,j,t,x,y=(int(out[k].value) for k in ('id','index','time','x','y'))
    if i<0 or not 0<=j<=127 or not 1<=t<=60 or not -256<=x<=256 or not -256<=y<=0:
        raise ValueError('TargetBind literal selector, duration or position is outside the admitted domain')
    return {k:v.document() for k,v in out.items()}


def prove_root_site(link, row, root_state):
    if not link or not link.target_bind_runtime or root_state<0:
        raise ValueError('TargetBind requires a paired root-to-helper binding domain')
    entries=row['entries']
    ordinary=[k for k,_ in entries if not k.startswith('trigger')]
    allowed={'type','id','index','time','pos','persistent','ignorehitpause'}
    if len(set(ordinary))!=len(ordinary) or set(ordinary)-allowed or not {'id','index','time','pos'}<=set(ordinary):
        raise ValueError('TargetBind requires explicit unique literal id/index/time/position')
    source=dict(entries)
    if source.get('ignorehitpause','0')!='0':
        raise ValueError('TargetBind cannot start in an ignorehitpause controller')
    result=fields(source)
    i,j=(int(result[k]['value']) for k in ('id','index'))
    tests=[(k,re.sub(r'\s+','',v.lower())) for k,v in entries if k.startswith('trigger')]
    if (('triggerall',f'numtarget({i})>{j}') not in tests or
        [v for k,v in tests if k=='trigger1']!=[f'(target({i},{j}),ishelper)=1'] or
        any(k not in ('triggerall','trigger1') for k,v in tests)):
        raise ValueError('TargetBind requires a live count and exact IsHelper guard for the same selector')
    return result


def prove_state_reads(condition, values):
    """StateNo describes an actual source helper, never a native root adapter.

    Read values only after ordered guard conditions are true. In-condition
    StateNo expressions need a distinct proof of short-circuit reachability.
    """
    def walk(n):
        yield n
        for x in n['args']:yield from walk(x)
    def terms(n):
        if n['kind'] in ('group','binary') and n['value']=='&&':
            for x in n['args']:yield from terms(x)
        else:yield n
    def state_reads(n):
        return [x for x in walk(n) if x['kind']=='targetread' and x['value']=='stateno']
    def guarded(i,j):
        if i<0 or not 0<=j<=127:return False
        count=False
        def is_number(n,v):return n['kind']=='number' and n['value']==str(v)
        for n in terms(condition):
            if n['kind']!='binary':continue
            lhs,rhs=n['args'];args=lhs['args']
            if n['value']=='>' and lhs['kind']=='numtarget' and is_number(args[0],i) and is_number(rhs,j):count=True
            if count and n['value']=='=' and lhs['kind']=='targetread' and lhs['value']=='ishelper' and is_number(args[0],i) and is_number(args[1],j) and is_number(rhs,1):
                return True
        return False
    if state_reads(condition) or any(not guarded(*(int(x['value']) for x in n['args']))
                                     for e in values.values() for n in state_reads(e)):
        raise ValueError('TargetBind StateNo requires preceding live count and exact IsHelper guard on the same selector, and a value read')
