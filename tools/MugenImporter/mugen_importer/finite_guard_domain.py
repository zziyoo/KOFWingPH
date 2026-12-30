"""Conservative finite integer animation reference analysis.

This is a source-only possible-value set, not a native expression evaluator.
Every trigger OR branch must have its own bounded domain. Unknown predicates
are not assumed true, and no current player variables are invented. Exact
SelfAnimExist guards are retained as conditional receiver-AIR requirements,
not used to waive missing art or enable execution.
"""
from dataclasses import dataclass
from itertools import product
import json
import re

from .expressions import ExpressionError,parse_expression

MAX_DOMAIN=64
MAX_CLAUSES=64
INT_MIN,INT_MAX=-(2**31),2**31-1

@dataclass(frozen=True)
class AnimationCandidates:
    values:tuple[int,...]
    presence_required:tuple[int,...]

def key(e):
    return json.dumps(e,sort_keys=True,separators=(',',':'))

def checked(values):
    values=set(values)
    if len(values)>MAX_DOMAIN or not all(INT_MIN<=n<=INT_MAX for n in values):
        raise ValueError("unbounded integer set")
    return values

def literal(e):
    kind,v,a=e['kind'],e['value'],e['args']
    if kind=='number' and re.fullmatch(r'\d{1,10}',v):
        return next(iter(checked([int(v)])))
    if kind=='unary' and v in ('-','+') and len(a)==1 and a[0]['kind']=='number' and re.fullmatch(r'\d{1,10}',a[0]['value']):
        return next(iter(checked([int(v+a[0]['value'])])))
    raise ValueError("nonliteral")

def integer_reference(e):
    kind,v,a=e['kind'],e['value'],e['args']
    if kind=='symbol' and v=='anim':return True
    if kind=='call' and v=='gethitvar' and len(a)==1 and a[0]['kind']=='symbol' and a[0]['value'] in ('animtype','airtype','groundtype'):
        return True
    # Mutable variable-bank reads need a separate side-effect/order proof.
    return False

def clauses(node,depth=0):
    """Bounded DNF; unrelated predicates stay as leaves, never discarded
    from a disjunction in order to narrow another branch."""
    if depth>32:raise ValueError("condition depth")
    if node is None:return [[]]
    if node['kind'] in ('group','binary') and node['value'] in ('&&','||'):
        parts=[clauses(a,depth+1) for a in node['args']]
        if not parts:raise ValueError("empty trigger group")
        if node['value']=='||':
            out=[branch for part in parts for branch in part]
        else:
            out=[[]]
            for part in parts:
                if len(out)*len(part)>MAX_CLAUSES:raise ValueError("condition expansion")
                out=[a+b for a in out for b in part]
        if len(out)>MAX_CLAUSES:raise ValueError("condition expansion")
        return out
    return [[node]]

def constraint(e):
    a=e['args']
    try:
        if e['kind']=='binary' and e['value']=='=' and len(a)==2:
            if integer_reference(a[0]):return key(a[0]),{literal(a[1])}
            if integer_reference(a[1]):return key(a[1]),{literal(a[0])}
        if e['kind']=='interval' and e['value'] in ('=[]','=[)','=(]','=()') and len(a)==3 and integer_reference(a[0]):
            x,y=literal(a[1]),literal(a[2])
            if e['value'][1]=='(':x+=1
            if e['value'][2]==')':y-=1
            if y-x+1>MAX_DOMAIN:return None
            return key(a[0]),checked(range(x,y+1))
    except ValueError:return None
    return None

def values(e,domains,depth=0):
    if depth>32:raise ValueError("expression depth")
    try:return {literal(e)}
    except ValueError:pass
    k,v,a=e['kind'],e['value'],e['args']
    if integer_reference(e):
        if key(e) not in domains:raise ValueError("unbounded reference")
        return domains[key(e)]
    if k=='call' and v=='ifelse' and len(a)==3:
        return checked(values(a[1],domains,depth+1)|values(a[2],domains,depth+1))
    # Native comparisons return a boolean for ordinary evaluated values.
    # This is an upper bound, not an assertion that either branch executes.
    if k=='interval' or k=='binary' and v in ('=','!=','<','>','<=','>=','&&','||'):
        return {0,1}
    if k=='unary' and v=='!':return {0,1}
    if k=='unary' and v in ('+','-') and len(a)==1:
        return checked(x if v=='+' else -x for x in values(a[0],domains,depth+1))
    if k=='binary' and v in ('+','-','%') and len(a)==2:
        l=values(a[0],domains,depth+1);r=values(a[1],domains,depth+1)
        if len(l)*len(r)>MAX_DOMAIN**2:raise ValueError("expression expansion")
        if v=='%':
            if any(x<0 for x in l) or any(y<=0 for y in r):raise ValueError("unproved signed remainder")
            return checked(x%y for x,y in product(l,r))
        return checked((x+y if v=='+' else x-y) for x,y in product(l,r))
    raise ValueError("unbounded expression")

def animation_candidates(source,condition=None):
    if not isinstance(source,str) or len(source)>4096:return None
    try:
        expression=parse_expression(source).document()
        all_values=set();unconditional=set()
        for branch in clauses(condition):
            domains={};guards=set()
            for leaf in branch:
                c=constraint(leaf)
                if c:
                    name,possible=c
                    domains[name]=domains[name]&possible if name in domains else possible
                if leaf['kind']=='call' and leaf['value']=='selfanimexist' and len(leaf['args'])==1:
                    guards.add(key(leaf['args'][0]))
            if any(not d for d in domains.values()):continue
            found=values(expression,domains)
            all_values=checked(all_values|found)
            if key(expression) not in guards:unconditional.update(found)
        return AnimationCandidates(tuple(sorted(all_values)),tuple(sorted(all_values-unconditional)))
    except (ValueError,ExpressionError,RecursionError,KeyError):
        return None
