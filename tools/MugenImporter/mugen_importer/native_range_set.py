"""Proved own-bank literal range writes. Defaults are native for BOTH banks."""
from dataclasses import dataclass
import re

@dataclass(frozen=True)
class NativeRangeSet:
    field:str
    first:int
    last:int
    value:int

    @property
    def slots(self):
        family='var' if self.field=='value' else 'fvar'
        return tuple(f'{family}({n})' for n in range(self.first,self.last+1)) if self.first>=0 else ()

    def document(self):
        return {key:{'kind':'number','value':str(n),'args':[]} for key,n in
                [('first',self.first),('last',self.last),(self.field,self.value)]}

def literal_range_set(row):
    def n(raw,field):
        if not isinstance(raw,str) or not re.fullmatch(r'-?[0-9]+',raw.strip()):
            raise ValueError('VarRangeSet '+field+' requires a proved literal integer')
        v=int(raw)
        if not -2147483648<=v<=2147483647:raise ValueError('VarRangeSet literal outside int32')
        return v
    if ('value' in row)==('fvalue' in row) or 'redirectid' in row:
        raise ValueError('VarRangeSet requires exactly one own integer or float bank')
    field='value' if 'value' in row else 'fvalue'
    first=n(row.get('first','0'),'first');last=n(row.get('last','59'),'last');value=n(row[field],field)
    # Outside-bank NO-OP can be proved from literals; a nonempty out-of-domain
    # write must not be clipped, or silently interpreted as a full sparse clear.
    if 0<=first<=last and last>=60:raise ValueError('VarRangeSet active range exceeds the proved 60-slot source actor bank')
    if field=='fvalue' and abs(value)>16777216:raise ValueError('VarRangeSet requires exact binary32 integral fvalue')
    return NativeRangeSet(field,first,last,value)

def inspect_local_ranges(ir):
    """Controller evidence independent of a failed sibling/entry; never upgrades a source state or installable output."""
    from .combat import fields
    from .state200 import Section
    from .expressions import Expr
    first_round=Expr('binary','=',(Expr('symbol','roundsexisted'),Expr('number','0'))).document()
    always=Expr('number','1').document()
    products=[];blocked=[]
    for state in ir['states']:
        for ordinal,c in enumerate(state['controllers']):
            if c['type']!='varrangeset':continue
            origin={'state':state['number'],'stateLine':state['line'],'file':c['file'],'line':c['line'],'controller':ordinal}
            try:
                row=fields(Section(c['title'],c['line'],c['entries']))
                op=literal_range_set(row)
                if any(k not in ('type','first','last',op.field,'persistent','ignorehitpause') and not k.startswith('trigger') for k in row):
                    raise ValueError('unproved controller field')
                if row.get('persistent','1')!='1' or row.get('ignorehitpause','0')!='0':raise ValueError('unproved local initialization cadence')
                predicate=c['condition']
                if predicate not in (first_round,always):raise ValueError('unproved isolated initialization guard')
                products.append({**origin,'kind':'varrangeset','guard':'teamSideRoundsExisted=0' if predicate==first_round else 'unconditional',
                    'bank':'int' if op.field=='value' else 'exact-integral-float','first':op.first,'last':op.last,
                    'defaultFirst':'first' not in row,'defaultLast':'last' not in row,'cardinality':len(op.slots),
                    'operand':op.value,'cadence':'every eligible source-state tick','ownership':'executing actor',
                    'entryVerified':False,'runtimeVerified':False})
            except (KeyError,ValueError) as error:blocked.append({**origin,'reason':str(error)})
    return {'scope':'local controller products only; source entry, actor bank and whole state not asserted',
            'products':products,'rejected':blocked} if products or blocked else None
