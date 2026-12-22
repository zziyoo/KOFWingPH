"""Pure native entry predicates and the existing creator-owned Explod lowerer."""
import re
from .expressions import Expr
from .source_objects import cond,expect
from .source_explods import query,lower as effect_values

def lower(c,actions,link,*,owner_state):
    expect(dict(c['entries']).get('postype','p1').lower()=='left',c,'postype',
           'Only the independently validated left-screen opening effect projection is supported')
    predicate=cond(c)
    try:expr=query(predicate)
    except ValueError as error:
        # The shared selector normalizer reports unsupported NumExplod arguments with
        # ValueError. Preserve the source site and keep unrelated proof obligations running.
        from .source_objects import ObjectGap
        raise ObjectGap(c,'trigger','NumExplod requires one literal ID or an omitted wildcard') from error
    def check(n,depth=0):
        expect(depth<=16,c,'trigger','opening effect predicate depth exceeded')
        if n.kind=='number':
            expect(not n.args and re.fullmatch(r'-?[0-9]+',n.value) is not None and -2147483648<=int(n.value)<=2147483647,
                   c,'trigger','opening effect requires literal int32 operands')
            return Expr('number',str(int(n.value)))
        valid=(n.kind=='symbol' and n.value in ('time','roundno','roundsexisted') and not n.args or
               n.kind=='numexplod' and n.value=='' and len(n.args)==1 or
               n.kind=='unary' and n.value=='!' and len(n.args)==1 or
               n.kind=='group' and n.value in ('&&','||') and len(n.args)==2 or
               n.kind=='binary' and n.value in ('=','!=','<','>','<=','>=','&&','||') and len(n.args)==2)
        expect(valid,c,'trigger','unproved opening effect predicate or actor scope: '+n.kind+'/'+n.value)
        args=tuple(check(a,depth+1) for a in n.args)
        if n.kind=='numexplod':expect(args[0].kind=='number' and int(args[0].value)>=-1,c,'trigger','NumExplod requires a literal owned ID')
        return Expr(n.kind,n.value,args)
    lowered=check(expr)
    expect(sum(1 for _ in lowered.walk())<=64,c,'trigger','opening effect predicate budget exceeded')
    return dict(condition=lowered.document(),values=effect_values({**c,'state':owner_state},actions,link))
