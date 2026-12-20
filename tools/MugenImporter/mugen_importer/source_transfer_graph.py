"""Inventory qualified TargetState dependencies; NOT a playable plan or an execution proof.

A borrowed ChangeState continues under the current issuer library. A SelfState
without readplayerid returns to the *receiver* library, not a same-numbered
definition in the issuer archive. Pair resolution is deliberately a later gate.
"""
from collections import defaultdict, deque
import re


def _literal(entries):
    rows=[v.strip() for k,v in entries if k=='value']
    if len(rows)!=1 or not re.fullmatch(r'[+-]?[0-9]{1,10}',rows[0]):return None
    value=int(rows[0])
    return value if 0<=value<=2147483647 else None


def inventory(ir):
    states=defaultdict(list)
    for s in ir['states']:states[s['number']].append(s)
    graphs={}
    def origin(s):return dict(file=s['file'],line=s['line'])
    def walk(entry):
        issuer=[];returns=set();edges=[];issues=[];todo=deque([entry]);seen=set()
        while todo:
            state=todo.popleft()
            if state in seen:continue
            if len(seen)>=128:
                issues.append(dict(kind='stateBudget',state=state));break
            seen.add(state)
            defs=states.get(state,())
            if len(defs)!=1:
                issues.append(dict(state=state,kind='missingIssuerState' if not defs else 'ambiguousIssuerState',
                                   definitions=[origin(d) for d in defs]))
                continue
            body,=defs;issuer.append(dict(state=state,**origin(body)))
            for c in body['controllers']:
                kind=c['type']
                if kind in ('null','varset','varadd'):continue # reference inventory only; expressions not lowered here
                if kind not in ('changestate','selfstate'):
                    issues.append(dict(kind='unsupportedController',state=state,controller=kind,**origin(c)));continue
                bad=sorted({k for k,v in c['entries'] if k not in ('type','value','persistent','ignorehitpause')
                            and not re.fullmatch(r'trigger(?:all|[1-9][0-9]*)',k)})
                if bad:
                    issues.append(dict(kind='unprovedParameter',state=state,fields=bad,**origin(c)));continue
                dest=_literal(c['entries'])
                if dest is None:
                    issues.append(dict(kind='dynamicState',state=state,**origin(c)));continue
                selfstate=kind=='selfstate'
                edges.append(dict(source=state,state=dest,kind='selfState' if selfstate else 'changeState',
                                  library='receiver' if selfstate else 'issuer',**origin(c)))
                if selfstate:returns.add(dest)
                else:todo.append(dest)
        return dict(issuerStates=issuer,receiverRequirements=sorted(returns),edges=edges,issues=issues,
                    status='unresolved' if issues else 'receiverBindingRequired',pairLinked=False)
    out=[]
    for state in ir['states']:
        for c in state['controllers']:
            t=c.get('receiverStateTransfer')
            if t is None:continue
            row=dict(issuerState=state['number'],**origin(c),dispatch=dict(t))
            if t['status']=='literal':
                entry=t['state']
                if entry not in graphs:graphs[entry]=walk(entry)
                row.update(graphs[entry])
            else:
                row.update(issuerStates=[],receiverRequirements=[],edges=[],pairLinked=False,
                           issues=[] if t['status']=='noTransfer' else [dict(kind='unresolvedDispatch',reason=t['reason'])],
                           status=t['status'])
            out.append(row)
    return out


def prove_root_site(link, row, root_state):
    """Only a root attack -> a positively selected helper of a pairing-aware opponent.
    Reuse a uniquely lowered hit-state corpus; no shadow or guessed body.
    """
    if link.target_bind_runtime:raise ValueError('Borrowed TargetState combined with TargetBind needs a separate phase proof')
    t=row['receiverStateTransfer']; args=dict(row['entries'])
    if not link.transfer_runtime or root_state<0 or t['status']!='literal' or t['id']<0 or t['index']<0:
        raise ValueError('explicit bounded root/helper TargetState and paired source domain required')
    i,j=t['id'],t['index']
    norm=lambda s:re.sub(r'\s+','',s.lower())
    tests=[(k,norm(v)) for k,v in row['entries'] if k.startswith('trigger')]
    if (('triggerall',f'numtarget({i})>{j}') not in tests or
        [v for k,v in tests if k=='trigger1']!=[f'(target({i},{j}),ishelper)=1'] or
        any(k not in ('trigger1','triggerall') for k,v in tests) or
        any(k not in ('trigger1','triggerall','type','id','index','value','persistent','ignorehitpause') for k,_ in row['entries'])):
        raise ValueError('bounded TargetState requires live count and exact IsHelper guard for the same selector')
    if not hasattr(link,'transfer_inventory'):
        link.transfer_inventory={(x['file'],x['line']):x for x in inventory(link.original)}
    g=link.transfer_inventory[row['file'],row['line']]
    if g['issues'] or not g['receiverRequirements']:
        raise ValueError('borrowed source transfer graph or receiver return is not proved')
    def rows(d):return {v['program']['state']:v for v in (d,*d.get('states',()))}
    numbers=[s['state'] for s in g['issuerStates']]
    donors=[d for d in link.all_definitions() if d['sourceId'] in link.hit_state_objects and set(numbers)<=set(rows(d))]
    if len(donors)!=1:raise ValueError('target needs exactly one authored, already compiled issuer state corpus')
    donor,=donors
    def local_expr(x):
        k,v=x['kind'],x['value']
        return (k=='number' or k=='symbol' and (v=='time' or re.fullmatch(r'f?var\([0-9]+\)',v)) or k in ('group','binary','unary')) and all(local_expr(a) for a in x['args'])
    for n in numbers:
        variant=rows(donor)[n];p=variant['program'];axes=variant['headerAxes']
        if axes!={'type':'S','moveType':'H','physics':'N'} or any(c['kind'] not in ('varset','varadd','changestate','selfstate') or c['ignoreHitPause'] or not local_expr(c['condition']) or not all(local_expr(v) for v in c['values'].values()) for c in p['controllers']):
            raise ValueError('borrowed state requires an explicit S/H/N and proved controller/clock domain')
    binding=dict(entry=t['state'],corpus=donor['id'],states=sorted(numbers),returns=g['receiverRequirements'])
    if t['state'] in link.transfer_bindings and link.transfer_bindings[t['state']]!=binding:raise ValueError('ambiguous borrowed corpus')
    link.transfer_bindings[t['state']]=binding
    return t
