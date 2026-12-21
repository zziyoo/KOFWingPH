"""Inert per-controller products of the existing winner integer compiler, not installed fighters.

Analyze original IR, independently of earlier rejected source states/globals. A proposed edge
is not proof of an incoming value set, active fighter code library, or executable victory.
No actor names, state numbers, source variable slots, timeout intervals or raw assets here.
"""
import re
from collections import Counter
from .expressions import parse_expression, ExpressionError
from .source_objects import ObjectGap
from .winner_integer_writes import lower_local


def _owner(s):return {'state':s['number'],'file':s['file'],'line':s['line']}
def _literal(v):
    if not isinstance(v,str) or not re.fullmatch(r'[+-]?[0-9]{1,10}',v):return None
    n=int(v);return n if -2147483648<=n<=2147483647 else None

def _operand(c,key):
    vs=[e.get('ast') for e in c['expressions'] if e['field']==key]
    return vs[0] if len(vs)==1 else None

def _slot(ast):
    if not ast or (ast['kind'],ast['value'])!=('call','var') or len(ast['args'])!=1:return None
    arg,=ast['args'];n=_literal(arg['value']) if arg['kind']=='number' else None
    return n if n is not None and 0<=n<60 else None

def _target(c):
    v=_operand(c,'value')
    if not v:return None
    if v['kind']=='number':
        k=_literal(v['value'])
        return (k,None) if k is not None else None
    if (v['kind'],v['value'])!=('binary','+') or len(v['args'])!=2:return None
    for a,b in (v['args'],v['args'][::-1]):
        n=_literal(a['value']) if a['kind']=='number' else None;i=_slot(b)
        if n is not None and i is not None:return n,i
    return None

def _number(ast):
    if not ast:return None
    if ast['kind']=='number':return _literal(ast['value'])
    if ast['kind']=='unary' and ast['value'] in ('+','-') and len(ast['args'])==1 and ast['args'][0]['kind']=='number':
        return _literal(ast['value']+ast['args'][0]['value'])
    return None

def _field_number(c,key,default=None):
    fields=[x for x in c['expressions'] if x['field']==key]
    return default if not fields else _number(fields[0]['ast']) if len(fields)==1 else None

def _ref(node):
    if node.kind in ('symbol','call') and node.value in ('parent','root','helper','enemy','enemynear','partner','playerid','target'):
        return node.value
    return 'unresolved-redirect'

def _assignments(entries,slot):
    def walk(n,chain):
        if n.kind=='redirect' and len(n.args)==2:
            left,right=n.args
            yield from walk(left,chain)
            yield from walk(right,(*chain,_ref(left)));return
        if n.kind=='assign':
            lhs=n.args[0];ctx=chain
            while lhs.kind=='redirect' and len(lhs.args)==2:
                ctx=(*ctx,_ref(lhs.args[0]));lhs=lhs.args[1]
            if lhs.kind=='call' and lhs.value=='var' and len(lhs.args)==1:
                arg=lhs.args[0];index=_number(arg.document())
                if index==slot or index is None:
                    who='/'.join(ctx) if ctx else 'executing-actor'
                    yield {'scope':who+'-expression-assignment','literal':_number(n.args[1].document()),
                           'indexProved':index is not None}
            elif lhs.kind!='call' or lhs.value not in ('fvar','sysvar','sysfvar'):
                yield {'scope':'unresolved-assignment','literal':None,'indexProved':False}
        for child in n.args:yield from walk(child,chain)
    for field,v in entries:
        if ':=' not in v:continue
        try:ast=parse_expression(v)
        except ExpressionError:
            yield {'field':field,'scope':'unparsed-assignment','literal':None,'indexProved':False};continue
        for hit in walk(ast,()):yield dict(hit,field=field)

def _writes(c,slot):
    # Keep every effect in one controller, including mutations inside triggers/operands.
    entries=c['entries'];values=dict(entries);kind=c['type'];out=list(_assignments(entries,slot))
    actor='redirected-actor' if 'redirectid' in values else 'executing-actor'
    if kind=='varrangeset':
        if 'value' not in values:return out  # fvalue changes the float bank, not this integer, but its expression can assign.
        first=_field_number(c,'first',0);last=_field_number(c,'last',59)
        if first is not None and (first<0 or slot<first) or last is not None and slot>last:return out
        out.append({'scope':actor+'-integer-range','literal':_field_number(c,'value'),'literalRangeOperands':[first,last],
                    'indexProved':first is not None and last is not None,'field':'value'});return out
    if kind not in ('parentvarset','parentvaradd','varset','varadd','varrandom'):return out
    parent=kind in ('parentvarset','parentvaradd')
    if parent:actor='parent-of-actor' if actor=='executing-actor' else 'parent-of-redirected-actor'
    inline=[key for key in values if re.fullmatch(r'var\(.+\)',key)]
    if inline and 'v' not in values and len(inline)==1:
        key,=inline
        try:index=_slot(parse_expression(key).document())
        except ExpressionError:index=None
        field=key
    elif 'v' in values:index=_field_number(c,'v');field='value'
    else:return out
    if index is not None and index!=slot:return out
    item={'scope':actor,'literal':_field_number(c,field) if kind in ('varset','parentvarset') else None,'indexProved':index is not None,
          'field':'range' if kind=='varrandom' else field}
    if kind=='varrandom' and 'range' in values:
        bounds=[_literal(x.strip()) for x in values['range'].split(',')]
        if len(bounds)==1:bounds=[0,*bounds]
        if len(bounds)==2 and all(x is not None for x in bounds) and bounds[0]<=bounds[1]:
            item['literalRangeOperands']=bounds
    out.append(item);return out

def _brief(c,ordinal):
    return {'controller':ordinal,'line':c['line'],'kind':c['type']}

def _possible_objects(states,link):
    from collections import defaultdict,deque
    outgoing=defaultdict(set);bodies=set(link.parsed_bodies) if link is not None else set()
    for s in states:
        for c in s['controllers']:
            if c['type']=='helper':
                n=_field_number(c,'stateno')
                if n is not None:bodies.add(n)
            if c['type'] in ('changestate','selfstate'):
                n=_field_number(c,'value')
                if n is not None:outgoing[s['number']].add(n)
    todo=deque(bodies)
    while todo:
        prev=todo.popleft()
        for nxt in outgoing[prev]-bodies:bodies.add(nxt);todo.append(nxt)
    return bodies

def diagnose(ir,link,policy=None):
    # Explicit NewKOF winner profiles already have their own source/assembly contracts.
    authored=link.winner if link is not None else None
    covered={(st["file"],st["line"]) for st,_,_ in authored.roots} if authored else set()
    states=ir['states'];freq=Counter(s['number'] for s in states)
    bodies=_possible_objects(states,link)
    products=[];refused=[];candidates=set()
    for s in states:
        if s['number']<0 or (s['file'],s['line']) in covered:continue
        for ordinal,c in enumerate(s['controllers']):
            if c['type']!='varset' or not any(k.startswith('trigger') and re.search(r'\bwintime\b',v,re.I) for k,v in c['entries']):continue
            site={'owner':_owner(s),'controllerLine':c['line'],'controller':ordinal}
            candidates.add(s['number'])
            if freq[s['number']]!=1 or s['number'] in bodies:
                refused.append({**site,'reason':'ambiguous-source-state' if freq[s['number']]!=1 else 'declared-object-state'});continue
            try:op=lower_local(c,ordinal)
            except ObjectGap as gap:
                refused.append({**site,'field':gap.field,'reason':str(gap)});continue
            if op['last']>3600:
                refused.append({**site,'reason':'outside-current-typed-clock-budget'});continue
            products.append({**site,'operation':'TimeOverWinnerRootStateTimeVarSet','program':op,'active':False,
                'unresolved':['source-state-entry','actual-root-and-timeout-host','state-clock-duration','slot-bank-and-all-writers','whole-state-side-effects']})
    if not products and not refused:return None
    # Keep source-level closure distinct from actor-resource resolution and assembly.
    # No machine-consumable fighter/sidecar or verified state IDs are produced here.
    # Only inspect predecessors relevant to these local source states. A base+var expression
    # has unbounded alternatives until all incoming/redirected writes are independently proved.
    routes=[];writer_cache={}
    def sites(s,i,k,slot):
        key=(s['file'],s['line'],i,slot)
        if key not in writer_cache:writer_cache[key]=_writes(k,slot)
        return writer_cache[key]
    for s in states:
        if s['number']<0 or s['number'] in bodies or freq[s['number']]!=1:continue
        for j,c in enumerate(s['controllers']):
            if c['type']!='changestate':continue
            dest=_target(c)
            if dest is None:continue
            base,slot=dest
            earlier=[]
            if slot is None:targets=[base];ranges=[]
            else:
                for i,k in enumerate(s['controllers'][:j]):
                    earlier.extend({**_brief(k,i),**w} for w in sites(s,i,k,slot))
                local=[w for w in earlier if w['indexProved'] and w['scope'] in ('executing-actor','executing-actor-expression-assignment','executing-actor-integer-range')]
                targets=sorted({base+w['literal'] for w in local if w['literal'] is not None and 0<=base+w['literal']<=2147483647})
                # Keep source range evidence distinct from observed literal assignments. Do not
                # materialize a potentially huge RNG interval or claim an incoming value set.
                ranges=sorted({n for w in local if w['kind']=='varrandom' and 'literalRangeOperands' in w for n in candidates
                               if w['literalRangeOperands'][0]<=n-base<=w['literalRangeOperands'][1]})
            related=candidates.intersection((*targets,*ranges))
            if not related and slot is None:continue
            others=[]
            if slot is not None:
                for q in states:
                    for i,k in enumerate(q['controllers']):
                        if q is s and i<j:continue
                        for evidence in sites(q,i,k,slot):
                            others.append({'owner':_owner(q),**_brief(k,i),**evidence,
                                'actorRole':'declared-object' if q['number'] in bodies else 'global-library' if q['number']<0 else 'source-state'})
            routes.append({'owner':_owner(s),**_brief(c,j),'base':base,'slot':slot,'observedTargets':targets,
                'candidateTargetsFromRanges':ranges,'sourceRelation':'known-literal-or-range-candidate' if related else 'unresolved-affine-target',
                'exhaustive':False,'observedEarlierWrites':earlier,
                'throughSite':[_brief(k,i) for i,k in enumerate(s['controllers'][:j+1])],
                'otherPotentialWriters':others,
                'edges':[{'state':n,'selectedDefinitionCount':freq[n],'closed':False} for n in sorted(set(targets)|set(ranges))],
                'unresolved':(['incoming-slot-value','short-circuit-input-and-random-order','redirects-and-other-writers'] if slot is not None else [])+
                    ['actual-entry-and-owner','prior-controller-side-effects','transition-eligibility']})
            if slot is not None and policy is not None:
                from .native_winner_prefix import prove
                analyzed=prove(s,j,slot,base,earlier,link,policy)
                if analyzed is not None:
                    route=routes[-1];route['orderedCommandRandomProgram']=analyzed
                    if analyzed['status']=='proved-local-only':
                        route['unresolved']=['live-command-results-and-current-shared-rng' if k=='short-circuit-input-and-random-order' else k for k in route['unresolved']]
    return {'schemaVersion':1,'scope':'non-installable-local-controller-products','products':products,'rejected':refused,
        'predecessors':routes,'counts':{'locallyGeneratedControllers':len(products),'distinctSourceStatesWithLocalControllers':len({p['owner']['state'] for p in products}),
            'wholeStatesGeneratedByFragments':0,'dependencyClosedNativeControllers':0,'linkedNativeControllers':0,'coreVerifiedNativeControllers':0,'windowsVerifiedNativeControllers':0}}
