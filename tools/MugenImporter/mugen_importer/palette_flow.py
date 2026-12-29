"""Conservative presentation diagnostics; these facts never authorize an import."""
from collections import defaultdict
import re

from .combat_profile import ast_document
from .expressions import evaluate, parse_expression

WRITERS={
    'palfx':('local-effect','controller-owner'),
    'allpalfx':('global-effect','scene'),
    'bgpalfx':('background-effect','background'),
    'remappal':('palette-remap','current-palette-store'),
    'remapsprite':('sprite-remap','controller-owner'),
    'modifyplayer':('unknown-player-mutation','unknown'),
}
READ_PATTERN=re.compile(
    r'(?<![\w.])(?:(palfxvar2?|drawpal|palno|palvar|helpername)(?![\w.])|(helpervar\s*\(\s*ownpal\s*\)))',
    re.ASCII|re.I)
STRING_LITERAL=re.compile(r'"(?:[^"\\]|\\.)*"')
DIAGNOSTIC_LIMIT=128


class PaletteFlow:
    def __init__(self, ir, source_site):
        self.site=source_site
        self.rows=defaultdict(list)
        self.forward=defaultdict(set)
        self.backward=defaultdict(set)
        self.writers=[]
        self.readers=[]
        self.reach_cache={}
        for state in ir['states']:
            self.rows[state['number']].append(state)
        for state in ir['states']:
            n=state['number']
            for index,ctrl in enumerate(state['controllers']):
                kind=ctrl['type']
                fields=dict(ctrl['entries'])
                if kind in ('changestate','selfstate') and len(self.rows[n])==1 and 'redirectid' not in fields:
                    for target in ctrl['stateDependencies']:
                        if len(self.rows.get(target,()))==1:
                            self.forward[n].add(target)
                            self.backward[target].add(n)
                if kind in WRITERS:
                    operation,target=WRITERS[kind]
                    if 'redirectid' in fields:
                        target='redirected-or-unresolved'
                    self.writers.append((state,index,ctrl,'type',operation,target))
                for field,value in ctrl['entries']:
                    # Quoted strings are values, not a live read of a palette/name trigger.
                    expr=STRING_LITERAL.sub('',value)
                    hits=set()
                    for m in READ_PATTERN.finditer(expr):
                        operation=re.sub(r'\s+','',(m[1] or m[2]).lower())
                        bank=re.match(r'\s*\(\s*(all|bg)\.',expr[m.end():],re.ASCII|re.I) if operation=='palfxvar' else None
                        hits.add((operation,{'all':'scene','bg':'background'}[bank[1].lower()] if bank else ''))
                    if hits:
                        try:
                            tree=parse_expression(value)
                            target='redirected-or-unresolved' if any(e.kind=='redirect' for e in tree.walk()) else 'controller-owner'
                        except (KeyError,ValueError):
                            target='unresolved-expression-scope'
                        for operation,external in sorted(hits):
                            scope=external or ('owner-character-bank' if operation=='palno' and target=='controller-owner' else target)
                            self.readers.append((state,index,ctrl,field,operation,scope))

    def reachable(self, n, reverse=False):
        key=n,reverse
        if key not in self.reach_cache:
            graph=self.backward if reverse else self.forward
            reached={n}
            work=[n]
            while work:
                for adjacent in graph.get(work.pop(),()):
                    if adjacent not in reached:
                        reached.add(adjacent)
                        work.append(adjacent)
            self.reach_cache[key]=reached
        return self.reach_cache[key]

    def describe(self, owner, creator, index, target):
        raw=dict(creator['entries'])
        mode={'1':'independent','0':'shared'}.get(raw.get('ownpal'),'unproved')
        body=self.reachable(target)
        before=self.reachable(owner['number'],reverse=True)
        after=self.reachable(owner['number'])

        def row(data):
            state,ordinal,ctrl,field,operation,context=data
            number=state['number']
            if state is owner:
                relation='owner-before-site' if ordinal<index else 'owner-after-site' if ordinal>index else 'at-creation-site'
            elif number<0:
                relation='negative-state'
            elif number in body:
                relation='object-literal-corpus'
            elif number in before and number in after:
                relation='owner-literal-cycle'
            elif number in before:
                relation='owner-literal-predecessor'
            elif number in after:
                relation='owner-literal-successor'
            else:
                relation='other-state'
            return {'state':number,'site':self.site(ctrl,field),'operation':operation,'target':context,
                    'relation':relation,'guardStatus':guard_status(ctrl)}
        return {
            'status':'diagnostic-only',
            'birth':{'ownpal':mode,'parentRemap':{'independent':'copied-at-site','shared':'aliased'}.get(mode,'unproved'),
                     'parentTransientEffect':{'independent':'not-copied','shared':'aliased'}.get(mode,'unproved'),
                     'sceneGlobalEffect':'still-visible'},
            'retainedObligations':['parent presentation','same-tick order and eligibility',
                                  'trigger values and renderer','cross-round and external source evolution'],
            'writerSiteCount':len(self.writers),'readerSiteCount':len(self.readers),
            'writers':[row(w) for w in self.writers[:DIAGNOSTIC_LIMIT]],
            'readers':[row(r) for r in self.readers[:DIAGNOSTIC_LIMIT]],
            'truncated':max(len(self.writers),len(self.readers))>DIAGNOSTIC_LIMIT,
            'analysisBoundary':'source ordering and literal references only; no live, dynamic or external reachability claim',
        }


def guard_status(ctrl):
    raw=ctrl.get('condition')
    if raw is None:
        return 'unparsed'
    try:
        expr=ast_document(raw)
        if all(node.kind in ('number','binary','group','unary') for node in expr.walk()):
            return 'literal-true' if evaluate(expr,{}) else 'literal-false'
    except (KeyError,ValueError,OverflowError,ZeroDivisionError):
        pass
    return 'runtime-condition'
