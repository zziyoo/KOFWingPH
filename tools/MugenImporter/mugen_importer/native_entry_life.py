"""The own fresh-root LifeSet pair, guarded by both first-side-round and Time=0."""
from .expressions import Expr,trigger_expression

def parse(c):
    entries=c['entries'];row=dict(entries)
    if c['type']!='lifeset' or len([v for k,v in entries if k=='value'])!=1 or any(
        k not in ('type','trigger1','value') or not v.isascii() for k,v in entries):return None
    if row.get('value','').lower() not in ('0','lifemax'):return None
    if len(entries)!=4 or sum(k=='type' for k,_ in entries)!=1:return None
    try:expr=trigger_expression(entries)
    except ValueError:return None
    expected=[Expr('binary','=',(Expr('symbol',s),Expr('number','0'))) for s in ('roundsexisted','time')]
    if expr.kind!='group' or expr.value!='&&' or set(expr.args)!=set(expected):return None
    return 'zero' if row['value']=='0' else 'maximum'
