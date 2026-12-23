"""Literal, scoped own-root VarSet inside the independently admitted native birth."""
import re
from .expressions import Expr
from .source_objects import expect,cond
from .source_root_identity import predicate


def integer(raw,row,field):
    expect(isinstance(raw,str) and re.fullmatch(r'-?(0|[1-9][0-9]{0,9})',raw) is not None,
           row,field,'native entry identity VarSet needs a canonical literal integer')
    n=int(raw)
    expect(-2**31<=n<2**31,row,field,'native entry integer outside int32')
    return n


def lower(row,link,domain):
    expect(link.root_identity is not None,row,'rootIdentity','missing authored native entry identity provider')
    values=dict(row['entries'])
    leaves=[k for k,_ in row['entries'] if not re.fullmatch(r'trigger(?:all|[1-9][0-9]*)',k)]
    target=[k for k in leaves if re.fullmatch(r'var\((0|[1-9][0-9]?)\)',k)]
    if 'v' in values and 'value' in values and not target:
        slot=integer(values['v'],row,'v');operand=integer(values['value'],row,'value');keys={'v','value'}
    else:
        expect(len(target)==1,row,'variable','native identity write requires a single literal owned integer destination')
        slot=integer(target[0][4:-1],row,'variable');operand=integer(values[target[0]],row,'value');keys=set(target)
    expect(len(leaves)==len(set(leaves)) and set(leaves)<=keys|{'type','persistent','ignorehitpause'} and
           values.get('persistent','1')=='1' and values.get('ignorehitpause','0')=='0' and
           slot in domain['rootIntegerSlots'],row,'variable','unproved native identity destination, duplicate, pause or actor')
    node=link.node(f"native-entry-identity:{row['file']}:{row['line']}",'native-entry-identity-writer',row)
    link.edge('contains','state:5900',node,row,phase='native-5900/source-order')

    def store_slot(slot):
        key=f'root:var({slot})'
        if key not in link.nodes:link.node(key,'root-variable',row,slot=f'var({slot})',scope='seat/plan')
        return key

    def guard(e):
        identity=predicate(e,link,row,node,opening=True)
        if identity is not None:return identity
        if e.kind=='number':return Expr('number',str(integer(e.value,row,'trigger')))
        if e.kind=='unary' and e.value=='-' and len(e.args)==1 and e.args[0].kind=='number':
            return Expr('number',str(integer('-'+e.args[0].value,row,'trigger')))
        if e.kind=='symbol' and e.value in ('time','life','roundsexisted'):
            return Expr('symbol',{'time':'entrytime','life':'entrylife','roundsexisted':'roundsexisted'}[e.value])
        if e.kind=='call' and e.value=='var' and len(e.args)==1 and e.args[0].kind=='number':
            n=integer(e.args[0].value,row,'trigger')
            expect(n in domain['rootIntegerSlots'],row,'trigger','native entry identity reads an unowned integer')
            link.edge('reads-root-variable',node,store_slot(n),row,'trigger','native-5900/before-write')
            return Expr('rootvar','var',tuple(Expr('number',str(v)) for v in (n,-2**31,2**31-1)))
        if ((e.kind=='unary' and e.value=='!' and len(e.args)==1) or
             (e.kind=='group' and e.value in ('&&','||') and len(e.args)==2) or
             (e.kind=='binary' and e.value in ('=','!=','<','>','<=','>=','&&','||') and len(e.args)==2)):
            return Expr(e.kind,e.value,tuple(guard(x) for x in e.args))
        expect(False,row,'trigger','unsupported native entry identity condition '+e.kind+'/'+e.value)
    condition=guard(cond(row))
    expect(any(n.kind=='identityeq' for n in condition.walk()),row,'trigger',
           'native entry identity write requires an actual bounded identity predicate')
    link.identity_pair=True # matching runtime requires two actual native birth providers
    link.edge('writes-root-variable',node,store_slot(slot),row,'value','native-5900/source-order')
    return dict(first=slot,last=slot,operand=operand,floating=False,firstTeamRound=False,
                identityCondition=condition.document())
