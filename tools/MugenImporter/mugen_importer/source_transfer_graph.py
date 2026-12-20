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
