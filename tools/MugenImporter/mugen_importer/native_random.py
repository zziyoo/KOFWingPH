"""Literal native VarRandom operands; dynamic indices/ranges remain explicit gaps."""
import re
from .expressions import Expr


def literal_var_random(row):
    def integer(raw,field):
        if not isinstance(raw,str) or not re.fullmatch(r'-?[0-9]+',raw.strip()):
            raise ValueError('VarRandom '+field+' requires a proved literal integer')
        n=int(raw)
        if not -2147483648<=n<=2147483647:raise ValueError('VarRandom '+field+' is outside int32')
        return n
    if 'redirectid' in row or 'fv' in row or any(re.fullmatch(r'f?var\(.*\)',k) for k in row):
        raise ValueError('VarRandom requires an own integer slot; redirected writes are not proved')
    index=integer(row.get('v'),'v')
    if not 0<=index<60:raise ValueError('VarRandom v is outside the native integer bank')
    parts=row['range'].split(',') if 'range' in row else ['0','1000']
    if len(parts)==1:parts=['0',parts[0]]
    if len(parts)!=2:raise ValueError('VarRandom range requires one or two literal integers')
    ends=tuple(integer(part,'range') for part in parts)
    return f'var({index})',Expr('randomrange','',tuple(Expr('number',str(n)) for n in ends)),tuple(sorted(ends))


def opening_var_random(controller):
    """Exact initial-root Time=0 domain; shared by range discovery and lowering."""
    from .expressions import trigger_expression,parse_expression
    fields=[k for k,_ in controller['entries'] if not k.startswith('trigger')]
    row=dict(controller['entries'])
    common={'type','persistent','ignorehitpause'}
    if (controller['type']!='varrandom' or len(fields)!=len(set(fields)) or
        set(fields)-common not in ({'v'},{'v','range'}) or row.get('persistent','1')!='1' or
        row.get('ignorehitpause','0')!='0' or trigger_expression(controller['entries'])!=parse_expression('time=0')):
        raise ValueError('native opening random requires literal own integer operands and the exact entry Time=0 guard')
    return literal_var_random(row)
