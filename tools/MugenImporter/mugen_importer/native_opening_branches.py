"""A bounded final same-Time source ChangeState suffix, in actual source order."""
import re
from .expressions import Expr
from .source_objects import clauses,cond,expect,ObjectGap
from .root_neutral import finite_predicate
from .combat_profile import runtime_document

def prove_suffix(link,row,states,object_states,*,allow_identity=False):
    n=row['number'];controllers=row['controllers'];start=len(controllers)
    while start>0 and controllers[start-1]['type']=='changestate':start-=1
    suffix=controllers[start:]
    expect(2<=len(suffix)<=16,row,'nativeOpeningBranches','requires an actual contiguous final sequence of 2–16 stopping ChangeState controllers')
    branches=[];owners={};tick=None;identity_used=False
    for ctl in suffix:
        fields=dict(ctl['entries']);keys=[k for k,_ in ctl['entries'] if not k.startswith('trigger')]
        expect(len(keys)==len(set(keys)) and set(keys) in ({'type','value'},{'type','value','ctrl'}) and
               fields.get('ctrl','-1') in ('-1','0') and re.fullmatch(r'[1-9][0-9]{0,6}',fields['value']) is not None,
               ctl,'nativeOpeningBranches','literal own stopping ChangeState must preserve ctrl=0 with no other property')
        target=int(fields['value']);candidates=states.get(target,())
        expect(target not in (n,5900) and len(candidates)==1 and target not in object_states and
               ctl.get('stateDependencies')==[target],ctl,'nativeOpeningBranches','unclosed or nonliteral distinct positive destination')
        owners[target]=candidates[0]
        try:
            if allow_identity:
                from .source_root_identity import predicate
                node=link.node(f"native-opening-branch:{ctl['file']}:{ctl['line']}",'native-opening-branch',ctl)
                link.edge('contains',f'state:{n}',node,ctl,phase='native-opening/source-order')
                def lower_guard(e):
                    identity=predicate(e,link,ctl,node,opening=True,phase='native-opening/branch')
                    if identity is not None:return identity
                    if e.kind=='group' and len(e.args)==1:return lower_guard(e.args[0])
                    if e.kind in ('binary','group') and e.value in ('&&','||') and len(e.args)==2:
                        return Expr(e.kind,e.value,tuple(lower_guard(a) for a in e.args))
                    result,clock,_=finite_predicate(e,link)
                    if clock:raise ValueError('the current opening branch cannot read an animation clock')
                    return result
                guard=lower_guard(cond(ctl))
            else:guard,_,_=finite_predicate(cond(ctl),link)
            if any(x.kind=='symbol' and x.value!='time' for x in guard.walk()):
                raise ValueError('branch requires a same-Time own integer or admitted immutable identity predicate, not other live operands')
        except ValueError as err:raise ObjectGap(ctl,'nativeOpeningBranches',str(err)) from err
        has_identity=any(x.kind=='identityeq' for x in guard.walk())
        identity_used|=has_identity
        def time_at(term):
            return (term.kind=='binary' and term.value=='=' and term.args[0]==Expr('symbol','time') and
                    term.args[1].kind=='number' and re.fullmatch(r'0|[1-9][0-9]{0,3}',term.args[1].value) is not None and
                    int(term.args[1].value)<=3600)
        times=[int(t.args[1].value) for t in clauses(guard,'&&') if time_at(t)]
        expect(len(times)==1 and (tick is None or times[0]==tick),ctl,'nativeOpeningBranches','every ordered branch needs the same mandatory literal Time')
        tick=times[0]
        branches.append({'target':target,'condition':guard.document() if has_identity else runtime_document(guard,{},predicate=True)})
    expect(not allow_identity or identity_used,row,'nativeOpeningBranchIdentity','explicit immutable identity branch domain needs an actual proved comparison')
    expect(2<=len(owners)<=8,row,'nativeOpeningBranches','requires 2–8 independently owned positive successor state bodies')
    allowed={id(c) for c in suffix}
    for group in states.values():
        for owner in group:
            for ctl in owner['controllers']:
                if id(ctl) in allowed:continue
                expect(not set(owners).intersection(ctl.get('stateDependencies',())),ctl,'nativeOpeningBranches',
                       'positive opening destination has another source transfer owner')
    return {**row,'controllers':controllers[:start]},tick,branches,list(owners.values()),suffix,identity_used


def prove_return(owner):
    """Each chosen positive destination owns its final stopping ctrl-preserving State 0 transfer."""
    expect(bool(owner['controllers']),owner,'nativeOpeningBranchReturns','missing actual destination return')
    site=owner['controllers'][-1];fields=dict(site['entries']);test=cond(site)
    eq=test.kind=='binary' and test.value=='=' and len(test.args)==2 and test.args[1].kind=='number'
    timed=eq and test.args[0]==Expr('symbol','time') and re.fullmatch(r'0|[1-9][0-9]{0,3}',test.args[1].value) is not None and int(test.args[1].value)<=3600
    end=eq and test.args[0]==Expr('symbol','animtime') and test.args[1]==Expr('number','0')
    expect(site['type']=='changestate' and len(fields)==len(site['entries']) and
           set(fields) in ({'type','trigger1','value'},{'type','trigger1','value','ctrl'}) and fields['value']=='0' and
           fields.get('ctrl','-1') in ('-1','0') and (timed or end) and site.get('stateDependencies')==[0],
           site,'nativeOpeningBranchReturns','destination requires a final actual Time=literal or AnimTime=0 stopping ChangeState 0 preserving ctrl=0')
    predicate={'tick':int(test.args[1].value)} if timed else {'animationEnd':True}
    return {**owner,'controllers':owner['controllers'][:-1]}, {'state':owner['number'],**predicate},site
