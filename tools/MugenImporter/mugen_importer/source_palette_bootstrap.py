"""Proof of one direct idle opening helper with actual palette and optional input."""
from .combat_profile import constant
from .expressions import Expr, parse_expression
from .source_objects import clauses, cond, expect, variable, clean, literal, clock, command_ref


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
    expect(owner['number']==-2,creator,'helper','opening bootstrap needs a direct root -2 Helper')
    input_window=params.get('keyctrl','0')=='1'
    if input_window:
        from .global_objects import creator_clock
        budget=creator_clock(creator)
        expect('pausemovetime' in params and 'supermovetime' in params and
               budget is not None and all(n>=0 for n in budget.values()),creator,'pause',
               'input opening needs explicit finite nonnegative ordinary and super Helper budgets')
        # The ordinary logic-space lowerer proves literal bounded offsets
        # and source/world scale against this same direct Parent/P1 site.
        expect(params.get('postype','p1').lower()=='p1' and params.get('ignorehitpause','0')=='0',
               creator,'helper','input opening needs actual direct root placement and ordinary creator eligibility')
    else:
        expect(params.get('keyctrl','0')=='0' and params.get('pausemovetime')==params.get('supermovetime')=='0',
               creator,'helper','opening bootstrap needs inert birth or a proved independent input window')
    expect(len(rows.get(target,()))==1,creator,'stateno','opening bootstrap needs one owned helper state')
    body=rows[target][0];head=dict(body['entries'])
    config_id=domain.get('rootOpeningConfigHelper')
    config=None
    if config_id is not None:
        from .opening_config_helper import prove
        expect(input_window,creator,'keyctrl','ordered configuration requires a timed opening reader')
        config=prove(link,config_id,target,owner,creator,rows)
    if input_window:
        # HelperInit requests ctrl=1. Only an explicit authored StateDef
        # overrides it when the buffered state initializes.
        expect(head.get('ctrl')=='0',body,'ctrl',
               'input opening requires explicit ctrl=0 in the authored Helper StateDef')
        from .global_objects import require_executable_cns_corpus
        require_executable_cns_corpus(link)
    expect(head.get('type')=='S' and head.get('movetype','I')=='I' and head.get('physics')=='N' and
           head.get('ctrl','0')=='0' and set(head)<={'type','movetype','physics','ctrl','anim','sprpriority'},
           body,'statedef','opening bootstrap body must be inert owned standing logic')
    step=body['controllers']; end=parse_expression('time=0'); retirement=None
    dynamic=domain.get('rootOpeningRetirement') is True
    expect(len(step)>1 and step[-1]['type']=='destroyself',
           body,'destroyself','opening palette helper must retire in its actual authored phase')
    final=clean(step[-1],set())
    expect(final.get('persistent','1')=='1',step[-1],'persistent','opening helper retirement must run in its ordinary phase')
    if input_window:
        writers,latch=opening_input_setter(link,body,step)
        if dynamic:
            from .opening_retirement import prove as prove_retirement
            retirement=prove_retirement(link,body,config,step,latch)
            end=parse_expression(retirement.flag+'=1')
        else:
            end_tick=clock(step[-1],'time')
            expect(1<=end_tick<=10,step[-1],'time','source input opening window exceeds the 11 sample host')
            end=parse_expression(f'time={end_tick}')
        check_birth_permissions(rows)
    else:
        expect(cond(step[-1])==end,body,'destroyself','opening palette helper must retire in its real birth phase')
        writers,latch=step[:-1],None
    mode=None;branches={}; capture=None
    for c in writers:
        if retirement and retirement.owns(c):continue
        kind=c['type']
        expect(kind in ('varset','parentvarset'),c,'type','opening bootstrap admits only owned VarSet and true ParentVarSet before destruction')
        slot,raw,fields=variable(c,dict(c['entries']));clean(c,fields)
        values=dict(c['entries'])
        expect(values.get('persistent','1')=='1' and values.get('ignorehitpause','0')=='0',
               c,'pause','opening bootstrap must only run its ordinary birth phase')
        if config and not retirement and kind=='varset':
            from .opening_config_helper import redirect
            result=redirect(raw,config,c)
            expect(result is not None and capture is None and slot!=latch and cond(c)==constant(1),
                   c,'value','opening requires one unconditional capture into its separate owned integer slot')
            capture=(c['file'],c['line'],result)
            continue
        value=literal(raw,c,'value')
        expect(slot.startswith('var('),c,'value','opening bootstrap covers only integer slots')
        if kind=='varset':
            expect(not input_window and cond(c) in (constant(1),end),c,'trigger','local opening helper write needs its own birth condition')
            continue
        terms=list(clauses(cond(c),'&&'))
        checks=[e for e in terms if e not in (end,constant(1))]
        branch_mode=None
        if latch is not None:
            flags=[pred for pred in checks if pred in (parse_expression(latch+'=0'),parse_expression(latch+'>0'))]
            expect(len(terms)==3 and terms.count(end)==1 and len(flags)==1,c,'trigger',
                   'parent mode writes need exact Time, PalNo and disjoint own input latch branches')
            branch_mode=flags[0].value
            checks.remove(flags[0])
        expect(end in terms and len(checks)==1,c,'trigger',
               'parent mode writes need exact Time and PalNo branches (no unresolved command)')
        pred=checks[0]
        expect(pred.kind=='binary' and pred.value=='=' and len(pred.args)==2 and pred.args[0]==Expr('symbol','palno') and
               pred.args[1].kind=='number',c,'PalNo','parent mode write has an unproved palette/command condition')
        branch=literal(pred.args[1].value,c,'PalNo')
        key=(branch,branch_mode)
        expect(1<=branch<=12 and key not in branches,c,'PalNo',
               'opening provider must have exactly one writer per admitted palette and disjoint input branch')
        expect(0<value<=2147483647,c,'value','opening parent mode value must prove nonzero readiness')
        expect(mode is None or mode==slot,c,'variable','opening helper has more than one actual parent mode slot')
        mode=slot;branches[key]=value
    if input_window:
        expect((palette.slot,'=') in branches and all({(p,'='),(p,'>')}<=set(branches) for p,_ in branches),
               body,'PalNo','input opening needs a total, disjoint writer pair for each admitted palette including selected ACT')
    else:
        expect((palette.slot,None) in branches,body,'PalNo','selected ACT needs exactly one authentic parent mode writer')
    expect(mode is not None,body,'variable','opening palette helper has no authored parent mode writer')
    parent_slots=config.parent_slots if config else {}
    expect(mode not in parent_slots,body,'variable','configuration cannot write the opening parent mode slot')
    index=int(mode[4:-1])
    expect(index in link.native_integers['slots'],body,'variable','opening helper target is not an admitted native root integer')
    creator_terms=tuple(clauses(cond(creator),'&&'))
    common=('Alive','!IsHelper',f'NumHelper({sid})=0')
    intro={parse_expression(e) for e in (*common,'RoundState=1',f'Var({index})=0')}
    pre_intro={parse_expression(e) for e in (*common,'RoundState=0','RoundsExisted=0')}
    early=len(creator_terms)==5 and set(creator_terms)==pre_intro
    expect(early or len(creator_terms)==5 and set(creator_terms)==intro,creator,'RoundState',
           'opening bootstrap needs exact RoundState=1 and unconfigured mode, or pre-intro RoundState=0 and RoundsExisted=0, with the same owner/count gates (no unresolved command)')
    if early:
        expect(input_window and index>=link.native_integers['persistFrom'],creator,'RoundsExisted',
               'first-team-side pre-intro needs a timed bootstrap and a retained native mode slot')
    if config:
        expect(early and (capture is not None or retirement is not None),body,'value',
               'ordered configuration requires actual pre-intro and a linked reader')
    live=parse_expression('RoundState=2')
    for state in rows.get(-2,[]):
        for c in state['controllers']:
            if c is creator or config and c is config.creator or c['type']=='null':continue
            retained=config and any((c['file'],c['line'])==(w['file'],w['line']) for w in config.retained_bar_rows)
            expect(retained or live in set(clauses(cond(c),'&&')),c,'RoundState',
                   'non-bootstrap global controls need an authored live-only RoundState=2 gate')
            if c['type'] in ('varset','varadd'):
                slot=variable(c,dict(c['entries']))[0]
                expect(slot!=mode,c,'variable','root boot slot has an unrelated global writer')
                expect(slot not in parent_slots,c,'variable','configuration parent slot has a competing root writer')
    for state in [r for n in link.parsed_bodies if n!=target for r in rows[n]]:
        for c in state['controllers']:
            if c['type'] in ('parentvarset','parentvaradd'):
                slot=variable(c,dict(c['entries']))[0]
                expect(slot!=mode,c,'variable','root boot slot may have an unrelated helper writer')
                expect(config and state['number']==config.target or slot not in parent_slots,c,'variable',
                       'configuration parent slot has a competing helper writer')
    link.palette_bootstrap={'sourceId':sid,'selectedAct':palette.slot,'modeSlot':index,
                            'actSha256':palette.receipt()['actSha256']}
    if input_window:
        link.palette_bootstrap['controlLockedOnEntry']=True
    if early:
        link.palette_bootstrap['firstTeamSidePreIntro']=True
    if config:
        link.palette_bootstrap['openingConfigSourceId']=config.source_id
        link.opening_config=config
        link.opening_config_capture=capture
        if retirement:
            link.palette_bootstrap['orderedRetirement']=True
            link.opening_retirement=retirement
    link.palette_value_range=(mode,(0,max(branches.values())))
    link.palette_source_target=target


def check_birth_permissions(rows):
    # Native keyctrl[0] runs shared -1 before the StateDef initializes
    # ctrl=0. The birth helper can have ctrl=1 but does not have CMD yet.
    for native in (*rows.get(-4,()),*rows.get(-3,())):
        expect(not native['controllers'],native,'permission',
               'input opening cannot execute authored shared -4/-3 before the helper body')
    for native in rows.get(-1,()):
        for c in native['controllers']:
            heads=[(k,v) for k,v in c['entries'] if k.startswith('trigger')]
            first=heads[0][1].strip().lower() if heads and heads[0][0]=='triggerall' else ''
            if first in ('roundstate=2','roundstate = 2'):
                continue
            expect(first=='ctrl',c,'permission',
                   'input opening needs initial Ctrl or live-only RoundState in shared -1')
            pred=cond(c)
            expect(c['type']=='changestate' and pure_birth_predicate(pred) and needs_positive_command(pred),
                   c,'permission',
                   'input opening birth -1 runs before ctrl=0; every pure ChangeState branch needs a positive CMD')


def pure_birth_predicate(e):
    # A false final CMD isn't sufficient if the skipped earlier expression
    # could mutate variables, run RNG, or redirect into an unproved context.
    if e.kind in ('number','string'):
        return not e.args
    if e.kind=='symbol':
        return e.value in ('ctrl','command','statetype','stateno','time','anim','animtime') and not e.args
    if e.kind=='call':
        return (e.value=='var' and len(e.args)==1 and e.args[0].kind=='number' and
                e.args[0].value.isascii() and e.args[0].value.isdecimal() and int(e.args[0].value)<60)
    if e.kind=='unary':
        return e.value in ('!','+','-') and len(e.args)==1 and pure_birth_predicate(e.args[0])
    if e.kind=='group' and len(e.args)==1:
        return pure_birth_predicate(e.args[0])
    return (e.kind in ('binary','group') and e.value in ('&&','||','=','!=','<','<=','>','>=') and
            len(e.args)==2 and all(pure_birth_predicate(arg) for arg in e.args))


def needs_positive_command(e):
    if command_ref(e):
        return True
    if e.kind=='group' and len(e.args)==1:
        return needs_positive_command(e.args[0])
    if e.kind in ('binary','group') and e.value in ('&&','||') and len(e.args)==2:
        search=any if e.value=='&&' else all
        return search(needs_positive_command(arg) for arg in e.args)
    return False


def opening_input_setter(link,body,step):
    """Accept only a human-owned first-sample physical edge and held forward."""
    from .source_cmd_hold import exact_fields
    expect(len(step)>=4 and step[0]['type']=='varset' and
           not body['file'].lower().endswith('.zss'),body,'command',
           'input opening needs one first CNS helper-local physical latch')
    setter=step[0]
    slot,val,fields=variable(setter,dict(setter['entries']))
    settings=clean(setter,fields)
    expect(val=='1' and settings.get('persistent','1')=='1',setter,'variable',
           'input opening latch must be one bounded ordinary local write')
    member=link.original.get('sourceInfo',{}).get('commandMember')
    expect(member in link.original['sourceFiles'] and not member.lower().endswith('.zss'),
           setter,'command','input opening must use the exact DEF-referenced CNS CMD member')
    remaps=[r for r in link.original["otherSections"] if r["file"]==member and r["title"]=="remap"]
    expect(len(remaps)<=1 and all(len(dict(r['entries']))==len(r['entries']) and
           all(k==v for k,v in r['entries']) for r in remaps),setter,'command',
           'input opening requires an unambiguous identity Remap')
    shapes=[]
    for term in clauses(cond(setter),'&&'):
        name=command_ref(term)
        matches=[r for r in link.original['commands'] if any(k=='name' and v.strip('"')==name for k,v in r['entries'])]
        expect(name is not None and len(matches)==1 and matches[0]['file']==member,setter,'command',
               'input opening needs one exact named command in the DEF CMD member')
        row=matches[0]
        fields=exact_fields(row,('name','command','time','buffer.time','buffer.hitpause','buffer.pauseend'),())
        expect(fields['name']=='"'+name+'"' and fields['time']==fields['buffer.time']=='1' and
               fields['buffer.hitpause']==fields['buffer.pauseend']=='0',row,'command',
               'input opening needs one-tick CMDs with no hit-pause or pause-end bonus')
        shapes.append(fields['command'])
    expect(len(shapes)==2 and shapes.count('/$F')==1 and sum(s in ('x','y','a','b') for s in shapes)==1,
           setter,'command','input opening supports one source button edge and true held forward')
    return step[1:-1],slot
