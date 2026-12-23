"""A bounded final same-Time source ChangeState suffix, in actual source order."""
import re
from .expressions import Expr
from .source_objects import clauses,cond,expect,ObjectGap
from .root_neutral import finite_predicate
from .combat_profile import runtime_document

def prove_suffix(link,row,states,object_states):
    n=row['number'];controllers=row['controllers'];start=len(controllers)
    while start>0 and controllers[start-1]['type']=='changestate':start-=1
    suffix=controllers[start:]
    expect(2<=len(suffix)<=16,row,'nativeOpeningBranches','requires an actual contiguous final sequence of 2–16 stopping ChangeState controllers')
    branches=[];owners={};tick=None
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
            guard,uses_clock,_=finite_predicate(cond(ctl),link)
            if uses_clock or any(x.kind=='symbol' and x.value!='time' for x in guard.walk()):
                raise ValueError('branch requires a same-Time own integer predicate, not animation or external identity')
        except ValueError as err:raise ObjectGap(ctl,'nativeOpeningBranches',str(err)) from err
        def time_at(term):
            return (term.kind=='binary' and term.value=='=' and term.args[0]==Expr('symbol','time') and
                    term.args[1].kind=='number' and re.fullmatch(r'0|[1-9][0-9]{0,3}',term.args[1].value) is not None and
                    int(term.args[1].value)<=3600)
        times=[int(t.args[1].value) for t in clauses(guard,'&&') if time_at(t)]
        expect(len(times)==1 and (tick is None or times[0]==tick),ctl,'nativeOpeningBranches','every ordered branch needs the same mandatory literal Time')
        tick=times[0]
        branches.append({'target':target,'condition':runtime_document(guard,{},predicate=True)})
    expect(2<=len(owners)<=8,row,'nativeOpeningBranches','requires 2–8 independently owned positive successor state bodies')
    allowed={id(c) for c in suffix}
    for group in states.values():
        for owner in group:
            for ctl in owner['controllers']:
                if id(ctl) in allowed:continue
                expect(not set(owners).intersection(ctl.get('stateDependencies',())),ctl,'nativeOpeningBranches',
                       'positive opening destination has another source transfer owner')
    return {**row,'controllers':controllers[:start]},tick,branches,list(owners.values()),suffix
