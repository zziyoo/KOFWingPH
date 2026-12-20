"""Proof of a single direct idle opening helper with authored PalNo branches."""
from .combat_profile import constant
from .expressions import Expr, parse_expression
from .source_objects import clauses, cond, expect, variable, clean, literal


def declare(link,domain,rows,sources):
    sid=domain.get('rootPaletteBootstrap')
    if sid is None:return
    prior=rows[domain['rootNeutralState']][0] if rows.get(domain['rootNeutralState']) else link.original['states'][0]
    palette=getattr(sources,'act_selection',None)
    expect(palette is not None,prior,'PalNo','opening bootstrap needs a verified, selected ACT from its DEF')
    expect(bool(link.native_integers),prior,'PalNo','opening bootstrap requires a proved root integer owner')
    creators=[(row,c) for row in link.original['states'] for c in row['controllers']
              if c['type']=='helper' and dict(c['entries']).get('id')==str(sid)]
    expect(len(creators)==1 and sid in link.creations,prior,'helper','opening bootstrap needs one exact source creation')
    target,owner,creator,params=link.creations[sid]
    expect(owner['number']==-2 and params.get('keyctrl','0')=='0' and
           params.get('pausemovetime')==params.get('supermovetime')=='0',
           creator,'helper','opening bootstrap needs a direct root idle helper with neither input nor a paused activity budget')
    expect(len(rows.get(target,()))==1,creator,'stateno','opening bootstrap needs one owned helper state')
    body=rows[target][0];head=dict(body['entries'])
    expect(head.get('type')=='S' and head.get('movetype','I')=='I' and head.get('physics')=='N' and
           head.get('ctrl','0')=='0' and set(head)<={'type','movetype','physics','ctrl','anim','sprpriority'},
           body,'statedef','opening bootstrap body must be inert owned standing logic')
    step=body['controllers']; end=parse_expression('time=0')
    expect(len(step)>1 and step[-1]['type']=='destroyself' and cond(step[-1])==end,
           body,'destroyself','opening palette helper must retire in its real birth phase')
    clean(step[-1],set())
    mode=None;branches={}
    for c in step[:-1]:
        kind=c['type']
        expect(kind in ('varset','parentvarset'),c,'type','opening bootstrap admits only owned VarSet and true ParentVarSet before destruction')
        slot,raw,fields=variable(c,dict(c['entries']));clean(c,fields)
        values=dict(c['entries'])
        expect(values.get('persistent','1')=='1' and values.get('ignorehitpause','0')=='0',
               c,'pause','opening bootstrap must only run its ordinary birth phase')
        value=literal(raw,c,'value')
        expect(slot.startswith('var('),c,'value','opening bootstrap covers only integer slots')
        if kind=='varset':
            expect(cond(c) in (constant(1),end),c,'trigger','local opening helper write needs its own birth condition')
            continue
        terms=list(clauses(cond(c),'&&'))
        checks=[e for e in terms if e not in (end,constant(1))]
        expect(end in terms and len(checks)==1, c,'trigger','parent mode writes need Time=0 and an exact PalNo branch (no unresolved command)')
        pred=checks[0]
        expect(pred.kind=='binary' and pred.value=='=' and len(pred.args)==2 and pred.args[0]==Expr('symbol','palno') and
               pred.args[1].kind=='number',c,'PalNo','parent mode write has an unproved palette/command condition')
        branch=literal(pred.args[1].value,c,'PalNo')
        expect(1<=branch<=12 and branch not in branches,c,'PalNo','opening provider must have exactly one writer per admitted palette')
        expect(0<value<=2147483647,c,'value','opening parent mode value must prove nonzero readiness')
        expect(mode is None or mode==slot,c,'variable','opening helper has more than one actual parent mode slot')
        mode=slot;branches[branch]=value
    expect(mode is not None and palette.slot in branches,body,'PalNo','selected ACT needs exactly one authentic parent mode writer')
    index=int(mode[4:-1])
    expect(index in link.native_integers['slots'],body,'variable','opening helper target is not an admitted native root integer')
    creator_terms=set(clauses(cond(creator),'&&'))
    expect(creator_terms=={parse_expression(e) for e in
           ('RoundState=1','Alive','!IsHelper',f'Var({index})=0',f'NumHelper({sid})=0')},
           creator,'RoundState','opening bootstrap needs exact RoundState=1, same owner/count and unconfigured mode gates (no unresolved command)')
    live=parse_expression('RoundState=2')
    for state in rows.get(-2,[]):
        for c in state['controllers']:
            if c is creator or c['type']=='null':continue
            expect(live in set(clauses(cond(c),'&&')),c,'RoundState',
                   'non-bootstrap global controls need an authored live-only RoundState=2 gate')
            if c['type'] in ('varset','varadd'):
                expect(variable(c,dict(c['entries']))[0]!=mode,c,'variable','root boot slot has an unrelated global writer')
    for state in [r for n in link.parsed_bodies if n!=target for r in rows[n]]:
        for c in state['controllers']:
            if c['type'] in ('parentvarset','parentvaradd'):
                expect(variable(c,dict(c['entries']))[0]!=mode,c,'variable','root boot slot may have an unrelated helper writer')
    link.palette_bootstrap={'sourceId':sid,'selectedAct':palette.slot,'modeSlot':index,
                            'actSha256':palette.receipt()['actSha256']}
    link.palette_value_range=(mode,(0,max(branches.values())))
    link.palette_source_target=target
