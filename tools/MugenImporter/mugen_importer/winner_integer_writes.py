"""Authored timed writes on one settled winner root; no root state/HP guessed from a helper."""
from .expressions import Expr
from .source_objects import clean,clauses,cond,expect,literal,variable

def lower_local(c,order):
    """Compile the immutable operation; establishing a root host and state duration is a separate step."""
    expect(c['type']=='varset',c,'winnerRoot','unsupported controller in a settled winner root')
    v=clean(c,{'v','value',*(k for k,_ in c['entries'] if k.startswith('var('))})
    slot,raw,keys=variable(c,v)
    expect({k for k in v if not k.startswith('trigger')}-{'type','persistent','ignorehitpause'}==keys and
           v.get('persistent','1')=='1' and raw=='1',c,'variable','requires repeatable literal integer VarSet = 1')
    terms=clauses(cond(c),'&&');eligible=[t for t in terms if t==Expr('symbol','wintime')]
    windows=[t for t in terms if t.kind=='interval' and t.value=='=[]' and t.args[0]==Expr('symbol','time')]
    expect(len(terms)==2 and len(eligible)==1 and len(windows)==1,c,'trigger',
           'timed winner writes require actual WinTime and an inclusive root state Time interval')
    lo,hi=windows[0].args[1:]
    expect(lo.kind==hi.kind=='number',c,'trigger','winner local clock bounds must be source literals')
    a=literal(lo.value,c,'trigger');b=literal(hi.value,c,'trigger')
    expect(0<=a<=b,c,'trigger','winner local clock bounds must be ordered nonnegative integers')
    return dict(controller=order,slot=int(slot[4:-1]),first=a,last=b,value=1)


def collect(owner,domain,selector,duration):
    rows=[]
    for order,c in enumerate(owner['controllers']):
        if c['type']=='helper':continue
        op=lower_local(c,order)
        expect(op['slot'] in domain.get('rootIntegerSlots',()) and domain.get('rootOpeningConfigHelper') is not None and
               selector is not None and 'TimeOver' in selector.wire['finishKinds'],c,'variable',
               'timed winner write has no authoritative timeout selector or opted-in native integer corpus')
        expect(op['last']<=duration-selector.wire['decisionTick']-2 and len(rows)<16,c,'trigger',
               'winner interval must fit its actual selected branch execution clock')
        rows.append(op)
    return rows


def owns(link,state,row,slot):
    if not link.winner:return False
    for owner,_,root in link.winner.roots:
        if state['number']!=root['sourceState']:continue
        for w in root.get('timeWinIntegerWrites',()):
            src=owner['controllers'][w['controller']]
            if (src['file'],src['line'])==(row['file'],row['line']) and slot==f"var({w['slot']})":return True
    return False

def bind(link):
    if not link.winner:return
    from . import global_bar_assertion as bars
    cfg=link.opening_config
    matches=[c for st in link.original['states'] if cfg and st['number']==cfg.target
             for c in st['controllers'] if c['type']=='assertspecial' and bars.is_bar(c)]
    # A real winner-clock host and a real source-proved retained -2 bank suffice.
    # An optional local winner write is NOT this host's eligibility predicate.
    if link.winner.composed_return and matches:
        row=matches[0]
        with link.checking('settled-root-provider',link.winner.state):
            expect(len(matches)==1 and not link.phases,row,'runtimePhases',
                   'retained settled roots need a single proven bank with no additional continuing object programs')
            slot=bars.guard(link,row)
            expect(len(bars.retained_writers(link,slot,row))==2,row,'variable','unproved retained result-bank provider')
            link.winner_result_slot=slot
    for owner,_,root in link.winner.roots:
        for w in root.get('timeWinIntegerWrites',()):
            row=owner['controllers'][w['controller']];slot=f"var({w['slot']})"
            with link.checking('winner-root-integer',owner['number']):
                expect(link.winner_result_slot==slot,row,'variable',
                       'winner write needs the same proven retained root/outro provider')
                node=link.node(f"winner-local:{row['file']}:{row['line']}",'settled-root-variable-write',row,sourceState=owner['number'])
                link.edge('executes-winner-root-controller',f"state:{owner['number']}",node,row,'trigger','actual-winner/own-state-clock')
                link.edge('writes-root-variable',node,'root:'+slot,row,'variable','post-global/same-seat')
